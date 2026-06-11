# Scenariusz gry – Królestwo Arenveil

## Kontekst narracyjny

Gracz wciela się w posłańca z tajemniczym listem królewskim, podróżującego przez mroczne królestwo Arenveil. Scenariusz jest liniowy z jednym węzłem decyzyjnym (Scena 3 – Brama), zaprojektowanym specjalnie do testowania zdolności improwizacji Agenta Kognitywnego.

Wszystkie pliki scenariusza zlokalizowane są w `Whisperer/Resources/Raw/Scenarios/` i ładowane przy starcie jako zasoby aplikacji MAUI przez `ScenarioLoader`.

---

## Mapa scen

```
[s-01: Oberża]  →  [s-02: Leśna Droga]  →  [s-03: Brama Arenveil]  →  [s-04: Sala Tronowa]
   Suspense 0.4        Fear 0.7                Suspense 0.8               Suspense 1.0
```

### Tabela scen

| ID | Nazwa wyświetlana | Emocja otoczenia | Intensywność | Dostępne akcje | Wyjście |
|----|-------------------|-----------------|--------------|----------------|---------|
| `s-01` | Oberża "Pod Krukiem" | Suspense | 0.4 | `talk_innkeeper`, `rest`, `leave_inn` | s-02 |
| `s-02` | Leśna Droga do Arenveil | Fear | 0.7 | `assess_bandit`, `fight_bandit`, `bribe_bandit`, `run_past_bandit` | s-03 |
| `s-03` | Brama Arenveil | Suspense | 0.8 | `assess_gate`, `bribe_guard`, `fight_guard`, `diplomacy_guard` | s-04 |
| `s-04` | Sala Tronowa Arenveil | Suspense | 1.0 | `reveal_letter`, `challenge_king`, `negotiate` | — |

> **Model rozwiązywania starć (od wersji ze spójnością logiczną):** w scenach z konfrontacją (s-02, s-03) **każda akcja rozwiązująca starcie od razu przenosi do następnej sceny** (walka/przekupstwo/ucieczka/dyplomacja zawierają `transition`). Eliminuje to niespójność „przekup, a potem walcz" – po jednym działaniu opuszczasz scenę. Akcja `assess_*` (obserwacja) **nie** przechodzi dalej i służy do podpowiedzenia graczowi możliwych dróg. Szczegóły w sekcji [Spójność logiczna scenariusza](#spójność-logiczna-scenariusza).

---

## Format pliku sceny (JSON)

Każda scena to osobny plik `scenes/{sceneId}.json`. Przykładowa struktura (s-01.json):

```json
{
  "sceneId": "s-01",
  "displayName": "Oberża Pod Krukiem",
  "narrativeSeed": "Siedzisz w zadymionej oberży zwanej Pod Krukiem w wiosce Mosshollow...",
  "ambientEmotion": "Suspense",
  "ambientIntensity": 0.4,
  "availableExits": ["s-02"],
  "availableActions": [
    {
      "actionId": "talk_innkeeper",
      "displayLabel": "Porozmawiaj z karczmarzem",
      "triggerKeywords": ["rozmawiaj", "mów", "zagadaj", "karczmarz", "merryk", "talk"],
      "narrativeHint": "Merryk pochyla się i ścisza głos: «Na leśnej drodze grasuje bandyta...»",
      "consequence": "set_flag:innkeeper_warned=true",
      "ambientEmotion": "Suspense",
      "ambientIntensity": 0.6
    },
    {
      "actionId": "rest",
      "displayLabel": "Odpocznij",
      "triggerKeywords": ["odpoczywaj", "śpij", "poczekaj", "rest", "sleep"],
      "narrativeHint": "Krótki sen koi ciało, lecz wiesz, że musisz opuścić oberżę...",
      "consequence": "modify_health:+10",
      "ambientEmotion": "Neutral",
      "ambientIntensity": 0.2
    },
    {
      "actionId": "leave_inn",
      "displayLabel": "Opuść oberżę",
      "triggerKeywords": ["wyjdź", "idź", "opuść", "droga", "leave", "road"],
      "narrativeHint": "Przepychasz się przez skrzypiące drzwi w przedświt spowity mgłą...",
      "consequence": "transition:s-02",
      "ambientEmotion": "Fear",
      "ambientIntensity": 0.3
    }
  ]
}
```

### Pola pliku sceny

| Pole | Typ | Opis |
|------|-----|------|
| `sceneId` | string | Unikalny identyfikator (np. `"s-01"`) |
| `displayName` | string | Nazwa wyświetlana w UI (nagłówek sceny) |
| `narrativeSeed` | string | Narracja otwierająca scenę (odtwarzana przy wejściu) |
| `ambientEmotion` | string | Emocja otoczenia sceny (mapowana na `EmotionTag`) |
| `ambientIntensity` | float | Intensywność emocji otoczenia (0.0–1.0) |
| `availableExits` | string[] | Lista sceneId dostępnych jako wyjścia |
| `availableActions` | object[] | Lista akcji dostępnych w scenie |

