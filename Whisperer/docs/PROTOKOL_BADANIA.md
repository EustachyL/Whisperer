# Protokół badania

## Cel eksperymentu

Badanie porównuje trzy warianty agentów AI (Deterministyczny, Afektywny, Kognitywny) w kontekście głosowej gry RPG. Hipotezy badawcze:

- **H1:** Latencja Audio-to-Audio istotnie różni się między agentami (DET < AFF < COG)
- **H2:** Subiektywna ocena jakości narracji (UEQ-S) jest wyższa dla agentów z LLM
- **H3:** Jakość głosu TTS (MOS) jest wyższa dla Afektywnego dzięki modulacji emocji
- **H4:** Kognitywny generuje mniej odpowiedzi "nie rozumiem" (niższy wskaźnik unknown intent)

**Plan badania:** wewnątrzosobowy (within-subject) – każdy uczestnik testuje wszystkich 3 agentów.

---

## Schemat sesji

```
┌─────────────────────────────────────────────────────┐
│  PRZED SESJĄ                                        │
│  ResearchSetupPage: podaj ID + wybierz kolejność    │
└──────────────────┬──────────────────────────────────┘
                   │
         ┌─────────▼─────────┐
         │  BLOK 1 (~5 min)  │  Agent A (wg kolejności)
         │  GamePage         │  ~8–12 tur głosowych
         └─────────┬─────────┘
                   │
         ┌─────────▼─────────┐
         │  ANKIETA 1        │  PostAgentSurveyPage
         │  UEQ-S + MOS      │  ~3 min
         └─────────┬─────────┘
                   │
         ┌─────────▼─────────┐
         │  BLOK 2 (~5 min)  │  Agent B
         └─────────┬─────────┘
                   │
         ┌─────────▼─────────┐
         │  ANKIETA 2        │
         └─────────┬─────────┘
                   │
         ┌─────────▼─────────┐
         │  BLOK 3 (~5 min)  │  Agent C
         └─────────┬─────────┘
                   │
         ┌─────────▼─────────┐
         │  ANKIETA 3        │
         └─────────┬─────────┘
                   │
┌──────────────────▼──────────────────────────────────┐
│  PO SESJI                                           │
│  PostSessionSummaryPage: ranking + eksport danych   │
│  Wywiad częściowo ustrukturyzowany (~10 min)        │
└─────────────────────────────────────────────────────┘
```

**Łączny czas sesji:** ~45–55 minut

---

## Ekrany badawcze (do zaimplementowania – Faza 10)

### `Views/ResearchSetupPage.xaml`

Wyświetlana przed pierwszym blokiem:
- Pole tekstowe: **ID uczestnika** (format: `P01`, `P02`, ...)
- Picker kolejności agentów (6 permutacji, patrz kontrabalansowanie)
- Przycisk "Rozpocznij badanie" → przejście do `GamePage`

### `Views/PostAgentSurveyPage.xaml`

Wyświetlana po każdym bloku (3× w sesji). Parametr: `agentId` aktualnie ocenianego agenta.

### `Views/PostSessionSummaryPage.xaml`

Wyświetlana po trzecim bloku:
- Ranking: „Który agent był najbardziej angażujący?" (RadioButton 1 z 3)
- Przycisk „Eksportuj wszystkie dane" → `Share.RequestAsync(CSV + JSON)`

---

## Kwestionariusz UEQ-S (po każdym agencie)

**User Experience Questionnaire – Short version, 8 pozycji, skala semantyczna -3 do +3**

Każda pozycja to para bipolarnych przymiotników. Uczestnik zaznacza pozycję na 7-punktowej skali.

| # | Lewy biegun | Prawy biegun | Wymiar | Uwagi |
|---|-------------|-------------|--------|-------|
| 1 | uciążliwy | przyjemny | Pragmatyczny | — |
| 2 | nieprzejrzysty | przejrzysty | Pragmatyczny | — |
| 3 | twórczy | banalny | Hedoniczny | **skala odwrócona** |
| 4 | łatwy do nauki | trudny do nauki | Pragmatyczny | **skala odwrócona** |
| 5 | wartościowy | gorszy | Hedoniczny | — |
| 6 | nudny | ekscytujący | Hedoniczny | — |
| 7 | nieinteresujący | interesujący | Hedoniczny | — |
| 8 | nieprzewidywalny | przewidywalny | Pragmatyczny | — |

