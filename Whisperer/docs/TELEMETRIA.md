# Telemetria – zbieranie i analiza danych

## Architektura telemetrii

Dane zbierane są wyłącznie po stronie klienta przez `CsvTelemetryLogger` (`Services/Telemetry/CsvTelemetryLogger.cs`). Brak komunikacji z zewnętrznym serwerem – eliminuje to zmienne zakłócające związane z siecią przy pomiarze latencji.

Przy każdej sesji tworzony jest **nowy plik CSV**:

```
FileSystem.AppDataDirectory / telemetry_{yyyyMMdd_HHmmss}.csv
```

### Lokalizacja pliku na platformach

| Platforma | Ścieżka |
|-----------|---------|
| Windows (unpackaged) | `%AppData%\Whisperer\` lub `%LocalAppData%\Whisperer\` |
| Android | `/data/data/com.companyname.whisperer/files/` |
| iOS | Sandbox: `~/Documents/` (dostępne przez iTunes lub Files app) |

### Charakterystyki implementacji (`CsvTelemetryLogger`)

- **Lazy initialization:** `StreamWriter` tworzony przy pierwszym `LogTurn` (nie przy konstruktorze)
- **Thread-safety:** `SemaphoreSlim(1,1)` – bezpieczne przy równoległych zdarzeniach
- **Append mode:** każdy wiersz dopisywany do istniejącego pliku (nie nadpisywany)
- **Właściwość `FilePath`:** publiczna, do debugowania i eksportu
- **`FlushAsync()`:** wymuszony flush przed eksportem (`ExportDataCommand` w VM)

---

## Punkty pomiarowe T0–T5

Wszystkie znaczniki czasu są `DateTimeOffset` w strefie UTC, zapisywane jako Unix milisekundy (`DateTimeOffset.ToUnixTimeMilliseconds()`).

| Symbol | Nazwa | Klasa/metoda źródłowa | Szczegóły |
|--------|-------|-----------------------|-----------|
| **T0** | `SpeechDetected` | `ManualVadService.StopRecordingAsync()` | Moment zatrzymania nagrywania przez użytkownika (push-to-talk END). Startowy punkt wszystkich pomiarów latencji. Ustawiony jako `AudioBuffer.CapturedAt = DateTimeOffset.UtcNow` w momencie stop. |
| **T1** | `TranscriptionStart` | `OodaOrchestrator.ProcessTurnAsync()` | `t1 = DateTimeOffset.UtcNow` tuż przed wysłaniem `HttpRequestMessage` do Whisper API. |
| **T2** | `TranscriptionEnd` | `WhisperTranscriber.TranscribeAsync()` | `TranscriptionResult.CompletedAt = DateTimeOffset.UtcNow` po odebraniu odpowiedzi z Whisper API i sparsowaniu JSON. |
| **T3** | `FirstToken` | `OodaOrchestrator.ProcessTurnAsync()` | `t3 = DateTimeOffset.UtcNow` po powrocie z `agent.ProcessObservation(observation)`. Dla DeterministicAgent ≈ T2 + < 1ms. Dla agentów LLM: T3 - T2 = całkowity czas LLM. |
| **T4** | `TtsStart` | `ElevenLabsSynthesizer.SpeakAsync()` lub `BuiltInSynthesizer.SpeakAsync()` | **ElevenLabs (AFF/COG):** moment odebrania pierwszych bajtów audio ze streaming response (`/stream` endpoint, `ResponseHeadersRead`). **BuiltIn (DET):** `t4 = DateTimeOffset.UtcNow` tuż przed wywołaniem `TextToSpeech.Default.SpeakAsync()` – brak bufora sieciowego, więc T4 ≈ moment wywołania. |
| **T5** | `AudioPlaybackStart` | `ElevenLabsSynthesizer.SpeakAsync()` lub `BuiltInSynthesizer.SpeakAsync()` | **ElevenLabs (AFF/COG):** `t5 = DateTimeOffset.UtcNow` tuż przed `player.Play()`, po zebraniu bufora ≥ 32 KB + drain strumienia. **BuiltIn (DET):** `t5 = t4` (przypisane w jednej instrukcji) – T4 = T5, `TtsLatency = T5 – T4 ≈ 0 ms` dla wierszy DET. |

### Oś czasu jednej tury

```
T0          T1    T2                  T3         T4      T5
│           │     │                   │          │       │
│   VAD     │     │                   │          │       │
│   stop    │─────▶ Whisper API ──────▶          │       │
│           STT   STT                 │─────────▶│       │
│                                     agent      │       │
│                                     LLM/FC     │       │
│                                                EL  buf │
│                                                stream  play
└────────────────────────────────────────────────────────┘
                          Audio-to-Audio (T5 - T0)
