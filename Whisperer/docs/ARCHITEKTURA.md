# Architektura systemu Whisperer

## Diagram komponentów

```
┌──────────────────────────────────────────────────────────────────────────┐
│                             WARSTWA UI                                   │
│   GamePage.xaml  ←binding→  GameViewModel  (CommunityToolkit.Mvvm)      │
│   • NarrativeText, TranscriptionText, PipelineStatus                    │
│   • PlayerHealth/Mana, InventoryItems, AvailableActionHints             │
│   • CurrentSceneName, ActiveAgentId, IsSessionActive, IsRecording       │
│   • Commands: Start/Stop/StartRec/StopRec/SwitchAgent/ExportData        │
└─────────────────────────────┬────────────────────────────────────────────┘
                              │ RelayCommands / events
┌─────────────────────────────▼────────────────────────────────────────────┐
│                         PIPELINE (OODA)                                  │
│                                                                          │
│   OodaOrchestrator                                                       │
│     events: NarrativeReady, TranscriptionReady, StatusChanged           │
│     sessionId (8-hex GUID), turnId (Interlocked.Increment)              │
│          │                                                               │
│   AgentSwitcher ── Dictionary<string, IAgentBrain>                      │
│     ActiveAgentId: "deterministic" | "affective" | "cognitive"          │
│          │                                                               │
│   ┌──────┴──────────────────┐                                           │
│   DeterministicAgent        AffectiveAgent         CognitiveAgent        │
│   (0 LLM)                   (GPT-4o-mini + 4o)     (GPT-4o + FC)        │
│                                                     GameEnginePlugin     │
│                                                     14 [KernelFunction]  │
└──┬──────────┬──────────────────┬───────────────────────────┬────────────┘
   │          │                  │                           │
┌──▼──┐   ┌───▼───┐        ┌─────▼────┐               ┌─────▼─────┐
│Voice│   │Safety │        │ Matching │               │GameEngine │
│     │   │Guards │        │          │               │           │
│ VAD │   │x4 seq.│        │Keyword   │               │GameState  │
│ STT │   │       │        │Matcher   │               │Mutable    │
│ TTS │   └───────┘        │n-gram    │               │RuleBook   │
└──┬──┘                    │O(1) dict │               │Validator  │
   │                       └──────────┘               └─────┬─────┘
   │                                                         │
┌──▼─────────────────────────────────────────────────────────▼──────────┐
│                        SERWISY / INFRA                                  │
│   ScenarioLoader (ConcurrentDictionary cache, FileSystem.OpenAppPkg)   │
│   CsvTelemetryLogger (SemaphoreSlim, lazy StreamWriter)                │
│   AppConfiguration (klucze API – poza repozytorium)                    │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## Warstwy aplikacji

### 1. Abstractions (`Abstractions/`)

Wszystkie zależności między warstwami przechodzą przez interfejsy. Zero cyklicznych zależności. Żaden serwis nie zależy bezpośrednio od konkretnej implementacji innego.

| Interfejs | Odpowiedzialność | Kluczowa sygnatura |
|-----------|-----------------|-------------------|
| `IAgentBrain` | Kontrakt agenta AI | `Task<AgentAction> ProcessObservation(AgentObservation, ct)` |
| `IGameStateEngine` | Odczyt i zapis stanu gry, zdarzenia zmiany | `GameState GetCurrentState(); event StateChanged` |
| `IVoiceActivityDetector` | Wykrywanie aktywności głosowej | `event SpeechDetected<AudioBuffer>` |
| `ISpeechTranscriber` | Transkrypcja audio → tekst z pewnością | `Task<TranscriptionResult> TranscribeAsync(AudioBuffer, ct)` |
| `ISpeechSynthesizer` | Synteza mowy; zwraca znaczniki czasu T4/T5 | `Task<(T4, T5)> SpeakAsync(text, emotion, intensity, ct)` |
| `ISafetyNetGuard` | Jeden guard walidacyjny | `Task<GuardResult> EvaluateAsync(TranscriptionResult)` |
| `IKeywordMatcher` | Dopasowanie n-gramów do intencji | `IntentResult Match(string text)` |
| `IScenarioLoader` | Ładowanie zasobów scenariusza | `Task<SceneDefinition> LoadSceneAsync(sceneId)` |
| `ITelemetryLogger` | Logowanie zdarzeń, tur i naruszeń | `void LogTurn(TurnTimestamps); void LogViolation(...)` |

### 2. Models (`Models/`)

Czyste rekordy danych bez logiki. Wszystkie snapshoty stanu gry są niemutowalne (`record`). Wewnętrzny stan mutowalny zamknięty w `GameStateMutable` (w `GameEngine/`).

```
Models/
  Agent/
    AgentAction          NarrativeText + Emotion + EmotionIntensity + StateCommands + ResolvedActionId?
    AgentObservation     SessionId + TurnId + Transcription + Intent + GameState + T2
    EmotionTag           enum: Neutral | Fear | Anger | Sadness | Joy | Suspense | Triumph
    IntentResult         ActionId + Confidence + IsUnknown; static .Unknown
  Audio/
    AudioBuffer          byte[] Data + SampleRate + Channels + CapturedAt (T0)
  Game/
    GameState            Snapshot: Player + Inventory (ReadOnly) + SceneId + WorldFlags + NpcRelations
    GameStateCommand     abstract record – 7 typów (discriminated union):
                           ModifyHealthCommand(int Delta)
                           ModifyManaCommand(int Delta)
                           AddInventoryCommand(string ItemId)
                           RemoveInventoryCommand(string ItemId)
                           SetWorldFlagCommand(string Key, bool Value)
                           TransitionSceneCommand(string SceneId)
                           ModifyNpcRelationCommand(string NpcId, int Delta)
    CommandResult        Success + ViolationReason; static .Ok / .Fail(reason)
    PlayerStats          Health, MaxHealth, Mana, MaxMana
    InventoryItem        ItemId + Quantity
  Scenario/
    SceneDefinition      SceneId + DisplayName + NarrativeSeed + AmbientEmotion + Actions + Exits
    SceneAction          ActionId + TriggerKeywords + NarrativeHint + Consequence + Emotion + DisplayLabel
                         + RequiredFlags? (dict<string,bool>) + BlockedNarrative + BlockedConsequence
    RuleBook             HealthFloor/Ceiling + InventoryLimit + KnownItemIds/NpcIds
    ItemDefinition       DisplayName + IsBribable + MinBribeAmount + Weight
    NpcDefinition        DisplayName + IsBribable + BaseRelation + FactionId
  Telemetry/
    TurnTimestamps       SessionId, TurnId, AgentId, IntentActionId, IsUnknownIntent,
                         NarrativeLength, T0..T5 (DateTimeOffset)
