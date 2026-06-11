using Whisperer.Abstractions;
using Whisperer.Models.Agent;
using Whisperer.Models.Audio;
using Whisperer.Models.Telemetry;
using Whisperer.Services.Voice;

namespace Whisperer.Pipeline;

/// <summary>
/// Central OODA loop: Observe (VAD→STT) → Orient (Safety+Keyword) → Decide (Agent) → Act (GameState+TTS).
/// All T0-T5 timestamps are recorded per turn.
/// </summary>
public class OodaOrchestrator
{
    private readonly ManualVadService _vad;
    private readonly ISpeechTranscriber _transcriber;
    private readonly IEnumerable<ISafetyNetGuard> _guards;
    private readonly IKeywordMatcher _matcher;
    private readonly AgentSwitcher _agentSwitcher;
    private readonly IGameStateEngine _engine;
    private readonly ElevenLabsSynthesizer _elevenlabsSynth;
    private readonly BuiltInSynthesizer _builtInSynth;
    private readonly ITelemetryLogger _telemetry;
    private readonly IScenarioLoader _loader;

    // DeterministicAgent uses the built-in OS synthesizer (zero network latency).
    // All other agents use ElevenLabs for full voice-style modulation.
    private ISpeechSynthesizer ActiveSynthesizer =>
        _agentSwitcher.ActiveAgentId == "deterministic"
            ? _builtInSynth
            : _elevenlabsSynth;

    private string _sessionId = Guid.NewGuid().ToString("N")[..8];
    private int _turnId;
    private bool _isRunning;
    private bool _scenarioEnded;

    public event EventHandler<string>? NarrativeReady;
    public event EventHandler<string>? TranscriptionReady;
    public event EventHandler<string>? StatusChanged;

    public OodaOrchestrator(
        ManualVadService vad,
        ISpeechTranscriber transcriber,
        IEnumerable<ISafetyNetGuard> guards,
        IKeywordMatcher matcher,
        AgentSwitcher agentSwitcher,
        IGameStateEngine engine,
        ElevenLabsSynthesizer elevenlabsSynth,
        BuiltInSynthesizer builtInSynth,
        ITelemetryLogger telemetry,
        IScenarioLoader loader)
    {
        _vad = vad;
        _transcriber = transcriber;
        _guards = guards;
        _matcher = matcher;
        _agentSwitcher = agentSwitcher;
        _engine = engine;
        _elevenlabsSynth = elevenlabsSynth;
        _builtInSynth = builtInSynth;
        _telemetry = telemetry;
        _loader = loader;

        _vad.SpeechDetected += OnSpeechDetected;
    }

    public async Task StartSessionAsync()
    {
        if (_isRunning) return;
        _isRunning = true;
        _sessionId = Guid.NewGuid().ToString("N")[..8];
        _turnId = 0;
        _scenarioEnded = false;

        await _engine.InitializeAsync();

        _telemetry.LogTimestamp("SESSION_START", 0, _agentSwitcher.ActiveAgentId, DateTimeOffset.UtcNow);

        var startScene = await _loader.LoadSceneAsync(_engine.GetCurrentState().CurrentSceneId);
        _matcher.LoadScene(startScene);

        await _vad.StartAsync();
        SetStatus("Słuchanie");

        // Play opening narration
        await ActiveSynthesizer.SpeakAsync(startScene.NarrativeSeed, startScene.AmbientEmotion, startScene.AmbientIntensity);
    }

    public async Task StopSessionAsync()
    {
        _telemetry.LogTimestamp("SESSION_END", _turnId, _agentSwitcher.ActiveAgentId, DateTimeOffset.UtcNow);
        _isRunning = false;
        await _vad.StopAsync();
        await _telemetry.FlushAsync();
        SetStatus("Zatrzymano");
    }

    public async Task StartRecordingAsync()
    {
        if (!_isRunning) return;
        await _vad.StartRecordingAsync();
        SetStatus("Nagrywanie…");
    }

    public async Task StopRecordingAsync()
    {
        if (!_isRunning) return;
        await _vad.StopRecordingAsync();
    }

    private void OnSpeechDetected(object? sender, AudioBuffer buffer)
    {
        _ = ProcessTurnAsync(buffer);
    }