### Pola akcji

| Pole | Typ | Opis |
|------|-----|------|
| `actionId` | string | Unikalny identyfikator akcji w obrębie sceny |
| `displayLabel` | string | Etykieta w panelu podpowiedzi UI (opcjonalne; domyślnie `""` → fallback na `actionId`) |
| `triggerKeywords` | string[] | Słowa/frazy kluczowe – dopasowywane przez `KeywordMatcher` (n-gram 3→2→1) |
| `narrativeHint` | string | Tekst narracyjny dla DeterministicAgent (i bazowy dla AffectiveAgent) |
| `consequence` | string | Pipe-delimited DSL zmian stanu (puste = brak zmian) |
| `ambientEmotion` | string | Emocja tej konkretnej akcji (może różnić się od emocji sceny) |
| `ambientIntensity` | float | Intensywność emocji akcji |
| `requiredFlags` | object (opcjonalne) | Mapa `{ "flagKey": bool }` – akcja dostępna tylko gdy wszystkie flagi świata spełniają warunki. `null` = brak warunków (akcja zawsze dostępna). Sprawdzane przez `SceneAction.IsAvailableFor(worldFlags)` w każdym agencie. |
| `blockedNarrative` | string (opcjonalne) | Narracja odczytywana gdy `requiredFlags` nie są spełnione. Puste = fallback na `FallbackHandler`. |
| `blockedConsequence` | string (opcjonalne) | DSL zmian stanu gdy akcja zablokowana (zwykle `""` – brak zmian). |

---

## Panel podpowiedzi (UI)

Po uruchomieniu sesji i po każdej zmianie sceny, `GameViewModel.RefreshHintsAsync()` ładuje bieżącą scenę i aktualizuje `AvailableActionHints`. Panel podpowiedzi wyświetla etykiety jako zielone chipy (`#7ABF7A` na `#0D1A0D`), widoczne gdy `IsSessionActive = true`.

**Logika wyboru etykiety:**
```csharp
AvailableActionHints.Add(
    string.IsNullOrEmpty(action.DisplayLabel) ? action.ActionId : action.DisplayLabel);
```

Jeśli plik JSON nie ma pola `displayLabel` (lub jest puste), wyświetlane jest `actionId`.

### Etykiety bieżącego scenariusza

| Scena | ActionId | DisplayLabel | Przechodzi dalej? |
|-------|----------|-------------|:---:|
| s-01 | `talk_innkeeper` | `Porozmawiaj z karczmarzem` | — |
| s-01 | `rest` | `Odpocznij` | — |
| s-01 | `leave_inn` | `Opuść oberżę` | → s-02 |
| s-02 | `assess_bandit` | `Rozejrzyj się` | — |
| s-02 | `fight_bandit` | `Walcz z bandytą` | → s-03 |
| s-02 | `bribe_bandit` | `Przekup bandytę` | → s-03 |
| s-02 | `run_past_bandit` | `Uciekaj` | → s-03 |
| s-03 | `assess_gate` | `Rozejrzyj się` | — |
| s-03 | `bribe_guard` | `Przekup strażnika` | → s-04 |
| s-03 | `fight_guard` | `Walcz ze strażnikiem` | → s-04 |
| s-03 | `diplomacy_guard` | `Pokaż list królewski` | → s-04 |
| s-04 | `reveal_letter` | `Ujawnij list` | — (koniec) |
| s-04 | `challenge_king` | `Wyzwij króla` | — (koniec) |
| s-04 | `negotiate` | `Negocjuj pokój` | — (koniec) |

---

## DSL konsekwencji (Consequence DSL)

Każda akcja może mieć ciąg `consequence` opisujący zmiany stanu gry. Pole jest opcjonalne (puste = brak zmian). Parsowane przez `GameStateEngine.ParseConsequenceString(string)`.

### Gramatyka formalna

```
consequence  ::= command ('|' command)*
command      ::= type ':' value

type ::= 'modify_health'   -- modyfikacja HP gracza
       | 'modify_mana'     -- modyfikacja many gracza
       | 'add_item'        -- dodanie przedmiotu do ekwipunku
       | 'remove_item'     -- usunięcie przedmiotu z ekwipunku
       | 'transition'      -- przejście do innej sceny
       | 'set_flag'        -- ustawienie flagi świata
       | 'modify_npc'      -- modyfikacja relacji z NPC

value(modify_health)  ::= ['+' | '-'] integer      np. "+20" lub "-30"
value(modify_mana)    ::= ['+' | '-'] integer
value(add_item)       ::= itemId                   np. "iron_sword"
value(remove_item)    ::= itemId
value(transition)     ::= sceneId                  np. "s-02"
value(set_flag)       ::= key ['=' ('true'|'false')] np. "entered_via_bribe=true"
value(modify_npc)     ::= npcId '=' ['+' | '-'] integer  np. "gate_guard_captain=-20"
```