```

**`SceneAction.DisplayLabel`** (opcjonalne pole, `string DisplayLabel = ""`): czytelna dla użytkownika etykieta akcji wyświetlana w panelu podpowiedzi (np. `"Przekup strażnika"` zamiast `"bribe_guard"`). Pobierana z pola `"displayLabel"` w pliku JSON sceny.

### 3. Services (`Services/`)

Wszystkie serwisy zarejestrowane jako **Singleton** w DI.

#### Voice

| Klasa | Opis |
|-------|------|
| `ManualVadService` | Push-to-talk: `StartRecordingAsync()` / `StopRecordingAsync()`. T0 = `DateTimeOffset.UtcNow` w momencie zatrzymania nagrania. Sprawdza minimum 44 bajtów (nagłówek WAV). Zdarzenie `SpeechDetected<AudioBuffer>`. Zdarzenie `RecordingError<string>` przy błędzie mikrofonu. |
| `WhisperTranscriber` | POST do `api.openai.com/v1/audio/transcriptions`, model `whisper-1`, język `pl`, format `verbose_json`. Confidence = `1.0 + avg(avg_logprob segmentów)` – mapuje zakres [-1, 0] na [0, 1]. Zwraca `TranscriptionResult(text, confidence, T1, CompletedAt=T2)`. |
| `ElevenLabsSynthesizer` | Streaming TTS: POST do `/v1/text-to-speech/{voiceId}/stream`, `HttpCompletionOption.ResponseHeadersRead`. Bufor wstępny 32 KB. T4 = pierwsze bajty z API; T5 = przed `player.Play()`. Parametry głosu (stability, similarity_boost, style) dobierane wg `EmotionTag`. Fallback do `TextToSpeech.Default` gdy brak klucza. Zwraca `(T4, T5)`. Używana przez **AffectiveAgent** i **CognitiveAgent**. |
| `BuiltInSynthesizer` | TTS bez sieci: `TextToSpeech.Default.SpeakAsync()` (MAUI). Polskie locale (`pl-*`) cachowane przy pierwszym wywołaniu (`GetLocalesAsync()`). Emocja/intensywność ignorowane (OS nie obsługuje modulacji głosu). **T4 ≈ T5 ≈ moment wywołania** (brak bufora streamingowego). Zwraca `(T4, T5)`. Używana wyłącznie przez **DeterministicAgent** – ustanawia latencyjną linię bazową bez żadnych zależności sieciowych. |

#### Safety (4 guardy, uruchamiane sekwencyjnie)

Pierwsze niepowodzenie przerywa przetwarzanie tury. Logowany jest wiersz `VIOLATION` w telemetrii, TTS wypowiada „Nie dosłyszałem", tura jest pomijana.

| Guard | Klasa | Warunek odrzucenia | Komunikat |
|-------|-------|--------------------|-----------|
| MinLength | `MinLengthGuard` | Liczba słów < 2 | `"Transcription too short: N word(s)"` |
| Confidence | `ConfidenceThresholdGuard` | Confidence < 0.5 | `"Low confidence: 0.XX"` |
| OutOfScope | `OutOfScopeGuard` | Regex: pogoda, wiadomości, matematyka, godzina | `"Out-of-scope topic detected"` |
| Quality | `TranscriptionQualityGuard` | Marker `[BLANK_AUDIO]`/`(inaudible)` lub 3+ powtórzenia tego samego słowa pod rząd | `"Audio noise marker detected"` / `"Excessive word repetition detected"` |

#### Matching

`KeywordMatcher` buduje płaski słownik `string → string` (keyword → actionId) ze wszystkich słów kluczowych załadowanej sceny. Dopasowanie przez n-gramy (3 → 2 → 1 słowa, pierwsze trafienie wygrywa). Tokenizacja po białych znakach i znakach interpunkcyjnych. Wyszukiwanie case-insensitive. Złożoność O(1) per lookup. Czas < 1 ms.

#### Scenario

`ScenarioLoader` ładuje pliki JSON z zasobów aplikacji przez `FileSystem.OpenAppPackageFileAsync()`. Cache per typ zasobu w `ConcurrentDictionary` (sceny) i prywatnych polach (rulebook, items, npcs). Ścieżki w zasobach: `Scenarios/rulebook.json`, `Scenarios/scenes/{id}.json`, `Scenarios/items.json`, `Scenarios/npcs.json`. Walidacja konsekwencji DSL przy ładowaniu sceny – rzuca `InvalidOperationException` dla nieznanych typów komend. Opcja `PropertyNameCaseInsensitive = true` w `JsonSerializerOptions`.

#### Telemetry

`CsvTelemetryLogger` zapisuje wiersze do pliku `telemetry_{yyyyMMdd_HHmmss}.csv` w `FileSystem.AppDataDirectory`. Lazy initialization – `StreamWriter` tworzony przy pierwszym `LogTurn`. Thread-safe przez `SemaphoreSlim(1,1)`. Właściwość `FilePath` udostępnia ścieżkę do pliku (dla UI i debugowania).

### 4. Agents (`Agents/`)

Trzy implementacje `IAgentBrain` + klasy pomocnicze. Szczegóły w [AGENCI.md](AGENCI.md).

### 5. GameEngine (`GameEngine/`)

| Klasa | Opis |
|-------|------|
| `GameStateEngine` | Implementacja `IGameStateEngine`. Wewnętrzny mutowalny stan `GameStateMutable`. Odczyty zwracają niemutowalne snapshoty (`GameState`). Thread-safe: `SemaphoreSlim(1,1)`. Inicjalizacja: `InitializeAsync()` – ustawia ekwipunek startowy, relacje NPC, scenę startową. Atomic execute: `ExecuteCommandsAsync` waliduje wszystkie polecenia, a dopiero po walidacji wszystkich stosuje je. |
| `RuleBookValidator` | Waliduje każde `GameStateCommand` względem `RuleBook`. Wynik: `CommandResult.Ok` lub `CommandResult.Fail(reason)`. |
| `GameStateMutable` | Kontener mutowalnego stanu: Health=100, MaxHealth=100, Mana=100, MaxMana=100, CurrentSceneId="s-01", Inventory (lista), WorldFlags (słownik), NpcRelations (słownik). Metoda `ToSnapshot()` tworzy niemutowalny `GameState`. |

**Zasady walidacji `RuleBookValidator`:**

| Typ komendy | Warunek odrzucenia | Clampowanie |
|-------------|-------------------|-------------|
| `ModifyHealthCommand` | Zawsze OK | Health clampowane do [HealthFloor, HealthCeiling] |
| `ModifyManaCommand` | Zawsze OK | Mana clampowana do [0, MaxMana] |
| `AddInventoryCommand` | Inventory.Count ≥ InventoryLimit (10) lub ItemId nie ma w KnownItemIds | — |
| `RemoveInventoryCommand` | ItemId nie jest w aktualnym ekwipunku | — |
| `SetWorldFlagCommand` | Zawsze OK | — |
| `TransitionSceneCommand` | Zawsze OK (wstępna walidacja w `GameEnginePlugin.TransitionToScene`) | — |
| `ModifyNpcRelationCommand` | Zawsze OK | — |

**`ParseConsequenceString(string)`** – statyczna metoda `GameStateEngine`; parsuje pipe-delimited DSL na `List<GameStateCommand>`. Używana przez `DeterministicAgent` i `AffectiveAgent`.

### 6. Pipeline (`Pipeline/`)

| Klasa | Opis |
|-------|------|
| `OodaOrchestrator` | Główna pętla OODA. Subskrybuje `VAD.SpeechDetected` → uruchamia `ProcessTurnAsync` (fire-and-forget). `sessionId` = 8-znakowy hex GUID generowany przy `StartSessionAsync`. `turnId` inkrementowany przez `Interlocked.Increment`. Emituje zdarzenia: `NarrativeReady`, `TranscriptionReady`, `StatusChanged` dla `GameViewModel`. Przyjmuje w konstruktorze **oba** syntezatory (`ElevenLabsSynthesizer`, `BuiltInSynthesizer`); właściwość `ActiveSynthesizer` wybiera odpowiedni na podstawie `AgentSwitcher.ActiveAgentId` (DET → BuiltIn, pozostałe → ElevenLabs). Pole `_scenarioEnded` blokuje dalsze tury po ustawieniu flagi `ending_*` w S-04 – zapobiega wielokrotnym sprzecznym zakończeniom; po blokadzie syntezator wypowiada komunikat zamknięcia scenariusza. |
| `AgentSwitcher` | Słownik `agentId → IAgentBrain` budowany z `IEnumerable<IAgentBrain>` (DI multi-registration). Właściwość `ActiveAgentId` z walidacją. `AvailableAgentIds` zwraca listę kluczy. Zmiana aktywnego agenta w runtime nie przerywa bieżącej sesji (FR-08). |

### 7. UI (`Views/` + `ViewModels/`)

**`GameViewModel`** (CommunityToolkit.Mvvm, `[ObservableProperty]`):

| Właściwość / kolekcja | Typ | Opis |
|----------------------|-----|------|
| `NarrativeText` | `string` | Tekst narracji; aktualizowany przez `NarrativeReady` |
| `TranscriptionText` | `string` | Ostatnia transkrypcja; aktualizowany przez `TranscriptionReady` |
| `PipelineStatus` | `string` | Status pipeline: `"Słuchanie"`, `"Nagrywanie…"`, `"Transkrypcja…"`, `"Wnioskowanie [x]…"`, `"Synteza mowy…"` |
| `PlayerHealth` / `PlayerMana` | `int` | Aktualne statystyki gracza |
| `HealthRatio` / `ManaRatio` | `double` | Procenty do pasków postępu |
| `CurrentSceneName` | `string` | Wyświetlana nazwa sceny (nie ID); ustawiana przez `RefreshHintsAsync` |
| `ActiveAgentId` | `string` | Aktywny agent: `"deterministic"` / `"affective"` / `"cognitive"` |
| `IsSessionActive` | `bool` | Sesja aktywna – steruje widocznością elementów UI |
| `IsRecording` | `bool` | Trwa nagrywanie |
| `HasTelemetryData` | `bool` | Dostępne dane CSV do eksportu |
| `InventoryItems` | `ObservableCollection<string>` | Lista nazw (`DisplayName`) przedmiotów w ekwipunku |
| `AvailableActionHints` | `ObservableCollection<string>` | Etykiety dostępnych akcji bieżącej sceny (`DisplayLabel` lub `ActionId`) |

Metoda `RefreshHintsAsync()` ładuje bieżącą scenę przez `IScenarioLoader`, aktualizuje `CurrentSceneName` i `AvailableActionHints`. Wywoływana przy starcie sesji i przy każdej zmianie stanu gry.

**`GamePage.xaml`** – layout 8 wierszy (Rows: 0=nagłówek, 1=HP/MP, 2=narracja, 3=podpowiedzi, 4=transkrypcja, 5=ekwipunek, 6=kontrolki, 7=eksport):

| Wiersz | Element | Opis |
|--------|---------|------|
| Row 0 | `Grid` 2 kolumny | Lewa: `CurrentSceneName`; prawa: `[AgentId]` |
| Row 1 | `Grid` z paskami | HP bar (czerwony #CC2200) + MP bar (niebieski #1A4A8A) z etykietami i wartościami |
| Row 2 | `Border` + `ScrollView` | Narracja – czcionka 16pt, pergaminowy kolor #D4C5A9, minimalna wysokość 200 |
| Row 3 | `StackLayout` + `CollectionView` | Podpowiedzi akcji – poziomy scroll zielonych chipów; widoczne gdy `IsSessionActive` |
| Row 4 | `StackLayout` | Transkrypcja (szary kursyw) + PipelineStatus |
| Row 5 | `CollectionView` | Ekwipunek – poziomy scroll czerwonych obramowanych chipów |
| Row 6 | `Grid` 2 wiersze | Start/Nagraj/Wyślij/Stop + przełącznik agentów (3 przyciski) |
| Row 7 | `Button` | Eksport danych; widoczny gdy `HasTelemetryData` |

---

## Pełna pętla OODA – opis krok po kroku

```
ProcessTurnAsync(AudioBuffer buffer):

