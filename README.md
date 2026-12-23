# Whisperer – Głosowa Platforma Badawcza RPG

**Whisperer** to aplikacja mobilna zbudowana w technologii .NET MAUI 9, służąca jako platforma badawcza do eksperymentu naukowego porównującego trzy warianty agentów AI w grze RPG sterowanej głosem. Uczestnik mówi do mikrofonu, system transkrybuje wypowiedź przez Whisper API, wyznacza intencję przez dopasowanie słów kluczowych (zero LLM w tej fazie) i generuje narrację głosową przez jednego z trzech agentów AI. Każda tura jest mierzona precyzyjnymi znacznikami czasu T0–T5.

---

## Cel badawczy

Eksperyment ma plan **wewnątrzosobowy** (within-subject) – każdy uczestnik testuje wszystkich trzech agentów. Główne hipotezy badawcze:

| Hipoteza | Treść |
|----------|-------|
| **H1** | Latencja Audio-to-Audio istotnie różni się między agentami (DET < AFF < COG) |
| **H2** | Subiektywna ocena jakości narracji (UEQ-S Hedoniczny) jest wyższa dla agentów z LLM |
| **H3** | Jakość głosu TTS (MOS) jest wyższa dla Afektywnego dzięki modulacji emocji |
| **H4** | Kognitywny generuje mniej odpowiedzi „nie rozumiem" (niższy wskaźnik Unknown Intent) |

Wszystkie pomiary odbywają się po stronie klienta (brak backendu), co eliminuje zmienne zakłócające związane z siecią.

---

## Technologie

| Warstwa | Technologia | Wersja |
|---------|-------------|--------|
| Platforma | .NET MAUI | 9 |
| Wzorzec MVVM | CommunityToolkit.Mvvm | 8.x |
| UI toolkit | CommunityToolkit.Maui | 9.x |
| Audio (nagrywanie/odtwarzanie) | Plugin.Maui.Audio | 3.x |
| Transkrypcja mowy (STT) | OpenAI Whisper API | `whisper-1`, język: `pl`, format: `verbose_json` |
| Synteza mowy (TTS) – DeterministicAgent | OS BuiltIn (`TextToSpeech.Default`) | MAUI `TextToSpeech`, polskie locale, zero sieci |
| Synteza mowy (TTS) – AFF/COG | ElevenLabs TTS API | `eleven_multilingual_v2`, endpoint `/stream` |
| Orkiestracja LLM | Microsoft Semantic Kernel | 1.x |
| Model językowy (kognitywny) | OpenAI GPT-4o | Function Calling |
| Model językowy (afektywny) | OpenAI GPT-4o-mini + GPT-4o | 2 wywołania / turę |

**Platformy docelowe:** Windows 10/11 (główna platforma testowa), Android 8+, iOS 15+.

---

## Schemat pętli OODA

Architektura aplikacji opiera się na pętli OODA (Observe–Orient–Decide–Act) realizowanej przez `OodaOrchestrator`. Każda tura głosowa przechodzi przez poniższy łańcuch:

```
 Głos użytkownika
        │
   ┌────▼────┐
   │ OBSERVE │  ManualVadService → AudioBuffer (T0 = stop recording)
   │         │  WhisperTranscriber → TranscriptionResult (T1 → T2)
   └────┬────┘
        │
   ┌────▼────┐
   │ ORIENT  │  4 Safety Guards (MinLength, Confidence, OutOfScope, Quality)
   │         │  KeywordMatcher → IntentResult (n-gram, < 1 ms)
   └────┬────┘
        │
   ┌────▼────┐
   │ DECIDE  │  AgentSwitcher → IAgentBrain.ProcessObservation() (T3)
   │         │  ┌─ DeterministicAgent (0 LLM, < 50 ms TTFT)
   │         │  ├─ AffectiveAgent    (2 LLM: GPT-4o-mini + GPT-4o)
   │         │  └─ CognitiveAgent    (GPT-4o + Function Calling, max 3 rundy)
   └────┬────┘
        │
   ┌────▼────┐
   │   ACT   │  GameStateEngine.ExecuteCommandsAsync() (DET/AFF) lub FC WRITE (COG)
   │         │  Sprawdzenie zmiany sceny → reload matcher jeśli nowa scena
   │         │  ActiveSynthesizer.SpeakAsync() → (T4, T5)
   │         │    ├─ DeterministicAgent → BuiltInSynthesizer (T4≈T5, zero sieci)
   │         │    └─ AFF/COG           → ElevenLabsSynthesizer (streaming, T4 < T5)
   │         │  CsvTelemetryLogger.LogTurn(T0..T5)
   └─────────┘
```

---

## Szybki start

### Wymagania wstępne

- Windows 10 (build 19041+) lub Android 8+
- .NET 9 SDK
- Visual Studio 2022 (17.9+) z pakietem „.NET MAUI" **lub** dotnet CLI
- Klucze API: OpenAI + ElevenLabs

### Krok 1 – Skonfiguruj klucze API

Skopiuj plik szablonu i uzupełnij klucze:

```
Whisperer/AppConfiguration.template.cs  →  Whisperer/AppConfiguration.cs
```

```csharp
public static class AppConfiguration
{
    public const string OpenAiApiKey      = "sk-proj-...";          // platform.openai.com
    public const string ElevenLabsApiKey  = "sk_...";               // elevenlabs.io → Profile
    public const string ElevenLabsVoiceId = "21m00Tcm4TlvDq8ikWAM"; // Rachel (domyślny)
}
```

