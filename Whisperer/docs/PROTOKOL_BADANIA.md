# Protokół badania

## Cel eksperymentu

Badanie porównuje trzy warianty agentów AI (Deterministyczny, Afektywny, Kognitywny) w kontekście głosowej gry RPG. Eksperyment realizuje plan **wewnątrzosobowy (within-subject)** – każdy uczestnik testuje wszystkich trzech agentów w jednej sesji.

### Hipotezy badawcze

| Hipoteza | Treść | Miara weryfikacyjna |
|----------|-------|---------------------|
| **H1** | Latencja Audio-to-Audio istotnie różni się między agentami (DET < AFF < COG) | `TotalLatency_ms` (TURN rows) |
| **H2** | Subiektywna ocena hedoniczna (UEQ-S Hedoniczny) jest wyższa dla agentów z LLM | UEQ Hedoniczny (pozycje 3, 5, 6, 7) |
| **H3** | Jakość głosu TTS (MOS) jest wyższa dla Afektywnego dzięki modulacji emocji | MOS Mean (4 pytania) |
| **H4** | Kognitywny generuje mniej odpowiedzi fallback (niższy Unknown Intent Rate) | `IsUnknownIntent` w TURN rows |

---

## Schemat sesji

```
┌──────────────────────────────────────────────────────────────────┐
│  PRZED SESJĄ (~5 min)                                            │
│  ResearchSetupPage: ID uczestnika + wybór kolejności agentów     │
│  Instrukcja: wyjaśnienie gry, mechanika push-to-talk, schemat    │
│  model starć S-02/S-03 (jedna akcja rozwiązuje i przenosi dalej) │
└────────────────────────────┬─────────────────────────────────────┘
                             │
           ┌─────────────────▼─────────────────┐
           │  BLOK 1 (~5–7 min)                │
           │  GamePage z agentem A             │
           │  ~8–12 tur głosowych              │
           │  Scenariusz s-01 → s-04           │
           └─────────────────┬─────────────────┘
                             │
           ┌─────────────────▼─────────────────┐
           │  ANKIETA 1 (~3 min)               │
           │  PostAgentSurveyPage              │
           │  UEQ-S (8 poz.) + MOS (4 poz.)   │
           │  Pytanie otwarte (opcjonalne)     │
           └─────────────────┬─────────────────┘
                             │
           ┌─────────────────▼─────────────────┐
           │  BLOK 2 (~5–7 min) + ANKIETA 2    │
           └─────────────────┬─────────────────┘
                             │
           ┌─────────────────▼─────────────────┐
           │  BLOK 3 (~5–7 min) + ANKIETA 3    │
           └─────────────────┬─────────────────┘
                             │
┌────────────────────────────▼─────────────────────────────────────┐
│  PO SESJI (~15 min)                                              │
│  PostSessionSummaryPage: ranking + eksport danych                │
│  Wywiad częściowo ustrukturyzowany (~10 min) – notatki lub audio │
└──────────────────────────────────────────────────────────────────┘
```

**Łączny czas sesji:** ~45–60 minut

---

## Ekrany badawcze (do zaimplementowania – Faza 10)

### `Views/ResearchSetupPage.xaml`

Wyświetlana przed pierwszym blokiem:
- Pole tekstowe: **ID uczestnika** (format: `P01`, `P02`, ...)
- Picker: **Kolejność agentów** (6 permutacji – patrz kontrabalansowanie)
- Przycisk „Rozpocznij badanie" → przejście do `GamePage`
- Opcjonalnie: krótka instrukcja mechaniki push-to-talk

### `Views/PostAgentSurveyPage.xaml`

Wyświetlana automatycznie po naciśnięciu „Stop" przez badacza (3× w sesji). Parametr: `agentId`.

Sekcje:
1. UEQ-S (8 par, skala suwakowa -3..+3)
2. MOS (4 pytania, RadioButton 1..5)
3. Pytanie otwarte (multiline TextEditor, opcjonalne)
4. Przycisk „Dalej" → kolejny blok lub PostSessionSummaryPage

### `Views/PostSessionSummaryPage.xaml`

Wyświetlana po trzecim bloku:
- Ranking: „Który agent był najbardziej angażujący?" (RadioButton 1 z 3)
- Opcjonalnie: NASA-TLX (6 suwaków 0–100)
- Przycisk „Eksportuj wszystkie dane" → `Share.RequestAsync(CSV + JSON)`

---

## Kwestionariusz UEQ-S (po każdym agencie)