1. [Observe]
   t0 = buffer.CapturedAt  (ustawione przez ManualVadService.StopRecordingAsync)
   SetStatus("Transkrypcja…")
   t1 = DateTimeOffset.UtcNow  (przed wysłaniem do Whisper)
   transcription = await transcriber.TranscribeAsync(buffer)
   t2 = transcription.CompletedAt  (ustawione wewnątrz WhisperTranscriber)
   TranscriptionReady(transcription.Text) → UI

2. [Safety Net – 4 guardy, sekwencyjnie]
   foreach guard in _guards:
     result = await guard.EvaluateAsync(transcription)
     if !result.Passed:
       telemetry.LogViolation("GUARD_" + guard.GuardName, turnId, agentId, reason)
       synthesizer.SpeakAsync("Nie dosłyszałem. Spróbuj jeszcze raz.", Neutral, 0.3)
       SetStatus("Słuchanie")
       return  ← tura odrzucona

3. [Orient]
   intent = matcher.Match(transcription.Text)
   // IntentResult: ActionId + Confidence + IsUnknown
   // Algorytm: 3-gram → 2-gram → 1-gram; O(1) dict lookup

4. [Decide]
   SetStatus("Wnioskowanie [agentId]…")
   state = engine.GetCurrentState()
   observation = new AgentObservation(sessionId, turnId, text, intent, state, t2)
   t3Start = DateTimeOffset.UtcNow
   action = await agentSwitcher.ActiveAgent.ProcessObservation(observation)
   t3 = DateTimeOffset.UtcNow
   NarrativeReady(action.NarrativeText) → UI