> **Bezpieczeństwo:** `AppConfiguration.cs` jest w `.gitignore`. Nigdy nie commituj kluczy API. W razie przypadkowego ujawnienia – natychmiast rotuj klucze na platformach dostawców.

### Krok 2 – Zbuduj i uruchom (Windows)

```powershell
cd C:\Users\eusta\Documents\Whisperer\Whisperer\Whisperer
dotnet build -f net9.0-windows10.0.19041.0
dotnet run   -f net9.0-windows10.0.19041.0
```

Alternatywnie: Visual Studio → target **Windows Machine** → F5.

### Krok 3 – Pierwsza sesja

1. Kliknij **Start** – aplikacja inicjalizuje silnik gry (s-01), odtwarza narrację wstępną
2. Panel podpowiedzi pokazuje dostępne akcje jako zielone chipy: `Porozmawiaj z karczmarzem`, `Odpocznij`, `Opuść oberżę`
3. Kliknij **Nagraj**, wypowiedz polecenie, kliknij **Wyślij**
4. Agent przetwarza wypowiedź i odpowiada głosem; nagłówek i ekwipunek aktualizują się
5. Po zakończeniu kliknij **Stop** → pojawi się przycisk **Eksportuj dane sesji**

---

## Struktura projektu

```
Whisperer/
├── Abstractions/          interfejsy (IAgentBrain, IGameStateEngine, ISpeechSynthesizer ...)
├── Agents/
│   ├── DeterministicAgent.cs
│   ├── AffectiveAgent.cs
│   ├── CognitiveAgent.cs
│   ├── FallbackHandler.cs
│   └── Plugins/
│       └── GameEnginePlugin.cs   (14 metod FC: 7 READ + 7 WRITE)
├── GameEngine/
│   ├── GameStateEngine.cs
│   ├── GameStateMutable.cs
│   └── RuleBookValidator.cs
├── Models/
│   ├── Agent/             AgentAction, AgentObservation, EmotionTag, IntentResult
│   ├── Audio/             AudioBuffer
│   ├── Game/              GameState, GameStateCommand (7 typów), PlayerStats, InventoryItem
│   ├── Scenario/          SceneDefinition, SceneAction (z DisplayLabel), RuleBook, ItemDefinition, NpcDefinition
│   └── Telemetry/         TurnTimestamps
├── Pipeline/
│   ├── OodaOrchestrator.cs
│   └── AgentSwitcher.cs
├── Services/
│   ├── Voice/             ManualVadService, WhisperTranscriber, ElevenLabsSynthesizer
│   ├── Safety/            MinLengthGuard, ConfidenceThresholdGuard, OutOfScopeGuard, TranscriptionQualityGuard
│   ├── Matching/          KeywordMatcher
│   ├── Scenario/          ScenarioLoader
│   └── Telemetry/         CsvTelemetryLogger
├── ViewModels/            GameViewModel
├── Views/                 GamePage.xaml
├── Resources/Raw/
│   └── Scenarios/
│       ├── rulebook.json
│       ├── items.json
│       ├── npcs.json
│       └── scenes/        s-01.json … s-04.json
├── Platforms/             Android, iOS, Windows
├── AppConfiguration.cs    (poza repozytorium – klucze API)
├── AppConfiguration.template.cs
└── docs/                  dokumentacja techniczna (ten folder)
```

---

## Dokumentacja szczegółowa

| Dokument | Opis |
|----------|------|
| [ARCHITEKTURA.md](Whisperer\docs\ARCHITEKTURA.md) | Diagram komponentów, OODA loop krok po kroku, interfejsy, DI, obsługa błędów |
| [AGENCI.md](Whisperer\docs\AGENCI.md) | Opis 3 agentów, GameEnginePlugin, FallbackHandler, parametry LLM, tabela porównawcza |
| [SCENARIUSZ.md](Whisperer\docs\SCENARIUSZ.md) | Sceny, przedmioty, NPC-e, DSL konsekwencji, panel podpowiedzi, przewodnik przejścia |
| [TELEMETRIA.md](Whisperer\docs\TELEMETRIA.md) | Definicja T0–T5, format CSV, metryki badawcze, skrypty analizy |
| [PROTOKOL_BADANIA.md](Whisperer\docs\PROTOKOL_BADANIA.md) | Flow sesji, kwestionariusze UEQ-S i MOS, kontrabalansowanie, analiza statystyczna |
| [KONFIGURACJA.md](Whisperer\docs\KONFIGURACJA.md) | Klucze API, build, uprawnienia, tryb fallback, rozwiązywanie problemów |

---

## Koszty API (szacunek na sesję ~15 min, ~20 tur)

| Usługa | Model | Stawka | Koszt/sesja |
|--------|-------|--------|------------|
| OpenAI Whisper | `whisper-1` | $0.006/min | ~$0.09 |
| OpenAI GPT-4o-mini | sentiment (AFF) | $0.15/1M tok. | ~$0.02 |
| OpenAI GPT-4o | rewrite (AFF) + FC (COG) | $2.50/1M tok. | ~$0.08 |
| ElevenLabs TTS | `eleven_multilingual_v2` | $0.18/1000 znaków | ~$0.15 |
| **Łącznie** | | | **~$0.34–0.44/uczestnika** |

Przy N=20 uczestników: ~**$7–9 łącznie**.

Jeśli klucze nie są skonfigurowane, aplikacja działa w **trybie fallback** (wbudowany TTS systemu, brak STT) – przydatne do testowania UI bez kosztów.