**User Experience Questionnaire – Short version (Schrepp et al., 2017)**

8 bipolarnych par, skala semantyczna: -3 (lewy biegun) do +3 (prawy biegun). Uczestnik zaznacza na 7-punktowej skali.

| # | Lewy biegun | Prawy biegun | Wymiar | Korekta |
|---|-------------|-------------|--------|---------|
| 1 | uciążliwy | przyjemny | Pragmatyczny | — |
| 2 | nieprzejrzysty | przejrzysty | Pragmatyczny | — |
| 3 | twórczy | banalny | Hedoniczny | **odwrócona** |
| 4 | łatwy do nauki | trudny do nauki | Pragmatyczny | **odwrócona** |
| 5 | wartościowy | gorszy | Hedoniczny | — |
| 6 | nudny | ekscytujący | Hedoniczny | — |
| 7 | nieinteresujący | interesujący | Hedoniczny | — |
| 8 | nieprzewidywalny | przewidywalny | Pragmatyczny | — |

### Obliczanie wyników

```
Dla pozycji odwróconych (3, 4): wynik_skorygowany = -wynik_zaznaczony

UEQ Pragmatyczny = średnia(poz_1, poz_2, poz_4_skor, poz_8)
UEQ Hedoniczny   = średnia(poz_3_skor, poz_5, poz_6, poz_7)
UEQ Ogólny       = średnia wszystkich 8 (po korekcji)
```

**Interpretacja:** > +0.8 = pozytywna ocena; -0.8..+0.8 = neutralna; < -0.8 = negatywna.

---

## Kwestionariusz MOS – jakość głosu TTS (po każdym agencie)

**Mean Opinion Score, 4 pozycje, skala Likerta 1–5**

| # | Pytanie | 1 | 5 |
|---|---------|---|---|
| 1 | Naturalność głosu | Bardzo nienaturalny | Bardzo naturalny |
| 2 | Wyrazistość emocji | Brak emocji | Bardzo wyraziste |
| 3 | Przyjemność słuchania | Bardzo nieprzyjemny | Bardzo przyjemny |
| 4 | Adekwatność do klimatu gry | Zupełnie nieadekwatny | Bardzo adekwatny |

**MOS Mean = suma(4 pozycji) / 4**  (zakres 1.0–5.0)  
Próg akceptowalności dla badań TTS: MOS ≥ 3.5 (standard ITU-T P.800)

---

## Pytanie otwarte (po każdym agencie)

> „Jakie wrażenie wywarł na Tobie ten asystent AI? Co było dla Ciebie najważniejsze w tej interakcji?"

Odpowiedź tekstowa, opcjonalna. Zapisywana jako `openComment` w pliku JSON ankiety.

---

## Kontrabalansowanie kolejności agentów

Aby wyeliminować efekty kolejności (order effects, carry-over effects), uczestnicy przydzielani są do 6 permutacji metodą **pełnego latin square 3×3**:

| Grupa | Kolejność | Uczestnicy |
|-------|-----------|-----------|
| G1 | DET → AFF → COG | P01, P07, P13, P19, ... |
| G2 | DET → COG → AFF | P02, P08, P14, P20, ... |
| G3 | AFF → DET → COG | P03, P09, P15, ... |
| G4 | AFF → COG → DET | P04, P10, P16, ... |
| G5 | COG → DET → AFF | P05, P11, P17, ... |
| G6 | COG → AFF → DET | P06, P12, P18, ... |

Przydzielenie: uczestnik P0N → grupa G((N-1) mod 6 + 1).

---

## Format pliku ankiety (`survey_*.json`)

Plik tworzony w `FileSystem.AppDataDirectory/survey_{participantId}_{yyyyMMdd}.json`:

