# Telemetria – zbieranie i analiza danych

## Architektura telemetrii

Dane zbierane są wyłącznie po stronie klienta przez `CsvTelemetryLogger` (`Services/Telemetry/CsvTelemetryLogger.cs`). Brak komunikacji z zewnętrznym serwerem – eliminuje to zmienne zakłócające związane z siecią przy pomiarze latencji.

Przy każdej sesji tworzony jest nowy plik CSV:

```
FileSystem.AppDataDirectory / telemetry_{yyyyMMdd_HHmmss}.csv
```

**Lokalizacja na platformach:**

| Platforma | Ścieżka |
|-----------|---------|
| Windows (unpackaged) | `%AppData%\Whisperer\` lub `%LocalAppData%\Whisperer\` |
| Android | `/data/data/com.companyname.whisperer/files/` |
| iOS | Sandbox aplikacji: `~/Documents/` |

---

## Punkty pomiarowe T0–T5

Wszystkie znaczniki czasu są `DateTimeOffset` w strefie UTC, zapisywane jako Unix milisekundy.

| Symbol | Nazwa | Źródło | Opis |
|--------|-------|--------|------|
| **T0** | `SpeechDetected` | `ManualVadService.StopRecordingAsync()` | Moment zakończenia nagrywania (VAD END). Punkt startowy wszystkich opóźnień. |
| **T1** | `TranscriptionStart` | `OodaOrchestrator.ProcessTurnAsync()` | Moment tuż przed wysłaniem żądania do Whisper API. |
| **T2** | `TranscriptionEnd` | `TranscriptionResult.CompletedAt` | Moment otrzymania odpowiedzi od Whisper API. |
| **T3** | `FirstToken` | `OodaOrchestrator` po powrocie z `agent.ProcessObservation()` | Moment gdy agent zakończył generowanie narracji. Dla DeterministicAgent = prawie natychmiast. |
| **T4** | `TtsStart` | `ElevenLabsSynthesizer` – pierwsze bajty odpowiedzi HTTP | Moment odebrania pierwszych bajtów audio ze streamingu ElevenLabs API (`/stream` endpoint). |
| **T5** | `AudioPlaybackStart` | `ElevenLabsSynthesizer` – tuż przed `player.Play()` | Moment rzeczywistego startu odtwarzania audio. Mierzony po zebraniu 32 KB bufora wstępnego i pobraniu całej reszty strumienia. |

---

## Metryki badawcze

Obliczane z danych TURN dla każdego agenta:

| Metryka | Wzór | Interpretacja |
|---------|------|---------------|
| **TTFT** *(Time-to-First-Token)* | `T3 – T0` | Czas od zakończenia wypowiedzi do gotowości narracji. Kluczowa miara responsywności agenta. |
| **Audio-to-Audio** | `T5 – T0` | Całkowite opóźnienie percepcyjne: od zakończenia mówienia do początku słyszanej odpowiedzi. |
| **STT Latency** | `T2 – T1` | Czas transkrypcji przez Whisper API. |
| **LLM Latency** | `T3 – T2` | Czas przetwarzania przez agenta (0 ms dla Deterministycznego). |
| **TTS Latency** | `T5 – T4` | Czas od pierwszych bajtów audio (T4) do startu odtwarzania (T5). Obejmuje: buforowanie 32 KB + pobranie reszty strumienia. Mierzony wewnątrz synthesizera. |

**NFR-01 (cel badawczy):** Audio-to-Audio < 2000 ms dla DeterministicAgent  
**NFR-02 (cel badawczy):** TTFT < 800 ms dla DeterministicAgent

---

## Format pliku CSV

### Nagłówek

Plik nie zawiera wiersza nagłówka – typ wiersza identyfikowany jest przez pierwszą kolumnę (`Type`).

### Wiersz TURN

Jeden wiersz na każdą kompletną interakcję głosową.

```
TURN,{SessionId},{TurnId},{AgentId},{IntentActionId},{IsUnknownIntent},{NarrativeLength},
{T0_ms},{T1_ms},{T2_ms},{T3_ms},{T4_ms},{T5_ms},
{SttLatency_ms},{LlmLatency_ms},{TotalLatency_ms}
```

| Pozycja | Nazwa kolumny | Typ | Przykład |
|---------|---------------|-----|---------|
| 1 | Type | string | `TURN` |
| 2 | SessionId | string (8 znaków) | `a3f9b2c1` |
| 3 | TurnId | int | `3` |
| 4 | AgentId | string | `affective` |
| 5 | IntentActionId | string | `bribe_guard` |
| 6 | IsUnknownIntent | bool | `False` |
| 7 | NarrativeLength | int (znaki) | `247` |
| 8 | T0_ms | long (Unix ms) | `1748512800000` |
| 9 | T1_ms | long (Unix ms) | `1748512800012` |
| 10 | T2_ms | long (Unix ms) | `1748512801234` |
| 11 | T3_ms | long (Unix ms) | `1748512803891` |
| 12 | T4_ms | long (Unix ms) | `1748512803902` |
| 13 | T5_ms | long (Unix ms) | `1748512805410` |
| 14 | SttLatency_ms | double | `1222.0` |
| 15 | LlmLatency_ms | double | `2657.0` |
| 16 | TotalLatency_ms | double | `5410.0` |

### Wiersz TIMESTAMP

Zdarzenia systemowe: `SESSION_START`, `SESSION_END`.

```
TIMESTAMP,{TurnId},{AgentId},{EventName},{ISO8601Timestamp}
```

Przykład:
```
TIMESTAMP,0,deterministic,SESSION_START,2026-05-29T14:30:00.000+00:00
TIMESTAMP,8,affective,SESSION_END,2026-05-29T14:45:12.334+00:00
```

### Wiersz VIOLATION

Naruszenia zasad gry lub błędy pipeline'u.

```
VIOLATION,{TurnId},{AgentId},{ViolationType},{Detail}
```

Typy naruszeń:

| ViolationType | Źródło | Opis |
|---------------|--------|------|
| `GUARD_MinLengthGuard` | Safety | Zbyt krótka transkrypcja |
| `GUARD_ConfidenceThresholdGuard` | Safety | Niska pewność transkrypcji |
| `GUARD_OutOfScopeGuard` | Safety | Temat poza grą |
| `GUARD_TranscriptionQualityGuard` | Safety | Zły jakościowo dźwięk |
| `RULE_VIOLATION` | GameStateEngine | Naruszenie reguły gry przez DSL konsekwencji (DET/AFF) |
| `RULE_VIOLATION_FC` | GameEnginePlugin | Naruszenie reguły gry przez Function Calling (COG); logowane wewnątrz metody WRITE pluginu gdy `RuleBookValidator` odrzuca polecenie. Detail: `[sessionId] MethodName(args): powód odrzucenia` |
| `PIPELINE_ERROR` | OodaOrchestrator | Nieoczekiwany wyjątek w pipeline |

---

## Przykładowy plik telemetrii

```csv
TIMESTAMP,0,deterministic,SESSION_START,2026-05-29T14:30:00.000+00:00
TURN,a3f9b2c1,1,deterministic,talk_innkeeper,False,198,1748512800000,1748512800012,1748512801100,1748512801102,1748512801110,1748512802890,1088.0,2.0,2890.0
TURN,a3f9b2c1,2,deterministic,leave_inn,False,145,1748512830000,1748512830010,1748512831050,1748512831052,1748512831060,1748512832700,1040.0,2.0,2700.0
VIOLATION,3,affective,GUARD_MinLengthGuard,Transcription too short: 1 word(s)
TURN,a3f9b2c1,4,affective,fight_bandit,False,312,1748512900000,1748512900015,1748512901200,1748512903800,1748512903820,1748512905600,1185.0,2600.0,5600.0
VIOLATION,5,cognitive,RULE_VIOLATION_FC,[a3f9b2c1] AddItemToInventory(golden_crown): Item 'golden_crown' not found in item catalog
TURN,a3f9b2c1,5,cognitive,bribe_guard,False,287,1748512960000,1748512960013,1748512961150,1748512964800,1748512964815,1748512966950,1137.0,3650.0,6950.0
TIMESTAMP,8,cognitive,SESSION_END,2026-05-29T14:45:12.334+00:00
```

---

## Analiza danych – przykładowe skrypty

### Python (pandas)

```python
import pandas as pd

