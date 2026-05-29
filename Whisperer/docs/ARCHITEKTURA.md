# Architektura systemu Whisperer

## Diagram komponentów

```
┌───────────────────────────────────────────────────────────────────────┐
│                            WARSTWA UI                                 │
│   GamePage.xaml  ←→  GameViewModel  (CommunityToolkit.Mvvm)          │
└──────────────────────────────┬────────────────────────────────────────┘
                               │ Commands / ObservableProperties
┌──────────────────────────────▼────────────────────────────────────────┐
│                         PIPELINE (OODA)                               │
│   OodaOrchestrator  ←─  AgentSwitcher  ←─  [DET | AFF | COG]         │
└──┬──────────────┬──────────────┬──────────────┬───────────────────────┘
   │              │              │              │
┌──▼──┐      ┌───▼───┐    ┌─────▼────┐   ┌─────▼─────┐
│Voice│      │Safety │    │ Matching │   │GameEngine │
│     │      │Guards │    │          │   │           │
│ VAD │      │ x4    │    │Keyword   │   │GameState  │
│ STT │      │       │    │Matcher   │   │RuleBook   │
│ TTS │      └───────┘    └──────────┘   │Validator  │
└──┬──┘                                  └─────┬─────┘
   │                                           │
┌──▼───────────────────────────────────────────▼─────┐
│                    SERWISY / INFRA                  │
│  ScenarioLoader  │  CsvTelemetryLogger              │
│  AppConfiguration (klucze API)                     │
└─────────────────────────────────────────────────────┘
```

---

## Warstwy aplikacji

### 1. Abstractions (`Abstractions/`)

Wszystkie zależności między warstwami przechodzą przez interfejsy. Zero cyklicznych zależności.

| Interfejs | Odpowiedzialność |
|-----------|-----------------|
| `IAgentBrain` | Kontrakt agenta: `ProcessObservation() → AgentAction` |
| `IGameStateEngine` | Odczyt i zapis stanu gry, walidacja RuleBook |
| `IVoiceActivityDetector` | Wykrywanie aktywności głosowej, zdarzenie `SpeechDetected` |
| `ISpeechTranscriber` | Transkrypcja audio → tekst z poziomem pewności |
| `ISpeechSynthesizer` | Synteza mowy z parametrami emocji; zwraca `(T4, T5)` – znaczniki czasu zmierzone wewnątrz synthesizera |
| `ISafetyNetGuard` | Jeden guard: `EvaluateAsync() → GuardResult` |
| `IKeywordMatcher` | Dopasowanie n-gramów do intencji: `Match() → IntentResult` |
| `IScenarioLoader` | Ładowanie scenariusza z zasobów aplikacji |
| `ITelemetryLogger` | Logowanie zdarzeń, tur i naruszeń do CSV |

### 2. Models (`Models/`)

Czyste rekordy danych bez logiki. Wszystkie snapshoty stanu są niemutowalne (`record`).

```
Models/
  Agent/
    AgentAction          NarrativeText + Emotion + EmotionIntensity + StateCommands
    AgentObservation     SessionId + TurnId + Transcription + Intent + GameState
    EmotionTag           enum: Neutral | Fear | Anger | Sadness | Joy | Suspense | Triumph
    IntentResult         ActionId + Confidence + IsUnknown; static .Unknown
  Audio/
    AudioBuffer          byte[] Data + SampleRate + Channels + CapturedAt (T0)
  Game/
    GameState            Snapshot: Player + Inventory + SceneId + WorldFlags + NpcRelations
    GameStateCommand     Abstract base; 7 concrete types (discriminated union)
    CommandResult        Success + ViolationReason; static .Ok / .Fail()
    PlayerStats          Health, MaxHealth, Mana, MaxMana
    InventoryItem        ItemId + Quantity
  Scenario/
    SceneDefinition      SceneId + NarrativeSeed + AmbientEmotion + Actions + Exits
    SceneAction          ActionId + TriggerKeywords + NarrativeHint + Consequence + Emotion
    RuleBook             HealthFloor/Ceiling + InventoryLimit + KnownItemIds/NpcIds
    ItemDefinition       DisplayName + IsBribable + MinBribeAmount + Weight
    NpcDefinition        DisplayName + IsBribable + BaseRelation + FactionId
  Telemetry/
    TurnTimestamps       SessionId, TurnId, AgentId, T0..T5, IntentActionId, IsUnknown
```

### 3. Services (`Services/`)

Implementacje infrastrukturalne. Wszystkie zarejestrowane jako **Singleton** w DI.

#### Voice