5. [Act – Game State]
   // DET/AFF: StateCommands zawiera sparsowane polecenia DSL
   if action.StateCommands.Count > 0:
     await engine.ExecuteCommandsAsync(action.StateCommands, turnId)
   // COG: StateCommands jest puste (FC WRITE tools zastosowały zmiany bezpośrednio)
   
   // ZAWSZE sprawdzamy zmianę sceny – obejmuje oba przypadki:
   // • DET/AFF: transition:s-XX z DSL
   // • COG: TransitionToScene przez FC
   newSceneId = engine.GetCurrentState().CurrentSceneId
   if newSceneId != state.CurrentSceneId:
     newScene = await loader.LoadSceneAsync(newSceneId)
     matcher.LoadScene(newScene)  ← reload słownika n-gramów

6. [Act – TTS]
   SetStatus("Synteza mowy…")
   // ActiveSynthesizer: BuiltInSynthesizer gdy AgentId=="deterministic",
   //                    ElevenLabsSynthesizer dla "affective" i "cognitive"
   (t4, t5) = await ActiveSynthesizer.SpeakAsync(
       action.NarrativeText, action.Emotion, action.EmotionIntensity)
   // BuiltIn (DET):  T4 ≈ T5 ≈ moment wywołania (zero sieci)
   // ElevenLabs (AFF/COG): T4 = pierwsze bajty ze stream; T5 = tuż przed player.Play()