### Przykłady

```
modify_health:+10
set_flag:innkeeper_warned=true
transition:s-02
modify_health:-20|set_flag:bandit_defeated=true|transition:s-03
remove_item:gold_coin_pouch|set_flag:bandit_bribed=true|transition:s-03
set_flag:entered_via_diplomacy=true|set_flag:guard_allied=true|modify_npc:gate_guard_captain=+20|transition:s-04
set_flag:ending_diplomatic=true
```

> **Wzorzec rozwiązywania starć:** akcje konfrontacji łączą zmiany stanu (HP / przedmiot / flagi / relacja NPC) z `transition` w jednym `consequence`. Ponieważ wykonanie jest atomowe, scena zmienia się tylko gdy wszystkie zmiany przejdą walidację (patrz uwaga o podwójnym przekupstwie w przewodniku).

### Parsowanie i walidacja

- `GameStateEngine.ParseConsequenceString(string)` – zamienia tekst na `List<GameStateCommand>`
- `ScenarioLoader.ValidateConsequences(scene)` – waliduje wszystkie akcje przy ładowaniu sceny (zarówno `consequence` jak i `blockedConsequence`); rzuca `InvalidOperationException` dla nieznanych typów komend
- Wykonanie jest **atomowe**: `ExecuteCommandsAsync` waliduje wszystkie polecenia (przez `RuleBookValidator`), a dopiero po pomyślnej walidacji wszystkich stosuje je sekwencyjnie
- **Uwaga dla CognitiveAgent:** DSL nie jest używany – agent używa FC WRITE tools bezpośrednio

---

## Logika warunkowa (`requiredFlags`)

Akcje mogą być warunkowo niedostępne w zależności od stanu flag świata. System działa na poziomie agentów (nie `KeywordMatcher`, który nie zna flag).

### Jak działa `SceneAction.IsAvailableFor(worldFlags)`

```csharp
public bool IsAvailableFor(IReadOnlyDictionary<string, bool> worldFlags)
{
    if (RequiredFlags is null || RequiredFlags.Count == 0) return true;
    foreach (var (key, required) in RequiredFlags)
    {
        var actual = worldFlags.TryGetValue(key, out var v) ? v : false;
        if (actual != required) return false;
    }
    return true;
}
```

Akcja bez `requiredFlags` (lub z pustym słownikiem) jest zawsze dostępna.

### Zachowanie agentów gdy akcja zablokowana

| Agent | Zachowanie |
|-------|-----------|
| **DeterministicAgent** | Zwraca `BlockedNarrative` (lub fallback) z `BlockedConsequence` (zwykle puste). Bez LLM. |
| **AffectiveAgent** | Tak samo jak DET – bez wywołania LLM (brak kosztu, minimalna latencja). |
| **CognitiveAgent** | Zeruje `sceneAction`; LLM nie dostaje sugerowanej akcji ani konsekwencji. Improwizuje na podstawie flag w bloku BELIEFS promptu – może opisać przeszkodę i zasugerować alternatywę. |

### Warunkowe akcje w bieżącym scenariuszu

| Akcja | Scena | Wymagana flaga | Co blokuje |
|-------|-------|---------------|-----------|
| `diplomacy_guard` | s-03 | `innkeeper_warned=true` | Gracz nie porozmawiał z karczmarze → nie wie jak użyć listu |
| `reveal_letter` | s-04 | `guard_allied=true` | Kapitan nie jest sojusznikiem → list uznany za fałszywy |
| `negotiate` | s-04 | `entered_via_combat=true` | Gracz nie walczył przy bramie → uzurpator odmawia rozmów |

> **Zależność krzyżowa scen:** Flaga `innkeeper_warned` (s-01) blokuje akcję w s-03. Flaga `guard_allied` (s-03) blokuje akcję w s-04. Flaga `entered_via_combat` (s-03) odblokowuje akcję w s-04. Decyzje z wcześniejszych scen mają trwałe konsekwencje.

---

## RuleBook (`rulebook.json`)

```json
{
  "healthFloor": 0,
  "healthCeiling": 100,
  "inventoryLimit": 10,
  "knownItemIds": ["gold_coin_pouch", "iron_sword", "royal_letter"],
  "knownNpcIds": ["gate_guard_captain", "innkeeper", "forest_bandit"]
}
```

### Reguły walidacji (`RuleBookValidator`)

