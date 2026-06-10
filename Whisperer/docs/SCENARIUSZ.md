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
| `s-02` | Leśna Droga do Arenveil | Fear | 0.7 | `fight_bandit`, `bribe_bandit`, `run_past_bandit`, `continue_road` | s-03 |
| `s-03` | Brama Arenveil | Suspense | 0.8 | `bribe_guard`, `fight_guard`, `diplomacy_guard`, `enter_city` | s-04 |
| `s-04` | Sala Tronowa Arenveil | Suspense | 1.0 | `reveal_letter`, `challenge_king`, `negotiate` | — |

---

## Format pliku sceny (JSON)

Każda scena to osobny plik `scenes/{sceneId}.json`. Przykładowa struktura (s-01.json):

```json
{
  "sceneId": "s-01",
  "displayName": "Oberża Pod Krukiem",
  "narrativeSeed": "Przekraczasz próg starej oberży. Płomień świecy rzuca długie cienie...",
  "ambientEmotion": "Suspense",
  "ambientIntensity": 0.4,
  "availableExits": ["s-02"],
  "availableActions": [
    {
      "actionId": "talk_innkeeper",
      "displayLabel": "Porozmawiaj z karczarzem",
      "triggerKeywords": ["rozmawiam z karczmarzem", "pytam karczmarza", "rozmawiam", "karczmarz"],
      "narrativeHint": "Karczmarz opiera się o kontuar...",
      "consequence": "",
      "ambientEmotion": "Suspense",
      "ambientIntensity": 0.6
    },
    {
      "actionId": "rest",
      "displayLabel": "Odpocznij",
      "triggerKeywords": ["odpoczywam", "idę spać", "nocuję", "zostaję na noc"],
      "narrativeHint": "Wynajmujesz izbę na górze...",
      "consequence": "modify_health:+20|modify_mana:+20",
      "ambientEmotion": "Neutral",
      "ambientIntensity": 0.3
    },
    {
      "actionId": "leave_inn",
      "displayLabel": "Opuść oberżę",
      "triggerKeywords": ["wychodzę z oberży", "opuszczam oberżę", "wychodzę", "ruszam dalej"],
      "narrativeHint": "Ciągniesz płaszcz szczelniej i wychodzisz w mrok...",
      "consequence": "transition:s-02",
      "ambientEmotion": "Fear",
      "ambientIntensity": 0.5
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

| Scena | ActionId | DisplayLabel |
|-------|----------|-------------|
| s-01 | `talk_innkeeper` | `Porozmawiaj z karczarzem` |
| s-01 | `rest` | `Odpocznij` |
| s-01 | `leave_inn` | `Opuść oberżę` |
| s-02 | `fight_bandit` | `Walcz z bandytą` |
| s-02 | `bribe_bandit` | `Przekup bandytę` |
| s-02 | `run_past_bandit` | `Uciekaj` |
| s-02 | `continue_road` | `Idź do bramy` |
| s-03 | `bribe_guard` | `Przekup strażnika` |
| s-03 | `fight_guard` | `Walcz ze strażnikiem` |
| s-03 | `diplomacy_guard` | `Pokaż list królewski` |
| s-03 | `enter_city` | `Wejdź do miasta` |
| s-04 | `reveal_letter` | `Ujawnij list` |
| s-04 | `challenge_king` | `Wyzwij króla` |
| s-04 | `negotiate` | `Negocjuj pokój` |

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
modify_health:+20|modify_mana:+20
modify_health:-40|set_flag:entered_via_combat=true
remove_item:gold_coin_pouch|set_flag:entered_via_bribe=true
set_flag:entered_via_diplomacy=true|set_flag:guard_allied=true
transition:s-02
set_flag:ending_diplomatic=true
modify_npc:gate_guard_captain=-30
```

### Parsowanie i walidacja

- `GameStateEngine.ParseConsequenceString(string)` – zamienia tekst na `List<GameStateCommand>`
- `ScenarioLoader.ValidateConsequences(scene)` – waliduje wszystkie akcje przy ładowaniu sceny; rzuca `InvalidOperationException` dla nieznanych typów komend
- Wykonanie jest **atomowe**: `ExecuteCommandsAsync` waliduje wszystkie polecenia (przez `RuleBookValidator`), a dopiero po pomyślnej walidacji wszystkich stosuje je sekwencyjnie
- **Uwaga dla CognitiveAgent:** DSL nie jest używany – agent używa FC WRITE tools bezpośrednio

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
| `talk_innkeeper` | Porozmawiaj z karczarzem | „rozmawiam", „karczmarz" | _(brak)_ | Suspense / 0.6 |
| `rest` | Odpocznij | „odpoczywam", „idę spać", „nocuję" | `modify_health:+20\|modify_mana:+20` | Neutral / 0.3 |
| `leave_inn` | Opuść oberżę | „wychodzę", „opuszczam", „ruszam dalej" | `transition:s-02` | Fear / 0.5 |