7. [Telemetry]
   telemetry.LogTurn(TurnTimestamps(
       sessionId, turnId, agentId,
       intent.ActionId, intent.IsUnknown,
       action.NarrativeText.Length,
       t0, t1, t2, t3, t4, t5))

8. [Koniec scenariusza – jednorazowe, po pierwszej turze z flagą ending_*]
   jeśli !_scenarioEnded i WorldFlags zawiera f.Key.StartsWith("ending_") i f.Value=true:
     _scenarioEnded = true
     await ActiveSynthesizer.SpeakAsync(
         "Tym samym kończy się twoja historia w Arenveil...", Neutral, 0.5)

9. [Cleanup]
   SetStatus(_scenarioEnded ? "Przygoda zakończona — naciśnij Stop" : "Słuchanie")
   jeśli _scenarioEnded: kolejne wejścia do ProcessTurnAsync są ignorowane
```

---

## Rejestracja DI (`MauiProgram.cs`)

Wszystkie serwisy jako **Singleton** (jeden egzemplarz przez cały czas życia aplikacji). UI jako **Transient** (nowa instancja per nawigacja).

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
// DeterministicAgent → BuiltInSynthesizer (zero-latency, brak sieci)
// AffectiveAgent / CognitiveAgent → ElevenLabsSynthesizer (voice modulation)
// ISpeechSynthesizer jako interfejs rozwiązuje się do ElevenLabs (konsumenci legacy)
services.AddSingleton<ElevenLabsSynthesizer>();
services.AddSingleton<BuiltInSynthesizer>();
services.AddSingleton<ISpeechSynthesizer>(sp => sp.GetRequiredService<ElevenLabsSynthesizer>());

// HTTP (osobne named/typed klienty per zewnętrzne API)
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
- **Singleton:** serwisy utrzymują stan (silnik gry, telemetria, matcher, loader cache) lub są kosztowne w inicjalizacji (agenci z połączeniami HTTP, Semantic Kernel).
- **Transient:** `GameViewModel` i `GamePage` – nie mają globalnego stanu; tworzone raz per nawigacja.

**Uwaga na `CognitiveAgent`:** Choć sam agent jest Singletonem, `Kernel` Semantic Kernel jest tworzony **per tura** wewnątrz `BuildKernel(sessionId, turnId)`. Jest to celowe – umożliwia wstrzyknięcie do `GameEnginePlugin` właściwego `turnId` dla bieżącej tury.

---

## Obsługa błędów

| Scenariusz | Zachowanie |
|-----------|-----------|
| Guard nie przeszedł | Log `GUARD_*` VIOLATION, TTS „Nie dosłyszałem", kontynuacja sesji |
| Whisper HTTP error | Wyjątek propaguje do `catch` w `ProcessTurnAsync` → log `PIPELINE_ERROR` → TTS fallback |
| ElevenLabs HTTP error | Wyjątek w `SpeakAsync` → propaguje → `catch` w `ProcessTurnAsync` → log `PIPELINE_ERROR` → TTS „Narracja się urywa" przez `ActiveSynthesizer` |
| Pusty klucz API | AFF/COG: fallback do wbudowanego TTS; działają jak DeterministicAgent. DET: BuiltInSynthesizer zawsze aktywny (nie zależy od klucza). |
| Wyjątek w agencie | `catch` w `ProcessObservation` → `FallbackHandler.GetErrorFallback()` |
| Wyjątek w `ProcessTurnAsync` | `catch(Exception)` → log `PIPELINE_ERROR` → TTS „Narracja się urywa" |
| Mikrofon niedostępny | `RecordingError` event → `DisplayAlert` w UI, `IsRecording = false` |
| Puste nagranie (< 44 B WAV) | `RecordingError` event z komunikatem „Nagranie jest puste" |
| `StateCommands` odrzucone przez RuleBook | `CommandResult.Fail(reason)` → `_engine.ExecuteCommandsAsync` loguje `RULE_VIOLATION` |
| FC WRITE odrzucone przez RuleBook | `GameEnginePlugin` loguje `RULE_VIOLATION_FC`, zwraca `[REJECTED]` do LLM |

---

## Decyzje projektowe

| Decyzja | Uzasadnienie |
|---------|-------------|
| Push-to-talk zamiast VAD automatycznego | Eliminuje fałszywe aktywacje; T0 jest precyzyjnie zdefiniowane |
| Semantic Kernel per tura (nie singleton) | Umożliwia wstrzyknięcie `turnId` do `GameEnginePlugin` per tura |
| Streaming ElevenLabs (`/stream`) | Zmniejsza T4 (oczekiwanie na pierwszy bajt) vs. download pełnego pliku |
| Bufor 32 KB przed odtwarzaniem | Plugin.Maui.Audio nie obsługuje streamu czytanego na bieżąco; 32 KB ≈ 2s MP3 128kbps |
| Client-side telemetria (bez serwera) | Eliminuje zmienne zakłócające latencję sieciową w pomiarach |
| `StateCommands = []` dla CognitiveAgent | FC WRITE tools bezpośrednio modyfikują stan; uniknięcie podwójnego aplikowania zmian |
| Zawsze sprawdzana zmiana sceny w OODA | Obsługuje zarówno DSL `transition:` (DET/AFF) jak i `TransitionToScene` przez FC (COG) |
| Dual-synthesizer w `OodaOrchestrator` | `ISpeechSynthesizer` DI może rozwiązać tylko jedną implementację. Rozwiązanie: oba syntezatory wstrzykiwane jako konkretne typy; `ActiveSynthesizer` dobiera odpowiedni w czasie wywołania na podstawie `AgentSwitcher.ActiveAgentId`. Latencja TTS DET = 0 ms sieciowych; AFF/COG = streaming ElevenLabs. |
| `SceneAction.RequiredFlags` + `IsAvailableFor` | Keyword-matcher nie wspiera warunkowej dostępności akcji. Warunek sprawdzany jest w agentach (po dopasowaniu słowa kluczowego): DET/AFF wracają `BlockedNarrative`; COG zeruje `sceneAction` i pozwala LLM improwizować z kontekstem flag. |