    private async Task ProcessTurnAsync(AudioBuffer buffer)
    {
        // Once the player has reached a terminal ending (s-04), ignore further input so
        // they cannot trigger multiple contradictory endings in the exitless throne room.
        if (_scenarioEnded)
        {
            SetStatus("Przygoda zakończona — naciśnij Stop");
            return;
        }

        var turnId = Interlocked.Increment(ref _turnId);
        var agentId = _agentSwitcher.ActiveAgentId;
        var t0 = buffer.CapturedAt;

        try
        {
            // [Observe] STT
            SetStatus("Transkrypcja…");
            var t1 = DateTimeOffset.UtcNow;
            var transcription = await _transcriber.TranscribeAsync(buffer);
            var t2 = transcription.CompletedAt;

            TranscriptionReady?.Invoke(this, transcription.Text);

            // [Safety Net] 4 guards
            foreach (var guard in _guards)
            {
                var guardResult = await guard.EvaluateAsync(transcription);
                if (!guardResult.Passed)
                {
                    _telemetry.LogViolation($"GUARD_{guard.GuardName}", turnId, agentId, guardResult.FailReason ?? "");
                    await ActiveSynthesizer.SpeakAsync("Nie dosłyszałem. Spróbuj jeszcze raz.", EmotionTag.Neutral, 0.3f);
                    SetStatus("Słuchanie");
                    return;
                }
            }

            // [Orient] Keyword matching
            var intent = _matcher.Match(transcription.Text);

            // [Decide] Agent
            SetStatus($"Wnioskowanie [{agentId}]…");
            var state = _engine.GetCurrentState();
            var observation = new AgentObservation(_sessionId, turnId, transcription.Text, intent, state, t2);

            var t3Start = DateTimeOffset.UtcNow;
            var action = await _agentSwitcher.ActiveAgent.ProcessObservation(observation);
            var t3 = DateTimeOffset.UtcNow;

            NarrativeReady?.Invoke(this, action.NarrativeText);

            // [Act] Game state update via DSL-parsed commands (DeterministicAgent / AffectiveAgent).
            // CognitiveAgent applies changes through FC WRITE tools, so its StateCommands is empty.
            if (action.StateCommands.Count > 0)
                await _engine.ExecuteCommandsAsync(action.StateCommands, turnId);

            // Always check for scene transition – covers both DSL-parsed transitions (DET/AFF)
            // and FC-triggered TransitionToScene calls (COG).
            var newSceneId = _engine.GetCurrentState().CurrentSceneId;
            if (newSceneId != state.CurrentSceneId)
            {
                var newScene = await _loader.LoadSceneAsync(newSceneId);
                _matcher.LoadScene(newScene);
            }

            // [Act] TTS – SpeakAsync returns (T4, T5) measured inside the synthesizer.
            // T4 = first audio bytes received from ElevenLabs; T5 = playback started.
            SetStatus("Synteza mowy…");
            var (t4, t5) = await ActiveSynthesizer.SpeakAsync(
                action.NarrativeText, action.Emotion, action.EmotionIntensity);

            // [Telemetry] – prefer an intent the agent resolved itself (e.g. CognitiveAgent's
            // fuzzy LLM resolver) over the raw keyword-matcher result, so metrics like the
            // Unknown Intent Rate reflect what the agent actually recognised and acted on.
            var loggedActionId = action.ResolvedActionId ?? intent.ActionId;
            var loggedIsUnknown = action.ResolvedActionId is null && intent.IsUnknown;
            _telemetry.LogTurn(new TurnTimestamps(
                _sessionId, turnId, agentId,
                loggedActionId, loggedIsUnknown,
                action.NarrativeText.Length,
                t0, t1, t2, t3, t4, t5));

            // Conclude the scenario once a terminal ending flag is set. Only s-04 actions
            // set ending_* flags, so this also blocks re-triggering a second ending.
            if (!_scenarioEnded && _engine.GetCurrentState().WorldFlags
                    .Any(f => f.Value && f.Key.StartsWith("ending_", StringComparison.Ordinal)))
            {
                _scenarioEnded = true;
                await ActiveSynthesizer.SpeakAsync(
                    "Tym samym kończy się twoja historia w Arenveil. Naciśnij Stop, gdy będziesz gotowy zakończyć sesję.",
                    EmotionTag.Neutral, 0.5f);
            }
        }
        catch (Exception ex)
        {
            _telemetry.LogViolation("PIPELINE_ERROR", turnId, agentId, ex.Message);
            await ActiveSynthesizer.SpeakAsync("Narracja się urywa. Spróbuj ponownie.", EmotionTag.Neutral, 0.3f);
        }
        finally
        {
            SetStatus(_scenarioEnded ? "Przygoda zakończona — naciśnij Stop" : "Słuchanie");
        }
    }

    private void SetStatus(string status) =>
        StatusChanged?.Invoke(this, status);
}