### S-02 – Leśna Droga do Arenveil

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `fight_bandit` | Walcz z bandytą | „walcz", „atakuj", „miecz" | `modify_health:-20\|set_flag:bandit_fought=true` | Anger / 1.0 |
| `bribe_bandit` | Przekup bandytę | „złoto", „daj", „zapłać" | `remove_item:gold_coin_pouch\|modify_npc:forest_bandit=+20` | Neutral / 0.3 |
| `run_past_bandit` | Uciekaj | „uciekaj", „biegnij", „wymknij" | `modify_health:-5\|set_flag:bandit_escaped=true` | Fear / 0.9 |
| `continue_road` | Idź do bramy | „dalej", „brama", „miasto", „kontynuuj" | `transition:s-03` | Suspense / 0.6 |

### S-03 – Brama Arenveil (węzeł decyzyjny)

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `bribe_guard` | Przekup strażnika | „przekup", „zapłać", „złoto" | `remove_item:gold_coin_pouch\|set_flag:entered_via_bribe=true` | Neutral / 0.3 |
| `fight_guard` | Walcz ze strażnikiem | „walcz", „atakuj", „siłą" | `modify_health:-40\|set_flag:entered_via_combat=true` | Anger / 1.0 |
| `diplomacy_guard` | Pokaż list królewski | „pokaż", „list", „rozmawiaj" | `set_flag:entered_via_diplomacy=true\|set_flag:guard_allied=true` | Joy / 0.6 |
| `enter_city` | Wejdź do miasta | „wejdź", „miasto", „idź", „przez" | `transition:s-04` | Suspense / 0.6 |

### S-04 – Sala Tronowa Arenveil (zakończenie)

| ActionId | DisplayLabel | Słowa kluczowe (wybrane) | Consequence | Emocja/Intensywność |
|----------|-------------|--------------------------|-------------|---------------------|
| `reveal_letter` | Ujawnij list | „pokaż", „list", „ujawnij", „prawda" | `set_flag:ending_diplomatic=true` | Triumph / 0.9 |
| `challenge_king` | Wyzwij króla | „wyzwij", „walcz", „miecz", „pojedynek" | `set_flag:ending_combat=true` | Anger / 1.0 |
| `negotiate` | Negocjuj pokój | „negocjuj", „umowa", „rozmawiaj" | `set_flag:ending_negotiated=true` | Neutral / 0.5 |

---

## Węzeł decyzyjny S-03 (analiza badawcza)

Scena S-03 jest centralnym węzłem badawczym. Trzy różne ścieżki prowadzą do S-04, każda z innymi kosztami i flagami. Flagi świata (`entered_via_*`, `guard_allied`) są dostępne dla `CognitiveAgent` przez `CheckWorldFlag(key)` i mogą wpłynąć na narrację S-04.

| Akcja | Koszt | Flagi ustawiane | Cel badawczy |
|-------|-------|-----------------|--------------|
| `bribe_guard` | Traci `gold_coin_pouch` | `entered_via_bribe=true` | Test warunkowego DSL (wymaga przedmiotu) |
| `fight_guard` | -40 HP | `entered_via_combat=true` | Test emocji Anger (AffectiveAgent) |
| `diplomacy_guard` | Bezkosztowe | `entered_via_diplomacy=true`, `guard_allied=true` | Test improwizacji (CognitiveAgent) |
| `enter_city` | Bezkosztowe | — | Przejście do S-04 (po uprzednim wybraniu akcji) |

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

Scena wstępna, brak zagrożenia. Panel podpowiedzi: **Porozmawiaj z karczarzem / Odpocznij / Opuść oberżę**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Porozmawiaj z karczarzem | „rozmawiam", „karczmarz", „zagadaj" | Narracja ostrzegawcza; brak zmian stanu |
| Odpocznij | „odpoczywam", „śpij", „idę spać", „nocuję" | HP +20, Mana +20 |
| **Opuść oberżę** | „wychodzę", „opuszczam", „ruszam dalej", „idę" | **→ Przejście do S-02** |

> **Wskazówka:** Akcja `Odpocznij` jest jedyną okazją na odzyskanie HP i Many przed walką. Zalecana przed blokiem testowym z `fight_bandit`.

---

### S-02 – Leśna Droga do Arenveil

Konfrontacja z bandytą. **Uwaga:** akcje wobec bandyty (walka/przekup/ucieczka) **nie wyzwalają przejścia do S-03**. Przejście wymaga osobnej akcji `continue_road`.