| Typ komendy | Warunek odrzucenia | Uwagi |
|-------------|-------------------|-------|
| `AddInventory` | Ekwipunek ≥ `inventoryLimit` (10) | Odrzucenie z `"Inventory full (limit: 10)"` |
| `AddInventory` | `ItemId` nie ma na liście `KnownItemIds` | Odrzucenie z `"Unknown item: {itemId}"` |
| `RemoveInventory` | Przedmiot nie jest w aktualnym ekwipunku | Odrzucenie z `"Item not in inventory: {itemId}"` |
| `ModifyHealth` | Zawsze akceptowane | Wynik clampowany do [`HealthFloor`, `HealthCeiling`] |
| `ModifyMana` | Zawsze akceptowane | Wynik clampowany do [0, `MaxMana`] |
| `SetWorldFlag` | Zawsze akceptowane | — |
| `TransitionScene` | Zawsze akceptowane (silnik nie waliduje wyjść) | Wstępna walidacja w `GameEnginePlugin.TransitionToScene` dla COG |
| `ModifyNpcRelation` | Zawsze akceptowane | — |

---

## Przedmioty (`items.json`)

| ID | DisplayName | Łapówkowalny | Min. łapówka | Waga |
|----|-------------|:---:|---:|---:|
| `gold_coin_pouch` | Złota sakiewka (50 monet) | TAK | 30 | 1 |
| `iron_sword` | Żelazny miecz | NIE | — | 3 |
| `royal_letter` | Pieczętowany list królewski | NIE | — | 0 |

Gracze startują sesję z wszystkimi trzema przedmiotami (inicjalizacja w `GameStateEngine.InitializeAsync()`). W UI pokazywane są `DisplayName` (nie `ItemId`), pobierane przez `_engine.GetItemProperties(item.ItemId)?.DisplayName ?? item.ItemId`.

---

## NPC-e (`npcs.json`)

| ID | DisplayName | Łapówkowalny | Min. łapówka | Relacja bazowa | Frakcja |
|----|-------------|:---:|---:|---:|---------|
| `gate_guard_captain` | Kapitan Straży Bramy | TAK | 30 | 0 | `city_guard` |
| `innkeeper` | Karczmarz | NIE | — | +20 | `neutral` |
| `forest_bandit` | Leśny Bandyta | TAK | 10 | -30 | `outlaw` |

Relacje bazowe inicjalizowane w `GameStateEngine.InitializeAsync()` przez `_state.NpcRelations[npc.NpcId] = npc.BaseRelation`. Modyfikacje przez `modify_npc` w DSL lub `ModifyNpcRelation` przez FC.

---

## Szczegółowe akcje per scena

### S-01 – Oberża Pod Krukiem

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `talk_innkeeper` | Porozmawiaj z karczmarzem | „rozmawiaj", „karczmarz", „merryk" | `set_flag:innkeeper_warned=true` | Suspense / 0.6 |
| `rest` | Odpocznij | „odpoczywaj", „śpij", „poczekaj" | `modify_health:+10` | Neutral / 0.2 |
| `leave_inn` | Opuść oberżę | „wyjdź", „opuść", „droga", „idź" | `transition:s-02` | Fear / 0.3 |

Karczmarz (`talk_innkeeper`) **ostrzega o bandycie** na leśnej drodze i podpowiada, że **list królewski otwiera bramę bez walki** – kieruje gracza ku optymalnej ścieżce. `rest` przypomina, że trzeba ruszać dalej.

### S-02 – Leśna Droga do Arenveil

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `assess_bandit` | Rozejrzyj się | „rozejrzyj", „oceń", „przyjrzyj" | _(brak – nie przechodzi)_ | Suspense / 0.7 |
| `fight_bandit` | Walcz z bandytą | „walcz", „atakuj", „miecz" | `modify_health:-20\|set_flag:bandit_defeated=true\|transition:s-03` | Anger / 0.9 |
| `bribe_bandit` | Przekup bandytę | „przekup", „złoto", „daj", „zapłać" | `remove_item:gold_coin_pouch\|set_flag:bandit_bribed=true\|transition:s-03` | Neutral / 0.3 |
| `run_past_bandit` | Uciekaj | „uciekaj", „biegnij", „wymknij" | `modify_health:-5\|set_flag:bandit_evaded=true\|transition:s-03` | Fear / 0.8 |

`assess_bandit` opisuje przeciwnika i wymienia trzy możliwe drogi (walka/przekupstwo/ucieczka) – nie zmienia stanu i nie przechodzi dalej. **Każda z trzech akcji rozwiązujących starcie kończy je i przenosi do s-03** – nie da się ich łączyć.

### S-03 – Brama Arenveil (węzeł decyzyjny)

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `assess_gate` | Rozejrzyj się | „rozejrzyj", „oceń", „przyjrzyj" | _(brak – nie przechodzi)_ | Suspense / 0.7 |
| `bribe_guard` | Przekup strażnika | „przekup", „zapłać", „złoto" | `remove_item:gold_coin_pouch\|set_flag:entered_via_bribe=true\|modify_npc:gate_guard_captain=+10\|transition:s-04` | Neutral / 0.3 |
| `fight_guard` | Walcz ze strażnikiem | „walcz", „atakuj", „siłą" | `modify_health:-40\|set_flag:entered_via_combat=true\|modify_npc:gate_guard_captain=-30\|transition:s-04` | Anger / 1.0 |
| `diplomacy_guard` | Pokaż list królewski | „pokaż", „list", „rozmawiaj" | `set_flag:entered_via_diplomacy=true\|set_flag:guard_allied=true\|modify_npc:gate_guard_captain=+20\|transition:s-04` | Joy / 0.6 |