| Klasa | Opis |
|-------|------|
| `ManualVadService` | Push-to-talk: `StartRecordingAsync()` / `StopRecordingAsync()`. T0 = moment zatrzymania nagrania. Zdarzenie `SpeechDetected` przekazuje `AudioBuffer` do orchestratora. |
| `WhisperTranscriber` | POST do `api.openai.com/v1/audio/transcriptions`, model `whisper-1`, język `pl`, format `verbose_json`. Confidence = średnia `avg_logprob` segmentów, mapowana z [-1,0] na [0,1]. |
| `ElevenLabsSynthesizer` | POST do ElevenLabs `v1/text-to-speech/{voiceId}/stream`, model `eleven_multilingual_v2`. Parametry głosu (stability, similarity_boost, style) dobierane według `EmotionTag`. Streaming: `HttpCompletionOption.ResponseHeadersRead`; T4 = moment pierwszych bajtów audio z API; buforuje do 32 KB, następnie ściąga resztę; T5 = tuż przed `player.Play()`. Fallback do `TextToSpeech.Default` gdy brak klucza API; zwraca `(T4, T5)`. |

#### Safety (4 guardy)

Guardy uruchamiane **sekwencyjnie** przed dopasowaniem intencji. Pierwsze niepowodzenie przerwa przetwarzanie tury.

| Guard | Warunek odrzucenia |
|-------|-------------------|
| `MinLengthGuard` | Transkrypcja < 2 słów |
| `ConfidenceThresholdGuard` | Confidence < 0.5 |
| `OutOfScopeGuard` | Regex: pogoda, wiadomości, matematyka, godzina |
| `TranscriptionQualityGuard` | Marker `[BLANK_AUDIO]` lub 3+ powtórzenia tego samego słowa |

#### Matching

`KeywordMatcher` buduje słownik `keyword → actionId` ze słów kluczowych sceny. Dopasowanie przez n-gramy (3 → 2 → 1 słowa, pierwsze trafienie wygrywa). Złożoność: O(1) per lookup w słowniku. Czas < 1 ms.

#### Scenario

`ScenarioLoader` ładuje pliki JSON z zasobów aplikacji przez `FileSystem.OpenAppPackageFileAsync()`. Cache w `ConcurrentDictionary`. Ścieżki: `Scenarios/rulebook.json`, `Scenarios/scenes/{id}.json`, `Scenarios/items.json`, `Scenarios/npcs.json`.

#### Telemetry

`CsvTelemetryLogger` zapisuje wiersze do pliku `telemetry_{yyyyMMdd_HHmmss}.csv` w `FileSystem.AppDataDirectory`. Thread-safe przez `SemaphoreSlim`. Lazy initialization – plik tworzony przy pierwszym zapisie.

### 4. Agents (`Agents/`)

Trzy implementacje `IAgentBrain` + klasy pomocnicze. Szczegóły w [AGENCI.md](AGENCI.md).

### 5. GameEngine (`GameEngine/`)

| Klasa | Opis |
|-------|------|
| `GameStateEngine` | Implementacja `IGameStateEngine`. Wewnętrzny stan mutowalny (`GameStateMutable`), odczyty zwracają niemutowalne snapshoty. Operacje zapisu są atomowe (walidacja wszystkich poleceń przed zastosowaniem). Thread-safe: `SemaphoreSlim(1,1)`. |
| `RuleBookValidator` | Waliduje każde `GameStateCommand` względem `RuleBook`: limit ekwipunku, lista dozwolonych przedmiotów, dostępność przedmiotów do usunięcia. |
| `GameStateMutable` | Wewnętrzny kontener mutowalnego stanu: Health, Mana, CurrentSceneId, Inventory (lista), WorldFlags (słownik), NpcRelations (słownik). |

### 6. Pipeline (`Pipeline/`)

| Klasa | Opis |
|-------|------|
| `OodaOrchestrator` | Główna pętla OODA. Subskrybuje `VAD.SpeechDetected`, uruchamia `ProcessTurnAsync`. Emituje zdarzenia `NarrativeReady`, `TranscriptionReady`, `StatusChanged` dla warstwy UI. |
| `AgentSwitcher` | Słownik `agentId → IAgentBrain`. Właściwość `ActiveAgentId` przełącza agenta w runtime bez restartu sesji (FR-08). |

### 7. UI (`Views/` + `ViewModels/`)

`GameViewModel` (CommunityToolkit.Mvvm, `[ObservableProperty]`) wiąże dane z `GamePage.xaml`. Wszystkie aktualizacje UI przez `MainThread.BeginInvokeOnMainThread`. Komendy: `StartSession`, `StopSession`, `StartRecording`, `StopRecording`, `SwitchAgent`, `ExportData`.

---

## Pełna pętla OODA – opis krok po kroku

