using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Whisperer.Abstractions;
using Whisperer.Pipeline;
using Whisperer.Services.Voice;
using Whisperer.Services.Scenario;

namespace Whisperer.ViewModels;

public partial class GameViewModel : ObservableObject
{
    private readonly OodaOrchestrator _orchestrator;
    private readonly AgentSwitcher _agentSwitcher;
    private readonly IGameStateEngine _engine;
    private readonly ManualVadService _vad;
    private readonly ITelemetryLogger _telemetry;
    private readonly IScenarioLoader _loader;

    [ObservableProperty] private string _narrativeText = "Naciśnij Start, aby rozpocząć sesję.";
    [ObservableProperty] private string _transcriptionText = "";
    [ObservableProperty] private string _pipelineStatus = "Bezczynny";
    [ObservableProperty] private int _playerHealth = 100;
    [ObservableProperty] private int _playerMaxHealth = 100;
    [ObservableProperty] private int _playerMana = 100;
    [ObservableProperty] private int _playerMaxMana = 100;
    [ObservableProperty] private double _healthRatio = 1.0;
    [ObservableProperty] private double _manaRatio = 1.0;
    [ObservableProperty] private string _currentSceneName = "—";
    [ObservableProperty] private string _activeAgentId = "deterministic";
    [ObservableProperty] private bool _isSessionActive;
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private bool _isDeterministicActive = true;
    [ObservableProperty] private bool _isAffectiveActive;
    [ObservableProperty] private bool _isCognitiveActive;
    [ObservableProperty] private bool _hasTelemetryData;
    [ObservableProperty] private bool _isControlPanelVisible;

    public ObservableCollection<string> InventoryItems { get; } = [];
    public ObservableCollection<string> AvailableActionHints { get; } = [];
    public IReadOnlyList<string> AvailableAgents => _agentSwitcher.AvailableAgentIds;

    public GameViewModel(OodaOrchestrator orchestrator, AgentSwitcher agentSwitcher,
                         IGameStateEngine engine, ManualVadService vad,
                         ITelemetryLogger telemetry, IScenarioLoader loader)
    {
        _orchestrator = orchestrator;
        _agentSwitcher = agentSwitcher;
        _engine = engine;
        _vad = vad;
        _telemetry = telemetry;
        _loader = loader;

        _orchestrator.NarrativeReady += (_, text) =>
            MainThread.BeginInvokeOnMainThread(() => NarrativeText = text);

        _orchestrator.TranscriptionReady += (_, text) =>
            MainThread.BeginInvokeOnMainThread(() => TranscriptionText = text);

        _orchestrator.StatusChanged += (_, status) =>
            MainThread.BeginInvokeOnMainThread(() => PipelineStatus = status);

        _engine.StateChanged += (_, _) =>
            MainThread.BeginInvokeOnMainThread(() =>
            {
                RefreshGameState();
                _ = RefreshHintsAsync();
            });

        _vad.RecordingError += (_, msg) =>
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                IsRecording = false;
                PipelineStatus = "Błąd mikrofonu";
                await Shell.Current.DisplayAlert("Błąd mikrofonu", msg, "OK");
            });
    }

    [RelayCommand]
    private async Task StartSessionAsync()
    {
        var status = await Permissions.RequestAsync<Permissions.Microphone>();

        // On Windows (unpackaged app, WindowsPackageType=None) the OS permission model
        // works via Windows Privacy Settings, not via MAUI runtime prompts.
        // Permissions.Microphone returns Unknown in that context – we let the
        // recording attempt itself fail if the microphone is actually blocked.
        var allowed = status is PermissionStatus.Granted or PermissionStatus.Unknown;

        if (!allowed)
        {
            await Shell.Current.DisplayAlert(
                "Brak dostępu do mikrofonu",
                "Zezwól aplikacji na korzystanie z mikrofonu w ustawieniach systemu i spróbuj ponownie.",
                "OK");
            return;
        }

        IsSessionActive = true;
        await _orchestrator.StartSessionAsync();
        RefreshGameState();
        await RefreshHintsAsync();
    }

    [RelayCommand]
    private async Task StopSessionAsync()
    {
        IsSessionActive = false;
        await _orchestrator.StopSessionAsync();
        PipelineStatus = "Sesja zakończona";
        HasTelemetryData = Directory.EnumerateFiles(FileSystem.AppDataDirectory, "telemetry_*.csv").Any();
    }

    [RelayCommand]
    private async Task ExportDataAsync()
    {
        await _telemetry.FlushAsync();
        var files = Directory.GetFiles(FileSystem.AppDataDirectory, "telemetry_*.csv");
        if (files.Length == 0)
        {
            await Shell.Current.DisplayAlert("Brak danych", "Nie znaleziono pliku telemetrii.", "OK");
            return;
        }
        var latest = files.OrderByDescending(f => f).First();
        await Share.RequestAsync(new ShareFileRequest
        {
            Title = "Dane telemetrii sesji",
            File = new ShareFile(latest)
        });
    }

    [RelayCommand]
    private async Task StartRecordingAsync()
    {
        if (!IsSessionActive || IsRecording) return;
        IsRecording = true;
        await _orchestrator.StartRecordingAsync();
    }

    [RelayCommand]
    private async Task StopRecordingAsync()
    {
        if (!IsRecording) return;
        IsRecording = false;
        await _orchestrator.StopRecordingAsync();
    }

    [RelayCommand]
    private void ToggleControlPanel() => IsControlPanelVisible = !IsControlPanelVisible;

    [RelayCommand]
    private void SwitchAgent(string agentId)
    {
        _agentSwitcher.ActiveAgentId = agentId;
        ActiveAgentId = agentId;
        IsDeterministicActive = agentId == "deterministic";
        IsAffectiveActive = agentId == "affective";
        IsCognitiveActive = agentId == "cognitive";
    }

    private void RefreshGameState()
    {
        var state = _engine.GetCurrentState();
        PlayerHealth = state.Player.Health;
        PlayerMaxHealth = state.Player.MaxHealth;
        PlayerMana = state.Player.Mana;
        PlayerMaxMana = state.Player.MaxMana;
        HealthRatio = PlayerMaxHealth > 0 ? (double)PlayerHealth / PlayerMaxHealth : 0;
        ManaRatio = PlayerMaxMana > 0 ? (double)PlayerMana / PlayerMaxMana : 0;

        InventoryItems.Clear();
        foreach (var item in state.Inventory)
            InventoryItems.Add(_engine.GetItemProperties(item.ItemId)?.DisplayName ?? item.ItemId);
    }

    private async Task RefreshHintsAsync()
    {
        var sceneId = _engine.GetCurrentState().CurrentSceneId;
        var scene = await _loader.LoadSceneAsync(sceneId);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            CurrentSceneName = scene.DisplayName;
            AvailableActionHints.Clear();
            foreach (var action in scene.AvailableActions)
                AvailableActionHints.Add(
                    string.IsNullOrEmpty(action.DisplayLabel) ? action.ActionId : action.DisplayLabel);
        });
    }
}