```

---

## Metryki badawcze

Obliczane z danych `TURN` per agent:

| Metryka | Wzór | Interpretacja | NFR |
|---------|------|---------------|-----|
| **TTFT** *(Time-to-First-Token)* | `T3 – T0` | Czas od zakończenia wypowiedzi do gotowości narracji. Kluczowa miara responsywności agenta. | < 800 ms dla DET |
| **Audio-to-Audio** | `T5 – T0` | Pełne opóźnienie percepcyjne: od zakończenia mówienia do początku słyszanej odpowiedzi. | < 2000 ms dla DET |
| **STT Latency** | `T2 – T1` | Czas transkrypcji (sieć + Whisper). Wspólny dla wszystkich agentów. | — |
| **LLM Latency** | `T3 – T2` | Czas przetwarzania przez agenta. 0 ms dla DET; 2–5 s AFF; 3–8 s COG. | — |
| **TTS Latency** | `T5 – T4` | **ElevenLabs (AFF/COG):** czas od pierwszych bajtów (T4) do startu odtwarzania (T5); obejmuje resztę bufora 32 KB + drain strumienia. **BuiltIn (DET):** T4 = T5 → `TtsLatency ≈ 0 ms` – interpretować jako potwierdzenie braku sieciowego narzutu, nie jako błąd. | — |

**Kolumny obliczane** w pliku CSV (zapisywane przez logger):
- `SttLatency_ms` = `T2 - T1`
- `LlmLatency_ms` = `T3 - T2`
- `TotalLatency_ms` = `T5 - T0` (= Audio-to-Audio)

---

## Format pliku CSV

Plik nie zawiera wiersza nagłówka – typ wiersza identyfikowany przez pierwszą kolumnę (`Type`).

### Wiersz TURN

Jeden wiersz na każdą kompletną interakcję głosową przechodzącą przez pełny potok (VAD → STT → Safety → Orient → Decide → Act → TTS).

```
TURN,{SessionId},{TurnId},{AgentId},{IntentActionId},{IsUnknownIntent},{NarrativeLength},{T0_ms},{T1_ms},{T2_ms},{T3_ms},{T4_ms},{T5_ms},{SttLatency_ms},{LlmLatency_ms},{TotalLatency_ms}
```

| # | Kolumna | Typ | Opis | Przykład |
|---|---------|-----|------|---------|
| 1 | `Type` | string | Literał `TURN` | `TURN` |
| 2 | `SessionId` | string (8 hex) | ID sesji (generowany przy `StartSessionAsync`) | `a3f9b2c1` |
| 3 | `TurnId` | int | Numer tury (rośnie monotonicznie w sesji) | `3` |
| 4 | `AgentId` | string | `deterministic` / `affective` / `cognitive` | `affective` |
| 5 | `IntentActionId` | string | Dopasowana akcja lub `""` gdy IsUnknown | `bribe_guard` |
| 6 | `IsUnknownIntent` | bool | `True` gdy brak dopasowania | `False` |

> **Fuzzy resolver a `IntentActionId`/`IsUnknownIntent`:** dla DET/AFF te pola pochodzą wprost z `KeywordMatcher`. Dla COG, gdy słowa kluczowe nie trafią, ale fuzzy resolver LLM rozpozna akcję (≥ próg), `OodaOrchestrator` loguje rozpoznaną akcję (`AgentAction.ResolvedActionId`) z `IsUnknownIntent = False`. Dzięki temu **Unknown Intent Rate (H4)** odzwierciedla faktyczne rozpoznanie agenta, a nie tylko dosłowne dopasowanie n-gramów.
| 7 | `NarrativeLength` | int | Długość narracji w znakach | `247` |
| 8 | `T0_ms` | long | Unix timestamp ms | `1748512800000` |
| 9 | `T1_ms` | long | Unix timestamp ms | `1748512800012` |
| 10 | `T2_ms` | long | Unix timestamp ms | `1748512801234` |
| 11 | `T3_ms` | long | Unix timestamp ms | `1748512803891` |
| 12 | `T4_ms` | long | Unix timestamp ms | `1748512803902` |
| 13 | `T5_ms` | long | Unix timestamp ms | `1748512805410` |
| 14 | `SttLatency_ms` | double | T2 – T1 | `1222.0` |
| 15 | `LlmLatency_ms` | double | T3 – T2 | `2657.0` |
| 16 | `TotalLatency_ms` | double | T5 – T0 (= Audio-to-Audio) | `5410.0` |

### Wiersz TIMESTAMP

Zdarzenia systemowe: start i koniec sesji.

```
TIMESTAMP,{TurnId},{AgentId},{EventName},{ISO8601Timestamp}
```

| # | Kolumna | Opis |
|---|---------|------|
| 1 | `Type` | Literał `TIMESTAMP` |
| 2 | `TurnId` | Numer aktualnej tury (0 dla SESSION_START) |
| 3 | `AgentId` | Aktywny agent w chwili zdarzenia |
| 4 | `EventName` | `SESSION_START` lub `SESSION_END` |
| 5 | `Timestamp` | `DateTimeOffset.UtcNow.ToString("O")` (ISO 8601) |

Przykłady:
```
TIMESTAMP,0,deterministic,SESSION_START,2026-05-29T14:30:00.000+00:00
TIMESTAMP,8,cognitive,SESSION_END,2026-05-29T14:45:12.334+00:00
```

### Wiersz VIOLATION

Naruszenia zasad gry, błędy jakości transkrypcji, błędy pipeline.

```
VIOLATION,{TurnId},{AgentId},{ViolationType},{Detail}
```

| # | Kolumna | Opis |
|---|---------|------|
| 1 | `Type` | Literał `VIOLATION` |
| 2 | `TurnId` | Numer tury (może być 0 jeśli przed pierwszą turą) |
| 3 | `AgentId` | Aktywny agent |
| 4 | `ViolationType` | Patrz tabela poniżej |
| 5 | `Detail` | Szczegółowy komunikat |

### Typy naruszeń

| ViolationType | Źródło | Opis |
|---------------|--------|------|
| `GUARD_MinLengthGuard` | `MinLengthGuard` | Transkrypcja < 2 słów. Detail: `"Transcription too short: N word(s)"` |
| `GUARD_ConfidenceThresholdGuard` | `ConfidenceThresholdGuard` | Confidence < 0.5. Detail: `"Low confidence: 0.XX"` |
| `GUARD_OutOfScopeGuard` | `OutOfScopeGuard` | Temat poza grą (pogoda, wiadomości, matematyka, godzina). Detail: `"Out-of-scope topic detected"` |
| `GUARD_TranscriptionQualityGuard` | `TranscriptionQualityGuard` | Marker `[BLANK_AUDIO]` lub 3+ powtórzenia. Detail: `"Audio noise marker detected"` / `"Excessive word repetition detected"` |
| `RULE_VIOLATION` | `GameStateEngine` | DSL konsekwencji odrzucone przez `RuleBookValidator` (DET/AFF). Detail: powód odrzucenia |
| `RULE_VIOLATION_FC` | `GameEnginePlugin` | FC WRITE odrzucone przez `RuleBookValidator` (COG). Detail: `[sessionId] MethodName(args): powód` |
| `PIPELINE_ERROR` | `OodaOrchestrator` | Nieoczekiwany wyjątek w `ProcessTurnAsync`. Detail: `ex.Message` |

---

## Przykładowy plik telemetrii

```csv
TIMESTAMP,0,deterministic,SESSION_START,2026-05-29T14:30:00.000+00:00
TURN,a3f9b2c1,1,deterministic,talk_innkeeper,False,198,1748512800000,1748512800012,1748512801100,1748512801102,1748512801110,1748512802890,1088.0,2.0,2890.0
TURN,a3f9b2c1,2,deterministic,leave_inn,False,145,1748512830000,1748512830010,1748512831050,1748512831052,1748512831060,1748512832700,1040.0,2.0,2700.0
VIOLATION,3,affective,GUARD_MinLengthGuard,Transcription too short: 1 word(s)
TURN,a3f9b2c1,4,affective,fight_bandit,False,312,1748512900000,1748512900015,1748512901200,1748512903800,1748512903820,1748512905600,1185.0,2600.0,5600.0
VIOLATION,5,cognitive,RULE_VIOLATION_FC,[a3f9b2c1] AddItemToInventory(golden_crown): Unknown item: golden_crown
TURN,a3f9b2c1,5,cognitive,bribe_guard,False,287,1748512960000,1748512960013,1748512961150,1748512964800,1748512964815,1748512966950,1137.0,3650.0,6950.0
TIMESTAMP,8,cognitive,SESSION_END,2026-05-29T14:45:12.334+00:00
```

**Interpretacja przykładu:**
- Tury 1–2: DET agent, S-01 → S-02; TTFT ~2 ms, Audio-to-Audio ~2890/2700 ms ✓
- Tura 3: Naruszenie MinLength (pominięta tura)
- Tura 4: AFF agent, S-02; LLM latency 2600 ms
- Naruszenie w turze 5: COG próbował dodać nieistniejący przedmiot `golden_crown`
- Tura 5: COG agent, S-03; LLM latency 3650 ms (3 rundy FC)

---

## Analiza danych – skrypty

### Python (pandas)

```python
import pandas as pd

