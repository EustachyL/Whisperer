using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Plugin.Maui.Audio;
using Whisperer.Abstractions;
using Whisperer.Agents;
using Whisperer.GameEngine;
using Whisperer.Pipeline;
using Whisperer.Services.Matching;
using Whisperer.Services.Safety;
using Whisperer.Services.Scenario;
using Whisperer.Services.Telemetry;
using Whisperer.Services.Voice;
using Whisperer.ViewModels;
using Whisperer.Views;

namespace Whisperer;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        var services = builder.Services;

        // Audio
        services.AddSingleton(AudioManager.Current);

        // Scenario + matching
        services.AddSingleton<IScenarioLoader, ScenarioLoader>();
        services.AddSingleton<IKeywordMatcher, KeywordMatcher>();

        // Telemetry
        services.AddSingleton<ITelemetryLogger, CsvTelemetryLogger>();

        // Game engine
        services.AddSingleton<IGameStateEngine, GameStateEngine>();

        // Safety guards (registered as IEnumerable<ISafetyNetGuard> via multiple registrations)
        services.AddSingleton<ISafetyNetGuard, MinLengthGuard>();
        services.AddSingleton<ISafetyNetGuard, ConfidenceThresholdGuard>();
        services.AddSingleton<ISafetyNetGuard, OutOfScopeGuard>();
        services.AddSingleton<ISafetyNetGuard, TranscriptionQualityGuard>();

        // Voice services
        services.AddSingleton<ManualVadService>();
        services.AddSingleton<IVoiceActivityDetector>(sp => sp.GetRequiredService<ManualVadService>());
        services.AddSingleton<ISpeechTranscriber, WhisperTranscriber>();
        // DeterministicAgent uses BuiltInSynthesizer (zero-latency, no network).
        // AffectiveAgent and CognitiveAgent use ElevenLabsSynthesizer (voice modulation).
        // ISpeechSynthesizer still resolves to ElevenLabs for any interface-based consumers.
        services.AddSingleton<ElevenLabsSynthesizer>();
        services.AddSingleton<BuiltInSynthesizer>();
        services.AddSingleton<ISpeechSynthesizer>(sp => sp.GetRequiredService<ElevenLabsSynthesizer>());

        // HttpClient for Whisper + ElevenLabs + AffectiveAgent
        services.AddHttpClient<WhisperTranscriber>();
        services.AddHttpClient<ElevenLabsSynthesizer>();
        services.AddHttpClient("openai", client =>
        {
            client.BaseAddress = new Uri("https://api.openai.com/");
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {AppConfiguration.OpenAiApiKey}");
        });

        // Agents
        services.AddSingleton<FallbackHandler>();
        services.AddSingleton<DeterministicAgent>();
        services.AddSingleton<AffectiveAgent>();
        services.AddSingleton<CognitiveAgent>();

        // Agent switcher (receives IEnumerable<IAgentBrain>)
        services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<DeterministicAgent>());
        services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<AffectiveAgent>());
        services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<CognitiveAgent>());
        services.AddSingleton<AgentSwitcher>();

        // Pipeline
        services.AddSingleton<OodaOrchestrator>();

        // UI
        services.AddTransient<GameViewModel>();
        services.AddTransient<GamePage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