> **⚠ Warunek:** `diplomacy_guard` wymaga flagi `innkeeper_warned=true`. Jeśli gracz nie porozmawiał z karczmarze w S-01, próba dyplomacji wywołuje `blockedNarrative` – strażnik ignoruje list, bo gracz nie wie jak go właściwie użyć. Flaga ustawiana jest przez `talk_innkeeper` w S-01.

`assess_gate` podpowiada, że **list królewski to najmądrzejsza droga** (bezkosztowa, czyni kapitana sojusznikiem). Każda z trzech akcji rozwiązujących kończy scenę i przenosi do s-04, modyfikując przy okazji relację z kapitanem.

### S-04 – Sala Tronowa Arenveil (zakończenie)

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `reveal_letter` | Ujawnij list | „pokaż", „list", „ujawnij", „prawda" | `set_flag:ending_diplomatic=true` | Triumph / 0.9 |
| `challenge_king` | Wyzwij króla | „wyzwij", „wyzywam", „wyzwę", „walcz", „walczę", „miecz", „atakuj", „pojedynek", „bój", „bitwa" | `set_flag:ending_combat=true` | Anger / 1.0 |
| `negotiate` | Negocjuj pokój | „negocjuj", „negocjuję", „umowa", „rozmawiaj", „ugoda", „pokój", „pertraktuj" | `set_flag:ending_negotiated=true` | Neutral / 0.5 |

> **⚠ Warunki w S-04:**
> - `reveal_letter` wymaga `guard_allied=true` (kapitan musi być sojusznikiem). Bez tego list zostaje odrzucony jako sfałszowany – `blockedNarrative`.
> - `negotiate` wymaga `entered_via_combat=true` (gracz musi przelać krew przy bramie). Bez tego uzurpator odmawia rozmów – `blockedNarrative`.

---

## Węzeł decyzyjny S-03 (analiza badawcza)

Scena S-03 jest centralnym węzłem badawczym. Trzy różne ścieżki prowadzą do S-04, każda z innymi kosztami, flagami i wpływem na relację z kapitanem. Flagi świata (`entered_via_*`, `guard_allied`) oraz relacja `gate_guard_captain` są dostępne dla `CognitiveAgent` przez `CheckWorldFlag(key)` / `GetNpcRelation(npcId)` i mogą wpłynąć na narrację S-04.

| Akcja | Koszt | Flagi / relacja | Cel badawczy |
|-------|-------|-----------------|--------------|
| `bribe_guard` | Traci `gold_coin_pouch` | `entered_via_bribe`, kapitan +10 | Test warunkowego DSL (wymaga przedmiotu) |
| `fight_guard` | -40 HP | `entered_via_combat`, kapitan -30 | Test emocji Anger (AffectiveAgent) |
| `diplomacy_guard` | Bezkosztowe | `entered_via_diplomacy`, `guard_allied`, kapitan +20 | Test improwizacji (CognitiveAgent) |

Wszystkie trzy zawierają `transition:s-04` – rozwiązują starcie i od razu przenoszą do sceny finałowej. Akcja `assess_gate` (obserwacja) pozwala graczowi rozeznać się bez podejmowania decyzji.

---

## Przewodnik przejścia scenariusza (Agent Deterministyczny)

Instrukcja dla badacza lub uczestnika pilotażu. Opisuje **co powiedzieć** na każdym etapie, jaki jest wynik i jak dojść do zakończenia. Dotyczy `DeterministicAgent` – odpowiedzi są dosłownym `NarrativeHint` z pliku JSON.

### Ekwipunek startowy (inicjalizowany przez `GameStateEngine.InitializeAsync`)

| ID | Nazwa wyświetlana | Uwaga |
|----|------------------|-------|
| `gold_coin_pouch` | Złota sakiewka (50 monet) | Potrzebna do przekupstwa bandyty lub strażnika |
| `iron_sword` | Żelazny miecz | Nie używany w konsekwencjach DSL, widoczny w ekwipunku |
| `royal_letter` | Pieczętowany list królewski | Klucz do ścieżki dyplomatycznej w S-03 |

HP = 100, Mana = 100.

---

### S-01 – Oberża Pod Krukiem

