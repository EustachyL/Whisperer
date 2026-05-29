# Whisperer – Głosowa Platforma Badawcza RPG

**Whisperer** to aplikacja mobilna zbudowana w technologii .NET MAUI 9, służąca jako platforma badawcza do eksperymentu naukowego porównującego trzy warianty agentów AI w grze RPG sterowanej głosem. Uczestnik mówi do mikrofonu, system transkrybuje wypowiedź, wyznacza intencję i generuje narrację głosową przez jednego z trzech agentów.

## Cel badawczy

Eksperyment porównuje trzy architektury agentów AI pod kątem:
- **Latencji percepcyjnej** (Audio-to-Audio, TTFT)
- **Jakości narracji** (MOS – Mean Opinion Score)
- **Doświadczenia użytkownika** (UEQ-S)
- **Zgodności z regułami gry** (Rule Violation Rate)

Wszystkie pomiary odbywają się po stronie klienta (brak backendu), co eliminuje zmienne zakłócające związane z siecią.

---

## Technologie

| Warstwa | Technologia | Wersja |
|---------|-------------|--------|
| Platforma | .NET MAUI | 9 |
| Wzorzec MVVM | CommunityToolkit.Mvvm | 8.x |
| UI toolkit | CommunityToolkit.Maui | 9.x |
| Audio (nagrywanie/odtwarzanie) | Plugin.Maui.Audio | 3.x |
| Transkrypcja mowy | OpenAI Whisper API | whisper-1 |
| Synteza mowy | ElevenLabs TTS API | eleven_multilingual_v2 |
| Orkiestracja LLM | Microsoft Semantic Kernel | 1.x |
| Model językowy | OpenAI GPT-4o / GPT-4o-mini | – |

**Platformy docelowe:** Windows 10/11 (główna platforma testowa), Android, iOS.

---

## Schemat pętli OODA

```
 Głos użytkownika
        │
   ┌────▼────┐
   │ OBSERVE │  ManualVadService → AudioBuffer (T0)
   │         │  WhisperTranscriber → TranscriptionResult (T1 → T2)
   └────┬────┘
        │
   ┌────▼────┐
   │ ORIENT  │  4 Safety Guards (MinLength, Confidence, OutOfScope, Quality)
   │         │  KeywordMatcher → IntentResult (<1 ms)
   └────┬────┘
        │
   ┌────▼────┐
   │ DECIDE  │  AgentSwitcher → IAgentBrain.ProcessObservation() (T3)
   │         │  ┌─ DeterministicAgent (0 LLM)
   │         │  ├─ AffectiveAgent    (2 LLM)
   │         │  └─ CognitiveAgent    (GPT-4o + FC)
   └────┬────┘
        │
   ┌────▼────┐
   │   ACT   │  GameStateEngine.ExecuteCommandsAsync()
   │         │  ElevenLabsSynthesizer.SpeakAsync() (T4 → T5)
   │         │  CsvTelemetryLogger.LogTurn(T0..T5)
   └─────────┘
```

---

## Szybki start

### Wymagania wstępne

- Windows 10 19041+ lub Android 8+
- .NET 9 SDK
- Visual Studio 2022 (17.9+) lub `dotnet CLI`
- Klucze API: OpenAI + ElevenLabs

### Krok 1 – Skonfiguruj klucze API

Skopiuj plik szablonu i uzupełnij klucze:

```
Whisperer/AppConfiguration.template.cs  →  Whisperer/AppConfiguration.cs
```

```csharp
public static class AppConfiguration
{
    public const string OpenAiApiKey     = "sk-...";
    public const string ElevenLabsApiKey = "sk_...";
    public const string ElevenLabsVoiceId = "21m00Tcm4TlvDq8ikWAM";
}
```

> **Uwaga:** `AppConfiguration.cs` jest w `.gitignore`. Nigdy nie commituj kluczy.

### Krok 2 – Zbuduj i uruchom (Windows)

```powershell
cd Whisperer
dotnet build -f net9.0-windows10.0.19041.0
dotnet run   -f net9.0-windows10.0.19041.0
```

Alternatywnie: Visual Studio → target **Windows Machine** → F5.

### Krok 3 – Pierwsza sesja

1. Kliknij **Start** – aplikacja inicjalizuje silnik gry i odtwarza narrację wstępną
2. Kliknij **Nagraj**, wypowiedz polecenie, kliknij **Wyślij**
3. Agent przetwarza wypowiedź i odpowiada głosem
4. Po zakończeniu kliknij **Stop** → pojawi się przycisk **Eksportuj dane sesji**

---

## Struktura projektu

```
Whisperer/
├── Abstractions/          interfejsy (IAgentBrain, IGameStateEngine, ...)
├── Agents/                3 implementacje agentów + FallbackHandler
├── GameEngine/            GameStateEngine, RuleBookValidator
├── Models/                modele danych (Agent, Audio, Game, Scenario, Telemetry)
├── Pipeline/              OodaOrchestrator, AgentSwitcher
├── Services/              Voice, Safety, Matching, Scenario, Telemetry
├── ViewModels/            GameViewModel
├── Views/                 GamePage.xaml
├── Resources/Raw/
│   └── Scenarios/         rulebook.json, items.json, npcs.json, scenes/*.json
├── Platforms/             Android, iOS, Windows
└── docs/                  dokumentacja techniczna (ten folder)
```

---

## Dokumentacja szczegółowa

| Dokument | Opis |
|----------|------|
| [ARCHITEKTURA.md](ARCHITEKTURA.md) | Diagram komponentów, OODA loop, rejestracja DI |
| [AGENCI.md](AGENCI.md) | Opis 3 agentów, parametry LLM, tabela porównawcza |
| [SCENARIUSZ.md](SCENARIUSZ.md) | Sceny, przedmioty, NPC-e, DSL konsekwencji |
| [TELEMETRIA.md](TELEMETRIA.md) | Definicja T0–T5, format CSV, analiza danych |
| [PROTOKOL_BADANIA.md](PROTOKOL_BADANIA.md) | Flow sesji, kwestionariusze UEQ-S i MOS |
| [KONFIGURACJA.md](KONFIGURACJA.md) | Klucze API, build, rozwiązywanie problemów |

---

## Koszty API (szacunek na sesję ~15 min)

| Usługa | Koszt |
|--------|-------|
| OpenAI Whisper | ~$0.15 |
| GPT-4o-mini (AffectiveAgent) | ~$0.02 |
| GPT-4o (AffectiveAgent + CognitiveAgent) | ~$0.08 |
| ElevenLabs TTS | ~$0.10–0.20 |
| **Łącznie** | **~$0.35–0.45/uczestnika** |

Jeśli klucze nie są skonfigurowane, aplikacja działa w trybie fallback (wbudowany TTS systemu, brak transkrypcji) – przydatne do testowania UI.