cols = ["Type","SessionId","TurnId","AgentId","IntentActionId",
        "IsUnknown","NarrativeLength",
        "T0","T1","T2","T3","T4","T5",
        "SttLatency","LlmLatency","TotalLatency"]

df = pd.read_csv("telemetry_20260529_143000.csv", header=None, names=cols)

# Filtruj tylko wiersze TURN
turns = df[df["Type"] == "TURN"].copy()
turns["TTFT"] = turns["T3"] - turns["T0"]
turns["AudioToAudio"] = turns["T5"] - turns["T0"]
turns["IsUnknown"] = turns["IsUnknown"].astype(str).str.lower() == "true"

# Statystyki TTFT per agent
print(turns.groupby("AgentId")["TTFT"].describe())
#          count   mean    std    min    25%    50%    75%    max
# cognitive  12  5420.0  ...
# affective  12  3890.0  ...
# deterministic 10  85.0  ...

# Statystyki Audio-to-Audio per agent
print(turns.groupby("AgentId")["AudioToAudio"].agg(["mean","median","std"]))

# Odsetek nieznanych intencji per agent
print(turns.groupby("AgentId")["IsUnknown"].mean())
# cognitive      0.05  ← COG improwizuje zamiast fallback
# affective      0.20  ← AFF używa FallbackHandler
# deterministic  0.20  ← DET używa FallbackHandler