```
ProcessTurnAsync(AudioBuffer buffer):

1. [Observe]  t0 = buffer.CapturedAt
              t1 = DateTimeOffset.UtcNow  (STT start)
              result = await transcriber.TranscribeAsync(buffer)
              t2 = result.CompletedAt

2. [Safety]   foreach guard in _guards:
                if !guard.EvaluateAsync(result).Passed:
                  telemetry.LogViolation(...)
                  synthesizer.SpeakAsync("Nie dosłyszałem...")
                  return  ← odrzucenie tury

3. [Orient]   intent = matcher.Match(result.Text)

4. [Decide]   observation = AgentObservation(sessionId, turnId, text, intent, state, t2)
              action = await agent.ProcessObservation(observation)
              t3 = DateTimeOffset.UtcNow

5. [Act/Game] // DET/AFF: DSL-parsed commands; COG: pusta lista (FC już zmieniło stan)
              if action.StateCommands.Count > 0:
                await engine.ExecuteCommandsAsync(action.StateCommands, turnId)
              // ZAWSZE sprawdzamy zmianę sceny – obejmuje też TransitionToScene przez FC
              if engine.CurrentSceneId != state.CurrentSceneId:
                reload scene + reload matcher

6. [Act/TTS]  (t4, t5) = await synthesizer.SpeakAsync(action.NarrativeText, ...)
              // T4, T5 zmierzone wewnątrz ElevenLabsSynthesizer (streaming)

7. [Telemetry] telemetry.LogTurn(TurnTimestamps(t0..t5, ...))
```

---

## Rejestracja DI (`MauiProgram.cs`)

Wszystkie serwisy jako **Singleton** (jeden egzemplarz na cały czas życia aplikacji). UI jako **Transient**.

```csharp
// Audio
services.AddSingleton(AudioManager.Current);

// Infra
services.AddSingleton<IScenarioLoader, ScenarioLoader>();
services.AddSingleton<IKeywordMatcher, KeywordMatcher>();
services.AddSingleton<ITelemetryLogger, CsvTelemetryLogger>();
services.AddSingleton<IGameStateEngine, GameStateEngine>();

// Safety (IEnumerable<ISafetyNetGuard> wstrzykiwane do OodaOrchestrator)
services.AddSingleton<ISafetyNetGuard, MinLengthGuard>();
services.AddSingleton<ISafetyNetGuard, ConfidenceThresholdGuard>();
services.AddSingleton<ISafetyNetGuard, OutOfScopeGuard>();
services.AddSingleton<ISafetyNetGuard, TranscriptionQualityGuard>();

// Voice
services.AddSingleton<ManualVadService>();
services.AddSingleton<IVoiceActivityDetector>(sp => sp.GetRequiredService<ManualVadService>());
services.AddSingleton<ISpeechTranscriber, WhisperTranscriber>();
services.AddSingleton<ISpeechSynthesizer, ElevenLabsSynthesizer>();

// HTTP (osobne klienty dla każdego zewnętrznego API)
services.AddHttpClient<WhisperTranscriber>();
services.AddHttpClient<ElevenLabsSynthesizer>();
services.AddHttpClient("openai", client => {
    client.BaseAddress = new Uri("https://api.openai.com/");
    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {AppConfiguration.OpenAiApiKey}");
});

// Agents
services.AddSingleton<FallbackHandler>();
services.AddSingleton<DeterministicAgent>();
services.AddSingleton<AffectiveAgent>();
services.AddSingleton<CognitiveAgent>();

// IEnumerable<IAgentBrain> dla AgentSwitcher
services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<DeterministicAgent>());
services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<AffectiveAgent>());
services.AddSingleton<IAgentBrain>(sp => sp.GetRequiredService<CognitiveAgent>());
services.AddSingleton<AgentSwitcher>();

// Pipeline + UI
services.AddSingleton<OodaOrchestrator>();
services.AddTransient<GameViewModel>();
services.AddTransient<GamePage>();
```

**Uzasadnienie Singleton vs Transient:**
- Singletony: serwisy utrzymują stan (silnik gry, telemetria, matcher) lub są kosztowne w inicjalizacji (agenci z połączeniami HTTP).
- Transient: `GameViewModel` i `GamePage` – tworzone raz na nawigację, bez globalnego stanu.

---

## Obsługa błędów

| Scenariusz | Reakcja |
|-----------|---------|
| Whisper HTTP error | Log VIOLATION, TTS "nie dosłyszałem", kontynuacja sesji |
| ElevenLabs error | Fallback do `TextToSpeech.Default.SpeakAsync()` |
| Wyjątek w agencie | `FallbackHandler.GetErrorFallback()`, log PIPELINE_ERROR |
| Mikrofon niedostępny | Zdarzenie `RecordingError` → `DisplayAlert` w UI |
| Pusta transkrypcja (< 44 B WAV) | `RecordingError` z komunikatem "Nagranie jest puste" |