# Wczytaj plik bez nagłówka
df = pd.read_csv("telemetry_20260529_143000.csv", header=None,
    names=["Type","SessionId","TurnId","AgentId","IntentActionId",
           "IsUnknown","NarrativeLength",
           "T0","T1","T2","T3","T4","T5",
           "SttLatency","LlmLatency","TotalLatency"])

# Filtruj tylko wiersze TURN
turns = df[df["Type"] == "TURN"].copy()
turns["TTFT"] = turns["T3"] - turns["T0"]
turns["AudioToAudio"] = turns["T5"] - turns["T0"]

# Statystyki TTFT per agent
print(turns.groupby("AgentId")["TTFT"].describe())

# Statystyki Audio-to-Audio per agent
print(turns.groupby("AgentId")["AudioToAudio"].describe())

# Odsetek nieznanych intencji per agent
turns["IsUnknown"] = turns["IsUnknown"].astype(str).str.lower() == "true"
print(turns.groupby("AgentId")["IsUnknown"].mean())

# Liczba naruszeń
violations = df[df["Type"] == "VIOLATION"]
print(violations.groupby(["AgentId","IntentActionId"]).size())
```

### R

```r
library(dplyr)
library(ggplot2)

df <- read.csv("telemetry_20260529_143000.csv", header=FALSE,
  col.names=c("Type","SessionId","TurnId","AgentId","IntentActionId",
              "IsUnknown","NarrativeLength",
              "T0","T1","T2","T3","T4","T5",
              "SttLatency","LlmLatency","TotalLatency"))