# Liczba naruszeń RULE_VIOLATION_FC (tylko COG)
violations = df[df["Type"] == "VIOLATION"]
fc_violations = violations[violations["AgentId"] == "cognitive"]
print(fc_violations["IntentActionId"].value_counts())  # kolumna 4 = ViolationType dla VIOLATION

# Dystrybucja długości narracji
turns.groupby("AgentId")["NarrativeLength"].describe()
```

### R

```r
library(dplyr)
library(ggplot2)
library(ez)

cols <- c("Type","SessionId","TurnId","AgentId","IntentActionId",
          "IsUnknown","NarrativeLength",
          "T0","T1","T2","T3","T4","T5",
          "SttLatency","LlmLatency","TotalLatency")

df <- read.csv("telemetry_20260529_143000.csv", header=FALSE, col.names=cols)

turns <- df %>%
  filter(Type == "TURN") %>%
  mutate(
    TTFT         = T3 - T0,
    AudioToAudio = T5 - T0,
    TtsLatency   = T5 - T4,
    AgentId      = factor(AgentId)
  )

# ANOVA z powtarzanymi pomiarami dla TTFT
model_ttft <- ezANOVA(
  data    = turns,
  dv      = TTFT,
  wid     = SessionId,
  within  = AgentId,
  type    = 3
)
print(model_ttft)