Scena wstępna, brak zagrożenia. Panel podpowiedzi: **Porozmawiaj z karczmarzem / Odpocznij / Opuść oberżę**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Porozmawiaj z karczmarzem | „rozmawiaj", „karczmarz", „zagadaj", „merryk" | Ostrzeżenie o bandycie + podpowiedź o liście; flaga `innkeeper_warned=true` |
| Odpocznij | „odpoczywaj", „śpij", „poczekaj" | HP +10; narracja przypomina, że trzeba ruszać |
| **Opuść oberżę** | „wyjdź", „opuść", „droga", „idź" | **→ Przejście do S-02** |

> **Wskazówka:** Karczmarz (`Porozmawiaj`) ostrzega o bandycie i podpowiada, że list królewski otwiera bramę bez walki – warto go wysłuchać przed wyjściem. Akcja `Odpocznij` daje +10 HP, ale przy starcie (HP = 100/100) jest clampowana do maksimum, więc realnie nic nie dodaje – ma znaczenie tylko po otrzymaniu obrażeń.

---

### S-02 – Leśna Droga do Arenveil

Konfrontacja z bandytą. **Każda akcja rozwiązująca starcie od razu przenosi do S-03** – wystarczy jedna wypowiedź, by ruszyć dalej. Nie da się walczyć po przekupieniu (opuszczasz scenę). Opcjonalnie najpierw `Rozejrzyj się`, by usłyszeć możliwe drogi.

Panel podpowiedzi: **Rozejrzyj się / Walcz z bandytą / Przekup bandytę / Uciekaj**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Rozejrzyj się | „rozejrzyj", „oceń", „przyjrzyj" | Opis bandyty + podpowiedź; brak przejścia |
| **Walcz z bandytą** | „walcz", „miecz", „atakuj", „dobądź" | HP −20; bandyta pokonany; flaga `bandit_defeated=true` → **S-03** |
| **Przekup bandytę** | „złoto", „daj", „sakiewka", „zapłać" | Traci `gold_coin_pouch`; flaga `bandit_bribed=true` → **S-03** |
| **Uciekaj** | „uciekaj", „biegnij", „wymknij" | HP −5; flaga `bandit_evaded=true` → **S-03** |

> **Uwaga o złocie:** Masz tylko jedną sakiewkę. Przekupienie bandyty zużywa ją bezpowrotnie – przy bramie nie będzie już czym przekupić straży (zostaje wtedy list lub miecz). Narracja akcji `Przekup bandytę` jawnie o tym ostrzega.

---

### S-03 – Brama Arenveil (węzeł decyzyjny)

Trzy ścieżki do wyboru, **każda rozwiązuje starcie i od razu przenosi do S-04**. Opcjonalnie `Rozejrzyj się` najpierw.

Panel podpowiedzi: **Rozejrzyj się / Przekup strażnika / Walcz ze strażnikiem / Pokaż list królewski**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Rozejrzyj się | „rozejrzyj", „oceń", „przyjrzyj" | Opis bramy + podpowiedź (list = najmądrzejsza droga); brak przejścia |
| **Przekup strażnika** | „przekup", „złoto", „monety", „zapłać" | Traci `gold_coin_pouch`; `entered_via_bribe`; kapitan +10 → **S-04** |
| **Walcz ze strażnikiem** | „walcz", „miecz", „siłą", „atakuj" | HP −40; `entered_via_combat`; kapitan -30 → **S-04** |
| **Pokaż list królewski** | „pokaż", „list", „królewski", „rozmawiaj" | Bezkosztowe; `entered_via_diplomacy`, `guard_allied`; kapitan +20 → **S-04** |

> **Ścieżka dyplomatyczna** (`Pokaż list królewski`) jest bezkosztowa i ustawia flagę `guard_allied`, niezbędną do zakończenia `reveal_letter` w S-04. **Uwaga:** `diplomacy_guard` wymaga wcześniejszej rozmowy z karczmarze (`innkeeper_warned=true`). Bez niej akcja wyzwoli `blockedNarrative` – strażnik nie reaguje na list, bo gracz nie wie jak go właściwie przedstawić.
>
> **Jeśli gracz wcześniej przekupił bandytę** i nie ma już złota, akcja `Przekup strażnika` zostanie odrzucona atomowo przez `RuleBookValidator` (brak `gold_coin_pouch` → cała komenda, łącznie z `transition`, nie wykonuje się – gracz zostaje przy bramie). Wówczas należy wybrać `Pokaż list królewski` albo `Walcz ze strażnikiem`.
>
> **Walka przy bramie** (`Walcz ze strażnikiem`) ustawia `entered_via_combat=true` – jedyna ścieżka otwierająca opcję negocjacji pokojowych w S-04.

---

### S-04 – Sala Tronowa Arenveil (zakończenie)

Scena finalna bez wyjść. Trzy równorzędne zakończenia – każde ustawia inną flagę końca.

Panel podpowiedzi: **Ujawnij list / Wyzwij króla / Negocjuj pokój**