**Obliczanie wyników:**
- Dla pozycji ze skalą odwróconą (3, 4): wynik = -wynik_zaznaczony
- UEQ Pragmatyczny = średnia pozycji 1, 2, 4, 8 (po korekcji odwróceń)
- UEQ Hedoniczny = średnia pozycji 3, 5, 6, 7 (po korekcji odwróceń)
- UEQ Ogólny = średnia wszystkich 8 pozycji

Wartość > 0.8 wskazuje na pozytywną ocenę; wartość < -0.8 na negatywną.

---

## Kwestionariusz MOS – jakość głosu TTS (po każdym agencie)

**Mean Opinion Score, 4 pozycje, skala Likerta 1–5**

| # | Pytanie | 1 | 5 |
|---|---------|---|---|
| 1 | Naturalność głosu | Bardzo nienaturalny | Bardzo naturalny |
| 2 | Wyrazistość emocji | Brak emocji | Bardzo wyraziste |
| 3 | Przyjemność słuchania | Bardzo nieprzyjemny | Bardzo przyjemny |
| 4 | Adekwatność do klimatu gry | Zupełnie nieadekwatny | Bardzo adekwatny |

**MOS Mean = średnia 4 pozycji** (zakres 1.0–5.0)

Próg akceptowalności dla badań TTS: MOS ≥ 3.5

---

## Pytanie otwarte (po każdym agencie)

> „Jakie wrażenie wywarł na Tobie ten asystent AI? Co było dla Ciebie najważniejsze?"

Odpowiedź tekstowa, opcjonalna. Zapisywana jako `openComment` w pliku JSON.

---

## Kontrabalansowanie kolejności agentów

Aby wyeliminować efekt kolejności, uczestnicy przydzielani są do 6 permutacji metodą **latin square 3×3**:

| Grupa | Kolejność |
|-------|-----------|
| G1 | DET → AFF → COG |
| G2 | DET → COG → AFF |
| G3 | AFF → DET → COG |
| G4 | AFF → COG → DET |
| G5 | COG → DET → AFF |
| G6 | COG → AFF → DET |

Uczestnik P01 → G1, P02 → G2, ..., P07 → G1, itp.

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
      "openComment": "Głos brzmiał bardziej dramatycznie."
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

Dla planu wewnątrzosobowego (3 warunki), zakładając:
- α = 0.05 (poziom istotności)
- Moc = 0.80
- Efekt średni (η²p = 0.06, odpowiednik f = 0.25 Cohena)

Minimalna N = **20 uczestników** (obliczenia z G*Power 3.1, test F – ANOVA RM).

Rekrutacja docelowa: 24–25 (margines na braki danych).

---

## Analiza statystyczna

### Metryki obiektywne (TTFT, Audio-to-Audio, MOS)

1. Test Shapiro-Wilka dla normalności reszt
2. **ANOVA z powtarzanymi pomiarami** (pakiet `ez` w R lub `pingouin` w Python)
3. Testy post-hoc Tukey HSD dla parami: DET vs AFF, DET vs COG, AFF vs COG
4. Wielkość efektu: η²p (eta kwadrat cząstkowe) lub Cohen's d dla porównań parami

### Metryki subiektywne (UEQ-S)

1. Friedman test (jeśli naruszenie normalności)
2. Wilcoxon signed-rank test dla porównań parami (z korektą Bonferroniego: α_korygowane = 0.05/3 = 0.017)

### Rule Violation Rate

Odsetek tur z naruszeniami reguł gry per agent: chi-kwadrat lub test Cochrana Q.

---

## Wywiad częściowo ustrukturyzowany (po sesji)

Czas: ~10 minut. Scenariusz prowadzącego:

1. „Który agent był najbardziej naturalny w odpowiedziach?"
2. „Czy zauważyłeś różnicę w głosie między agentami? Jak ją opisujesz?"
3. „Kiedy agent nie zrozumiał Twojej wypowiedzi – jak na to reagowałeś?"
4. „Co zmieniłbyś w aplikacji, żeby badanie było wygodniejsze?"

Nagrać audio (za zgodą uczestnika) lub robić notatki tekstowe.