# Post-hoc Tukey
library(emmeans)
em <- emmeans(aov(TTFT ~ AgentId + Error(SessionId/AgentId), data=turns), ~AgentId)
print(pairs(em, adjust="tukey"))

# Wizualizacja boxplot
ggplot(turns, aes(x=AgentId, y=TTFT/1000, fill=AgentId)) +
  geom_boxplot(alpha=0.7) +
  geom_jitter(width=0.1, alpha=0.4) +
  labs(title="TTFT per Agent",
       y="TTFT (s)", x="Agent",
       caption="Whisper + ElevenLabs /stream, Windows, N=1") +
  scale_fill_manual(values=c("#8B0000","#1A4A8A","#2A6A2A")) +
  theme_minimal()
```

---

## Łączenie z danymi ankietowymi

```python
import json
import pandas as pd

# Wczytaj dane telemetrii (patrz wyżej)
# turns = pd.read_csv(...)

# Wczytaj ankiety
with open("survey_P01_20260529.json") as f:
    survey = json.load(f)

participant_id = survey["participantId"]
agent_order    = survey["agentOrder"]

rows = []
for i, agent_survey in enumerate(survey["surveys"]):
    agent_id = agent_survey["agentId"]
    ueq      = agent_survey["ueq"]   # 8 liczb, -3..+3
    mos      = agent_survey["mos"]   # 4 liczby, 1..5

    # Korekty odwróceń (pozycje 3, 4 UEQ)
    ueq_corrected = ueq[:]
    ueq_corrected[2] = -ueq[2]  # pozycja 3: twórczy/banalny
    ueq_corrected[3] = -ueq[3]  # pozycja 4: łatwy/trudny

    ueq_pragmatic = sum([ueq_corrected[0], ueq_corrected[1],
                         ueq_corrected[3], ueq_corrected[7]]) / 4
    ueq_hedonic   = sum([ueq_corrected[2], ueq_corrected[4],
                         ueq_corrected[5], ueq_corrected[6]]) / 4
    mos_mean = sum(mos) / 4

    rows.append({
        "participantId":   participant_id,
        "agentId":         agent_id,
        "blockNumber":     i + 1,
        "ueqPragmatic":    ueq_pragmatic,
        "ueqHedonic":      ueq_hedonic,
        "mosMean":         mos_mean,
        "openComment":     agent_survey.get("openComment", "")
    })

survey_df = pd.DataFrame(rows)

# Połącz z telemetrią
merged = turns.merge(survey_df, on=["AgentId"])
print(merged.groupby("AgentId")[["TTFT","ueqPragmatic","ueqHedonic","mosMean"]].mean())
```

---

## Checklist jakości danych przed analizą

- [ ] Każda sesja ma wiersz `SESSION_START` i `SESSION_END`
- [ ] Wszystkie wiersze `TURN` mają `T0 < T1 < T2 < T3 < T4 < T5`
- [ ] Brak wartości ujemnych w `SttLatency`, `LlmLatency`, `TotalLatency`
- [ ] `TurnId` rośnie monotonicznie w obrębie sesji
- [ ] Każdy `AgentId` to jeden z: `deterministic`, `affective`, `cognitive`
- [ ] Liczba tur per agent w sesji porównywalna (±20%)
- [ ] `TotalLatency_ms` (Audio-to-Audio) > 0 dla wszystkich wierszy
- [ ] Dla wierszy `deterministic`: `T4 = T5` i `TtsLatency ≈ 0 ms` (BuiltInSynthesizer – oczekiwane)
- [ ] Dla wierszy `affective`/`cognitive`: `T4 < T5` i `TtsLatency > 0 ms` (ElevenLabs stream – oczekiwane)
- [ ] Wiersze `VIOLATION` zawierają odpowiedni `ViolationType`
- [ ] `NarrativeLength` > 0 (puste narracje wskazują na błąd fallback)