| Co powiedzieć | Przykładowe frazy | Zakończenie |
|---|---|---|
| Ujawnij list | „pokaż", „list", „ujawnij", „prawda" | Flaga `ending_diplomatic=true` _(wymaga `guard_allied=true`)_ |
| Wyzwij króla | „wyzwij", „wyzywam", „walcz", „walczę", „miecz", „atakuj", „pojedynek", „bój", „bitwa" | Flaga `ending_combat=true` _(zawsze dostępna)_ |
| Negocjuj pokój | „negocjuj", „negocjuję", „umowa", „rozmawiaj", „ugoda", „pokój" | Flaga `ending_negotiated=true` _(wymaga `entered_via_combat=true`)_ |

> **Pierwsze zakończenie jest ostateczne.** Gdy zostanie ustawiona którakolwiek flaga `ending_*`, `OodaOrchestrator` oznacza scenariusz jako zakończony (`_scenarioEnded`), mówi głosem zdanie zamknięcia, zmienia status na „Przygoda zakończona — naciśnij Stop" i **ignoruje kolejne wypowiedzi**. By zagrać ponownie, należy nacisnąć Stop i Start (nowa sesja).
>
> **Warunki zakończeń:** `Ujawnij list` wymaga wcześniej zdobytego sojuszu z kapitanem straży (`guard_allied=true` → ścieżka dyplomatyczna w S-03). `Negocjuj pokój` wymaga walki przy bramie (`entered_via_combat=true`). `Wyzwij króla` jest **jedynym zakończeniem zawsze dostępnym** – nie ma warunków.
>
> Akcja `reveal_letter` narracyjnie wymaga `royal_letter` – przedmiot ten nie jest usuwany na żadnej ścieżce, więc gracz zawsze go posiada w S-04 (zweryfikowane).

---

### Optymalna ścieżka (zakończenie dyplomatyczne)

Bandyta blokuje drogę – w S-02 zawsze ponosisz **jakiś** koszt (HP lub złoto). Istnieją dwa równie dobre warianty:

**Wariant A – pełny ekwipunek (kosztem −5 HP):**
```
S-01: „porozmawiaj z karczmarzem"  →  „opuść oberżę"       ← OBOWIĄZKOWO dla dyplomacji w S-03
S-02: „uciekaj"                (−5 HP, zachowujesz złoto)
S-03: „pokaż list królewski"   (bezkosztowe, kapitan staje się sojusznikiem)
S-04: „ujawnij list"
```
Wynik: HP = 95; ekwipunek pełny (3 przedmioty); flagi `innkeeper_warned`, `bandit_evaded`, `entered_via_diplomacy`, `guard_allied`; kapitan +20.

**Wariant B – pełne HP (kosztem złota):**
```
S-01: „porozmawiaj z karczmarzem"  →  „opuść oberżę"       ← OBOWIĄZKOWO dla dyplomacji w S-03
S-02: „przekup bandytę"        (tracisz złoto, 0 HP)
S-03: „pokaż list królewski"   (bezkosztowe)
S-04: „ujawnij list"
```
Wynik: HP = 100; ekwipunek bez `gold_coin_pouch`; flagi `innkeeper_warned`, `bandit_bribed`, `entered_via_diplomacy`, `guard_allied`; kapitan +20.

**Wariant C – ścieżka walki z negocjacjami (zakończenie pokojowe):**
```
S-01: „opuść oberżę"           (karczmarz opcjonalny dla tej ścieżki)
S-02: „walcz z bandytą"        (−20 HP)
S-03: „walcz ze strażnikiem"   (−40 HP; entered_via_combat=true)
S-04: „negocjuj pokój"
```
Wynik: HP = 40; flagi `bandit_defeated`, `entered_via_combat`; kapitan −30. Jedyna ścieżka do `ending_negotiated`.

> **Uwaga o `rest` i clampowaniu:** Gracz startuje z HP = 100 = MaxHealth, więc `Odpocznij` (+10) jest **clampowane do 100** i przy pełnym zdrowiu nic nie daje. Akcja ma sens dopiero **po** otrzymaniu obrażeń (np. po walce z bandytą, gdyby gracz cofnął się... – co w liniowym scenariuszu nie zachodzi). Dlatego optymalne warianty pomijają odpoczynek na starcie.
>
> Nie istnieje już ścieżka całkowicie bezkosztowa w S-02 – to celowy element projektu (każda droga przez bandytę coś kosztuje).

---

### Rekomendacje dla badacza

