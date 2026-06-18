# Whisperer – Opis interfejsu użytkownika

## Ogólna struktura

Aplikacja posiada jeden ekran główny (`GamePage`). Całość opakowana jest w `ScrollView` (pasek przewijania ukryty), a wewnętrzny `Grid` jest wycentrowany i ograniczony do maksymalnej szerokości **520 px** — na szerokim ekranie Windows zawartość nie rozciąga się ponad tę wartość.

Tło strony: `#0D0D0D` (niemal czarny).

---

## Układ wierszy (Grid, 8 wierszy)

```
┌──────────────────────────────────────┐
│ Row 0  │ Pasek górny (scena / agent) │
├──────────────────────────────────────┤
│ Row 1  │ Paski HP i MP               │
├──────────────────────────────────────┤
│ Row 2  │ Tekst narracyjny (*)        │  ← rozciąga się na wolne miejsce
├──────────────────────────────────────┤
│ Row 3  │ Podpowiedzi akcji           │  ← widoczne tylko podczas sesji
├──────────────────────────────────────┤
│ Row 4  │ Transkrypcja + status       │
├──────────────────────────────────────┤
│ Row 5  │ Ekwipunek                   │
├──────────────────────────────────────┤
│ Row 6  │ Kontrolki głosowe + panel   │
├──────────────────────────────────────┤
│ Row 7  │ Eksport danych (warunkowy)  │
└──────────────────────────────────────┘
```

---

## Row 0 — Pasek górny

Dwukolumnowy `Grid`:

| Element | Binding | Styl |
|---------|---------|------|
| Nazwa sceny | `CurrentSceneName` | FontSize 13, pogrubiony, kolor `#D4C5A9` (pergamin), wyrównany do lewej |
| Aktywny agent | `ActiveAgentId` (format: `[ {0} ]`) | FontSize 12, kolor `#8B0000` (ciemnoczerwony), wyrównany do prawej |

---

## Row 1 — Paski HP i MP

Siatka 2 wiersze × 3 kolumny (`36px | * | Auto`):

| Wiersz | Etykieta | Pasek | Wartość |
|--------|----------|-------|---------|
| HP | `HP` — kolor `#CC2200` | `HealthRatio`, kolor `#CC2200`, tło `#2A2A2A`, wys. 8px | `PlayerHealth` |
| MP | `MP` — kolor `#1A4A8A` | `ManaRatio`, kolor `#1A4A8A`, tło `#2A2A2A`, wys. 8px | `PlayerMana` |

---

## Row 2 — Tekst narracyjny

`Border` z zaokrąglonymi rogami (6px), wypełnienie `#111111`, obramowanie `#2A2A2A` (1px), padding 12×10. Wewnątrz `ScrollView` z etykietą:

- Binding: `NarrativeText`
- FontSize: 16, czcionka `OpenSansRegular`, kolor `#D4C5A9`
- Minimalna wysokość: 200px
- Tekst domyślny (przed startem sesji): *„Naciśnij Start, aby rozpocząć sesję."*

---

## Row 3 — Podpowiedzi dostępnych akcji

Widoczny tylko gdy `IsSessionActive = true`.

Zawiera:
- Etykieta „Co możesz zrobić:" (FontSize 10, kolor `#555555`, kursywa)
- `CollectionView` z poziomym układem (wysokość 32px, odstępy 5px)

Każdy chip akcji:
- Tło `#0D1A0D`, obramowanie `#2A4A2A` (1px), padding 8×3, zaokrąglenie 4px
- Tekst (FontSize 11, kolor `#7ABF7A`)
- Binding: `AvailableActionHints` (kolekcja `string`)
- Wyświetla `DisplayLabel` akcji, a gdy brak — jej `ActionId`

---

## Row 4 — Transkrypcja i status potoku

Dwie etykiety w `StackLayout` (odstęp 3px):

| Element | Binding | Styl |
|---------|---------|------|
| Transkrypcja | `TranscriptionText` | FontSize 12, kolor `#666666`, kursywa, `TailTruncation`; widoczna tylko podczas sesji |
| Status potoku | `PipelineStatus` | FontSize 11, kolor `#8B0000` |

Przykładowe wartości `PipelineStatus`: `Bezczynny`, `Nasłuchuję`, `Transkrybuję`, `Myślę`, `Mówię`, `Sesja zakończona`, `Błąd mikrofonu`.

---

## Row 5 — Ekwipunek

`CollectionView` z poziomym układem (wysokość 36px, odstępy 6px), binding: `InventoryItems`.

Każdy chip przedmiotu:
- Tło `#1A1A1A`, obramowanie `#8B0000` (1px), padding 8×3, zaokrąglenie 4px
- Tekst (FontSize 11, kolor `#D4C5A9`)
- Wyświetla `DisplayName` przedmiotu (nie surowe ID)

Startowy ekwipunek scenariusza: Żelazny miecz, Złota sakiewka, Pieczętowany list królewski.

---

## Row 6 — Kontrolki

`StackLayout` (odstęp 8px) z trzema sekcjami:

### 6a. Przyciski nagrywania (zawsze widoczne)

Siatka 2 kolumny, odstęp 10px:

| Przycisk | Binding | Styl |
|---------|---------|------|
| **● Nagraj / ■ Zatrzymaj** | Tekst: `IsRecording` → `RecordingLabel` converter<br>Tło: `IsRecording` → `RecordingColor` converter<br>Komenda: `StartRecordingCommand`<br>Aktywny gdy: `IsSessionActive` | Wys. 76px, FontSize 22, pogrubiony, biały tekst, zaokrąglenie 12px; nagrywanie: `#CC2200`, bezczynny: `#4A3728` |
| **▶ Wyślij** | Komenda: `StopRecordingCommand`<br>Aktywny gdy: `IsRecording` | Wys. 76px, FontSize 22, pogrubiony, tło `#1A4A1A`, tekst `#7ABF7A`, zaokrąglenie 12px |