```json
{
  "participantId": "P01",
  "sessionDate": "2026-05-29T14:30:00Z",
  "agentOrder": ["deterministic", "affective", "cognitive"],
  "surveys": [
    {
      "agentId": "deterministic",
      "blockNumber": 1,
      "ueq": [-1, 2, 1, 2, 1, 0, 1, 2],
      "ueqPragmatic": 1.25,
      "ueqHedonic": 0.75,
      "mos": [3, 2, 3, 3],
      "mosMean": 2.75,
      "openComment": "Odpowiedzi były szybkie, ale mechaniczne."
    },
    {
      "agentId": "affective",
      "blockNumber": 2,
      "ueq": [2, 2, -1, 2, 2, 2, 2, 1],
      "ueqPragmatic": 1.75,
      "ueqHedonic": 1.75,
      "mos": [4, 4, 4, 3],
      "mosMean": 3.75,
      "openComment": "Głos brzmiał bardziej dramatycznie przy walce."
    },
    {
      "agentId": "cognitive",
      "blockNumber": 3,
      "ueq": [2, 1, -2, 1, 2, 3, 3, 0],
      "ueqPragmatic": 1.0,
      "ueqHedonic": 2.5,
      "mos": [4, 3, 4, 4],
      "mosMean": 3.75,
      "openComment": "Zaskoczył mnie gdy odpowiedział na coś spoza scenariusza."
    }
  ],
  "finalRanking": "cognitive",
  "nasaTlx": {
    "mental": 45,
    "physical": 10,
    "temporal": 60,
    "performance": 70,
    "effort": 50,
    "frustration": 30
  }
}
```

---

## Minimalna liczebność próby

Dla planu wewnątrzosobowego (3 warunki, ANOVA RM):
- α = 0.05 (poziom istotności)
- Moc = 0.80
- Efekt średni: η²p = 0.06 (f = 0.25 Cohena)
- Obliczenia: G*Power 3.1, test F – ANOVA RM

**Minimalne N = 20 uczestników**  
Docelowe N = 24–25 (margines na braki danych i wykluczenia).

---

## Analiza statystyczna

### Metryki obiektywne (TTFT, Audio-to-Audio, MOS)

1. Test **Shapiro-Wilka** dla normalności reszt (per agent)
2. Jeśli normalność: **ANOVA z powtarzanymi pomiarami** (pakiet `ez` w R lub `pingouin` w Python)
3. Jeśli brak normalności: **Friedman test** + Wilcoxon signed-rank z korektą Bonferroniego
4. Porównania parami: Tukey HSD (ANOVA) lub Wilcoxon (α_kor = 0.05/3 = 0.017)
5. Wielkość efektu: η²p (cząstkowe) lub d Cohena dla par

```python
# Python (pingouin)
import pingouin as pg
aov = pg.rm_anova(data=turns, dv='TTFT', within='AgentId', subject='SessionId')
print(aov)
posthoc = pg.pairwise_tests(data=turns, dv='TTFT', within='AgentId',
                             subject='SessionId', padjust='bonf')
print(posthoc)
```

### Metryki subiektywne (UEQ-S)

1. Test Shapiro-Wilka
2. **Friedman test** (skala porządkowa, typowe naruszenie normalności)
3. Post-hoc: Wilcoxon signed-rank (z korektą Bonferroniego: α = 0.017)

### Rule Violation Rate

Odsetek tur z naruszeniami reguł gry per agent:
- Test **Cochrana Q** (3 warunki powiązane, dane dychotomiczne)
- Lub chi-kwadrat dla niezależnych proporcji

---

## Wywiad częściowo ustrukturyzowany (po sesji, ~10 min)

Badacz prowadzi rozmowę wg poniższego scenariusza. Notatki lub nagranie audio (za zgodą uczestnika).

1. „Który agent był najbardziej **naturalny** w odpowiedziach i dlaczego?"
2. „Czy zauważyłeś **różnicę w głosie** między agentami? Jak ją opisujesz?"
3. „Kiedy agent **nie zrozumiał** Twojej wypowiedzi – jak na to reagowałeś?"
4. „Czy **panel podpowiedzi** (zielone etykiety akcji) był pomocny?"
5. „Co zmieniłbyś w aplikacji, żeby badanie było **wygodniejsze**?"

---

## Checklist przed badaniem

- [ ] Klucze API w `AppConfiguration.cs` skonfigurowane
- [ ] Aplikacja uruchomiona i zweryfikowana (nagranie → transkrypcja → TTS)
- [ ] Mikrofon działa – przetestuj start/nagraj/wyślij
- [ ] Panel podpowiedzi wyświetla etykiety po „Start"
- [ ] Nazwy przedmiotów w ekwipunku (nie IDs): „Złota sakiewka", „Żelazny miecz", „Pieczętowany list"
- [ ] Nagłówek sceny: „Oberża Pod Krukiem" (nie „s-01")
- [ ] Plik CSV tworzony po pierwszej turze (sprawdź `%AppData%\Whisperer`)
- [ ] ID uczestnika ustawiony (np. P01)
- [ ] Kolejność agentów przydzielona wg tabeli kontrabalansowania
- [ ] Uczestnik poinformowany, że w S-02 i S-03 jedna akcja rozwiązuje starcie i od razu przenosi do następnej sceny