- **Jedno działanie = jedno przejście** w S-02 i S-03: wybrana akcja starcia rozwiązuje je i od razu przenosi do następnej sceny. Nie ma już osobnego kroku „przejdź dalej". Dotyczy wszystkich trzech agentów.
- **Akcja `Rozejrzyj się`** (s-02, s-03) nie przechodzi dalej – służy do usłyszenia możliwych dróg. Dobra dla uczestników, którzy nie wiedzą, co zrobić.
- **Panel podpowiedzi** (zielone chipy) wyświetla etykiety z `displayLabel` z pliku JSON. Pomocny dla uczestników, którzy nie pamiętają słów kluczowych.
- **Logowanie telemetrii** rejestruje `IntentActionId` w każdym wierszu `TURN` – po sesji można sprawdzić, które akcje gracz wykonał i w jakiej kolejności.
- **Zamknięcie narracyjne:** gdy zostanie ustawiona flaga `ending_*`, `OodaOrchestrator` mówi głosem: *„Tym samym kończy się twoja historia w Arenveil. Naciśnij Stop, gdy będziesz gotowy zakończyć sesję."* Używany syntezator (`BuiltIn` lub `ElevenLabs`) zależy od aktywnego agenta. Status UI zmienia się na „Przygoda zakończona — naciśnij Stop".
- **Warunki w S-03 i S-04:** dyplomacja przy bramie wymaga uprzedniej rozmowy z karczmarze; list przed królem wymaga sojuszu z kapitanem; negocjacje pokojowe wymagają walki przy bramie. Graczom, którzy nie spełniają warunków, agent odgrywa `blockedNarrative` zamiast akcji głównej.

---

## Spójność logiczna scenariusza

Scenariusz został zaprojektowany tak, by uniknąć niespójnych stanów w silniku keyword-matchingu (który nie wspiera warunkowej dostępności akcji wg flag). Kluczowe decyzje:

| Problem | Rozwiązanie |
|---------|-------------|
| Można było „przekupić bandytę, a potem z nim walczyć" (re-engagement) | Akcje starcia zawierają `transition` – po jednym działaniu opuszczasz scenę, więc nie da się ich łączyć |
| Bandyty nie dało się pokonać (walka dawała tylko −20 HP bez rozwiązania) | `fight_bandit` pokonuje bandytę (narracja zwycięstwa) i przenosi do s-03 z flagą `bandit_defeated` |
| Akcje nie-przechodzące nie kierowały gracza | `rest`/`talk_innkeeper` (s-01) oraz `assess_*` (s-02/s-03) zawierają narrację wskazującą właściwą drogę |
| Karczmarz nie ostrzegał o zagrożeniu | `talk_innkeeper` ostrzega o bandycie i podpowiada rolę listu królewskiego |
| Podwójne przekupstwo (bandyta + strażnik) przy jednej sakiewce | Narracja `bribe_bandit` ostrzega o utracie złota; przy bramie zawsze działa bezkosztowa dyplomacja |
| Wiele sprzecznych zakończeń w S-04 (scena bezwyjściowa, akcje nie przechodzą) | Po ustawieniu pierwszej flagi `ending_*` orchestrator blokuje dalsze wejście (`_scenarioEnded`) – pierwsze zakończenie jest ostateczne; syntezator wypowiada komunikat zamknięcia scenariusza |
| `GetAvailableExits()` zwracał `[]` po pierwszym przejściu (cache silnika trzymał tylko scenę startową) → COG nie mógł przechodzić przez FC | `GameStateEngine.InitializeAsync()` preładowuje wszystkie osiągalne sceny (BFS po `availableExits`), więc wyjścia są poprawne w każdej scenie |
| Gracz nie wiedział jak użyć listu przy bramie bez porady karczmarz | `diplomacy_guard` wymaga `innkeeper_warned=true`; brak flagi → `blockedNarrative` wyjaśniający, że Merryk z oberży podpowiedziałby jak go użyć |
| List przy królu nie miał mocy bez świadka | `reveal_letter` wymaga `guard_allied=true`; brak flagi → `blockedNarrative`; uzurpator odrzuca list jako sfałszowany |
| Negocjacje pokojowe bez żadnego atutu | `negotiate` wymaga `entered_via_combat=true`; brak flagi → `blockedNarrative`; uzurpator odrzuca rozmowy bez dowodu determinacji |
| Słowo kluczowe walki z królem nie było wykrywalne | Rozszerzono `triggerKeywords` dla `challenge_king` o polskie konjugacje: „wyzywam", „wyzwę", „walczę", „walczyć", „walczymy", „atakuję", „atakuj", „dobywam", „dobyj", „bój", „bitwa", „starcie" itp. |

**Flagi rozwiązania starć** (`bandit_defeated`, `bandit_bribed`, `bandit_evaded`, `entered_via_*`, `guard_allied`) oraz relacja `gate_guard_captain` budują kontekst, który `CognitiveAgent` może odczytać przez narzędzia READ (`CheckWorldFlag`, `GetNpcRelation`) i wpleść w narrację kolejnych scen – co zwiększa wartość badawczą węzła decyzyjnego.

**Akcje obserwacyjne** (`assess_bandit`, `assess_gate`) to jedyne nie-przechodzące akcje w scenach konfrontacji. Mają puste `consequence`, więc nie zmieniają stanu ani nie przenoszą gracza – pełnią rolę „rozejrzenia się" i kierowania ku właściwej decyzji.