### 6b. Przycisk przełączania panelu

Pojedynczy przycisk:
- Tekst: `IsControlPanelVisible` → `PanelToggleLabel` converter (`▼ Start / Stop / Agent` lub `▲ Schowaj opcje`)
- Komenda: `ToggleControlPanelCommand`
- Styl: wys. 30px, tło `#1A1A1A`, tekst `#555555`, FontSize 11, zaokrąglenie 6px

### 6c. Panel ukrywalny (domyślnie zwinięty)

`StackLayout IsVisible="{Binding IsControlPanelVisible}"`, odstęp 6px.

**Start / Stop** (siatka 2 kolumny, odstęp 8px):

| Przycisk | Binding | Styl |
|---------|---------|------|
| **▶ Start** | `StartSessionCommand`; aktywny gdy `!IsSessionActive` | Wys. 48px, tło `#8B0000`, biały tekst, FontSize 14 |
| **■ Stop** | `StopSessionCommand`; aktywny gdy `IsSessionActive` | Wys. 48px, tło `#2A2A2A`, tekst `#D4C5A9`, FontSize 14 |

**Przełącznik agenta** (siatka 3 kolumny, odstęp 6px):

| Przycisk | CommandParameter | Aktywny kolor | Nieaktywny kolor |
|---------|-----------------|---------------|-----------------|
| Deterministyczny | `"deterministic"` | `#8B0000` | `#2A2A2A` |
| Afektywny | `"affective"` | `#8B0000` | `#2A2A2A` |
| Kognitywny | `"cognitive"` | `#8B0000` | `#2A2A2A` |

Każdy przycisk: wys. 38px, tekst `#D4C5A9`, FontSize 11. Aktywność określa `ActiveAgentColor` converter (`IsDeterministicActive` / `IsAffectiveActive` / `IsCognitiveActive`).

---

## Row 7 — Eksport danych (warunkowy)

Widoczny tylko gdy `HasTelemetryData = true` (po zakończeniu sesji, gdy istnieje plik `telemetry_*.csv`).

- Tekst: `Eksportuj dane sesji`
- Komenda: `ExportDataCommand` — otwiera systemowy dialog udostępniania pliku CSV
- Styl: wys. 40px, tło `#1A3A1A`, tekst `#7ABF7A`, FontSize 12, zaokrąglenie 6px, margines górny 4px

---

## Paleta kolorów

| Token | Wartość | Zastosowanie |
|-------|---------|--------------|
| Tło | `#0D0D0D` | Strona główna |
| Tło narracji | `#111111` | Ramka tekstu narracyjnego |
| Tło elementów | `#1A1A1A` / `#2A2A2A` | Chipy, przyciski nieaktywne |
| Tekst główny | `#D4C5A9` | Narracja, etykiety, ekwipunek (pergamin) |
| Akcent czerwony | `#8B0000` | HP etykieta, nazwa agenta, Start, aktywny agent |
| Czerwony nagrywanie | `#CC2200` | Pasek HP, przycisk nagrywania aktywny |
| Szarobrązowy | `#4A3728` | Przycisk nagrywania nieaktywny |
| Niebieski MP | `#1A4A8A` | Pasek MP |
| Zielony akcja | `#7ABF7A` | Chipy akcji, przycisk Wyślij |
| Zielony ciemny | `#1A4A1A` / `#1A3A1A` | Tło przycisku Wyślij, eksport |
| Szary systemowy | `#555555` / `#666666` | Przycisk panelu, transkrypcja |

---

## Stany interfejsu

### Przed startem sesji (`IsSessionActive = false`)

- Narracja: *„Naciśnij Start, aby rozpocząć sesję."*
- Podpowiedzi akcji: ukryte
- Transkrypcja: ukryta
- Przyciski Nagraj / Wyślij: wyłączone (wyszarzone)
- Panel ukrywalny: dostępny (można rozwinąć i uruchomić sesję)

### Podczas aktywnej sesji (`IsSessionActive = true`)

- Podpowiedzi akcji: widoczne, aktualizowane przy każdej zmianie sceny
- Transkrypcja: widoczna (aktualizowana po każdym STT)
- Przycisk Nagraj: aktywny; zmienia wygląd i etykietę podczas nagrywania
- Przycisk Wyślij: aktywny tylko gdy `IsRecording = true`
- ▶ Start: wyłączony

### Po zakończeniu sesji (`IsSessionActive = false`, plik CSV istnieje)

- Pasek statusu: *„Sesja zakończona"*
- Przycisk eksportu: widoczny

---

## Konwertery (Resources)

| Klucz | Typ | TrueObject | FalseObject |
|-------|-----|------------|-------------|
| `InvertBool` | `InvertedBoolConverter` | — | — |
| `ActiveAgentColor` | `BoolToObjectConverter` | `#8B0000` | `#2A2A2A` |
| `RecordingColor` | `BoolToObjectConverter` | `#CC2200` | `#4A3728` |
| `RecordingLabel` | `BoolToObjectConverter` | `■ Zatrzymaj` | `● Nagraj` |
| `PanelToggleLabel` | `BoolToObjectConverter` | `▲ Schowaj opcje` | `▼ Start / Stop / Agent` |