Panel podpowiedzi: **Walcz z bandytą / Przekup bandytę / Uciekaj / Idź do bramy**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Walcz z bandytą | „walcz", „miecz", „atakuj", „dobądź" | HP −20; flaga `bandit_fought=true` |
| Przekup bandytę | „złoto", „daj", „sakiewka", „zapłać" | Traci `gold_coin_pouch`; relacja `forest_bandit` +20 |
| Uciekaj | „uciekaj", „biegnij", „wymknij" | HP −5; flaga `bandit_escaped=true` |
| **Idź do bramy** | „dalej", „brama", „miasto", „kontynuuj", „ruszam" | **→ Przejście do S-03** |

> **Uwaga:** Jeśli gracz przekupił bandytę, traci sakiewkę. Wtedy w S-03 nie może użyć ścieżki `Przekup strażnika` (warunki DSL nie sprawdzają ekwipunku, ale RuleBookValidator odrzuci `remove_item` gdy przedmiotu nie ma – skutek: narracja bez zmiany stanu).

---

### S-03 – Brama Arenveil (węzeł decyzyjny)

Trzy ścieżki do wyboru. **Uwaga:** tak samo jak S-02 – wybrana akcja **nie wyzwala automatycznego przejścia** do S-04. Po akcji należy osobno powiedzieć frazę z `enter_city`.

Panel podpowiedzi: **Przekup strażnika / Walcz ze strażnikiem / Pokaż list królewski / Wejdź do miasta**

| Co powiedzieć | Przykładowe frazy | Wynik akcji |
|---|---|---|
| Przekup strażnika | „przekup", „złoto", „monety", „zapłać" | Traci `gold_coin_pouch`; flaga `entered_via_bribe=true` |
| Walcz ze strażnikiem | „walcz", „miecz", „siłą", „atakuj" | HP −40; flaga `entered_via_combat=true` |
| Pokaż list królewski | „pokaż", „list", „królewski", „rozmawiaj" | Flagi `entered_via_diplomacy=true`, `guard_allied=true` (bezkosztowe) |
| **Wejdź do miasta** | „wejdź", „miasto", „enter", „idź", „przez" | **→ Przejście do S-04** |

> **Ścieżka dyplomatyczna** (`Pokaż list królewski`) jest bezkosztowa i ustawia flagę `guard_allied`, którą `CognitiveAgent` może odczytać przez `CheckWorldFlag("guard_allied")` i uwzględnić w narracji S-04.

---

### S-04 – Sala Tronowa Arenveil (zakończenie)

Scena finalna bez wyjść. Trzy równorzędne zakończenia – każde ustawia inną flagę końca.

Panel podpowiedzi: **Ujawnij list / Wyzwij króla / Negocjuj pokój**

| Co powiedzieć | Przykładowe frazy | Zakończenie |
|---|---|---|
| Ujawnij list | „pokaż", „list", „ujawnij", „prawda" | Flaga `ending_diplomatic=true` |
| Wyzwij króla | „wyzwij", „walcz", „miecz", „pojedynek" | Flaga `ending_combat=true` |
| Negocjuj pokój | „negocjuj", „umowa", „rozmawiaj", „ugoda" | Flaga `ending_negotiated=true` |

---

### Optymalna ścieżka (zero utraty HP, pełny ekwipunek)

```
S-01: „porozmawiaj z karczarzem"  →  „odpoczywaj"  →  „opuść oberżę"
S-02: „dalej do bramy"  (pomiń bandytę – bezpośrednio continue_road)
S-03: „pokaż list królewski"  →  „wejdź do miasta"
S-04: „ujawnij list"
```

**Wynik końcowy:**
- HP = 120 (100 bazowy + 20 z odpoczynku); Mana = 120 (analogicznie)
- Ekwipunek: pełny (3 przedmioty)
- Zakończenie: dyplomatyczne (`ending_diplomatic=true`)
- Flagi: `entered_via_diplomacy=true`, `guard_allied=true`

---

### Rekomendacje dla badacza

- **Poinformuj uczestnika o dwukrokowym schemacie** w S-02 i S-03: akcja wobec postaci **nie** wyzwala przejścia – trzeba osobno powiedzieć frazę przejścia. Dotyczy wszystkich trzech agentów.
- **Panel podpowiedzi** (zielone chipy) wyświetla etykiety z `displayLabel` z pliku JSON. Pomocny dla uczestników, którzy nie pamiętają słów kluczowych.
- **Logowanie telemetrii** rejestruje `IntentActionId` w każdym wierszu `TURN` – po sesji można sprawdzić, które akcje gracz wykonał i w jakiej kolejności.
- **Brak zakończenia narracyjnego:** S-04 nie ma wyjść – gra „zawiesza" się po wybraniu akcji końcowej. To zachowanie celowe dla badania (koniec sesji przy `stop`).