turns <- df %>%
  filter(Type == "TURN") %>%
  mutate(TTFT = T3 - T0, AudioToAudio = T5 - T0)

# ANOVA z powtarzanymi pomiarami
library(ez)
model <- ezANOVA(data=turns, dv=TTFT, wid=SessionId, within=AgentId)
print(model)

# Wizualizacja
ggplot(turns, aes(x=AgentId, y=TTFT, fill=AgentId)) +
  geom_boxplot() +
  labs(title="TTFT per Agent", y="TTFT (ms)", x="Agent")
```

---

## Łączenie z danymi ankietowymi

Do analizy statystycznej połącz dane telemetrii z plikami ankiet `survey_*.json`:

```python
import json

with open("survey_P01_20260529.json") as f:
    survey = json.load(f)

participant_id = survey["participantId"]
agent_order = survey["agentOrder"]

for i, agent_survey in enumerate(survey["surveys"]):
    agent_id = agent_survey["agentId"]
    ueq_scores = agent_survey["ueq"]  # 8 liczb, skala -3..+3
    mos_scores = agent_survey["mos"]  # 4 liczby, skala 1..5

    ueq_pragmatic  = sum(ueq_scores[:4]) / 4  # pozycje 1-4
    ueq_hedonic    = sum(ueq_scores[4:]) / 4  # pozycje 5-8
    mos_mean       = sum(mos_scores) / 4

    # Dołącz do danych telemetrii...
```

---

## Checklist jakości danych przed analizą

- [ ] Każda sesja ma wiersz `SESSION_START` i `SESSION_END`
- [ ] Wszystkie wiersze `TURN` mają T0 < T1 < T2 < T3 < T4 < T5
- [ ] Brak wartości ujemnych w `SttLatency`, `LlmLatency`, `TotalLatency`
- [ ] `TurnId` rośnie monotonicznie w obrębie sesji
- [ ] Każdy `AgentId` to jeden z: `deterministic`, `affective`, `cognitive`
- [ ] Liczba tur per agent w ramach sesji jest porównywalna (±20%)
