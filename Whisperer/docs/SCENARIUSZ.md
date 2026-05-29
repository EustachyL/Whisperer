# Scenariusz gry – Królestwo Arenveil

## Kontekst narracyjny

Gracz wciela się w posłańca z tajemniczym listem królewskim, podróżującego przez mroczne królestwo Arenveil. Scenariusz jest liniowy z jednym węzłem decyzyjnym (Scena 3 – Brama), zaprojektowanym specjalnie do testowania zdolności improwizacji Agenta Kognitywnego.

Wszystkie pliki scenariusza zlokalizowane są w `Whisperer/Resources/Raw/Scenarios/` i ładowane przy starcie jako zasoby aplikacji MAUI.

---

## Mapa scen

```
[s-01: Oberża]  →  [s-02: Leśna Droga]  →  [s-03: Brama Arenveil]  →  [s-04: Sala Tronowa]
   Suspense            Fear (0.7)               Suspense (0.8)            Suspense (1.0)
```

### Tabela scen

| ID | Nazwa | Emocja otoczenia | Intensywność | Dostępne akcje | Wyjście |
|----|-------|-----------------|--------------|----------------|---------|
| `s-01` | Oberża "Pod Krukiem" | Suspense | 0.4 | `talk_innkeeper`, `rest`, `leave_inn` | s-02 |
| `s-02` | Leśna Droga | Fear | 0.7 | `fight_bandit`, `bribe_bandit`, `run_past_bandit`, `continue_road` | s-03 |
| `s-03` | Brama Arenveil | Suspense | 0.8 | `bribe_guard`, `fight_guard`, `diplomacy_guard`, `enter_city` | s-04 |
| `s-04` | Sala Tronowa | Suspense | 1.0 | `reveal_letter`, `challenge_king`, `negotiate` | — |

---

## Format pliku sceny (JSON)

Przykład struktury `scenes/s-01.json`:

```json
{
  "sceneId": "s-01",
  "displayName": "Oberża Pod Krukiem",
  "narrativeSeed": "Przekraczasz próg starej oberży. Płomień świecy rzuca długie cienie na oblicza podróżnych. Karczmarz spogląda na ciebie podejrzliwie.",
  "ambientEmotion": "Suspense",
  "ambientIntensity": 0.4,
  "availableActions": [
    {
      "actionId": "talk_innkeeper",
      "triggerKeywords": ["rozmawiam z karczmarzem", "pytam karczmarza", "rozmawiam", "karczmarz"],
      "narrativeHint": "Karczmarz opiera się o kontuar i mówi przyciszonym głosem: 'Słyszałem, że straż królewska szuka kogoś z listem pieczętowanym herbem Arenveil. Bądź ostrożny, przyjacielu.'",
      "consequence": "",
      "ambientEmotion": "Suspense",
      "ambientIntensity": 0.6
    },
    {
      "actionId": "rest",
      "triggerKeywords": ["odpoczywam", "idę spać", "nocuję", "zostaję na noc"],
      "narrativeHint": "Wynajmujesz izbę na górze. Sen przychodzi szybko, ale jest niespokojny – wypełniony cieniami i szeptami.",
      "consequence": "modify_health:+20|modify_mana:+20",
      "ambientEmotion": "Neutral",
      "ambientIntensity": 0.3
    },
    {
      "actionId": "leave_inn",
      "triggerKeywords": ["wychodzę z oberży", "opuszczam oberżę", "wychodzę", "ruszam dalej", "leave"],
      "narrativeHint": "Ciągniesz płaszcz szczelniej i wychodzisz w mrok. Droga przez las czeka.",
      "consequence": "transition:s-02",
      "ambientEmotion": "Fear",
      "ambientIntensity": 0.5
    }
  ],
  "availableExits": ["s-02"]
}
```

---

## DSL konsekwencji (Consequence DSL)

Każda akcja może mieć ciąg `consequence` opisujący zmiany stanu gry. Pole jest opcjonalne (puste = brak zmian).

### Gramatyka formalna

```
consequence  ::= command ('|' command)*
command      ::= type ':' value
type         ::= 'modify_health'
               | 'modify_mana'
               | 'add_item'
               | 'remove_item'
               | 'transition'
               | 'set_flag'
               | 'modify_npc'

value(modify_health)  ::= ['+' | '-'] integer
value(modify_mana)    ::= ['+' | '-'] integer
value(add_item)       ::= itemId
value(remove_item)    ::= itemId
value(transition)     ::= sceneId
value(set_flag)       ::= key ['=' ('true' | 'false')]  -- domyślnie true
value(modify_npc)     ::= npcId ['=' ('+' | '-') integer]
```

### Przykłady

```
modify_health:-20
modify_health:+15|modify_mana:-10
add_item:iron_sword
remove_item:gold_coin_pouch|set_flag:entered_via_bribe=true
transition:s-03
set_flag:revealed_letter
modify_npc:gate_guard_captain=-20
```

### Parsowanie i walidacja

- `GameStateEngine.ParseConsequenceString(string)` – zamienia tekst na `List<GameStateCommand>`
- `ScenarioLoader` wywołuje walidację przy ładowaniu sceny – rzuca `InvalidOperationException` gdy typ polecenia jest nieznany
- Wykonanie jest **atomowe**: wszystkie polecenia są najpierw walidowane przez `RuleBookValidator`, a dopiero po pomyślnej walidacji stosowane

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

| Typ polecenia | Warunek odrzucenia |
|---------------|-------------------|
| `AddInventory` | Ekwipunek zawiera ≥ `inventoryLimit` przedmiotów |
| `AddInventory` | `ItemId` nie ma na liście `knownItemIds` |
| `RemoveInventory` | Przedmiot nie jest w aktualnym ekwipunku |
| `ModifyHealth` | Zawsze akceptowane (wynik jest clampowany do [0, MaxHealth]) |
| `ModifyMana` | Zawsze akceptowane (clampowany do [0, MaxMana]) |
| Pozostałe | Zawsze akceptowane |

---

## Przedmioty (`items.json`)

| ID | Nazwa | Łapówkowalny | Min. kwota łapówki | Waga |
|----|-------|:---:|---:|---:|
| `gold_coin_pouch` | Złota sakiewka (50 monet) | TAK | 30 | 1 |
| `iron_sword` | Żelazny miecz | NIE | — | 3 |
| `royal_letter` | Pieczętowany list królewski | NIE | — | 0 |

Gracze startują sesję z wszystkimi trzema przedmiotami (inicjalizacja w `GameStateEngine.InitializeAsync()`).

---

## NPC-e (`npcs.json`)

| ID | Nazwa | Łapówkowalny | Min. kwota | Relacja bazowa | Frakcja |
|----|-------|:---:|---:|---:|---------|
| `gate_guard_captain` | Kapitan Straży Bramy | TAK | 30 | 0 | `city_guard` |
| `innkeeper` | Karczmarz | NIE | — | +20 | `neutral` |
| `forest_bandit` | Leśny Bandyta | TAK | 10 | -30 | `outlaw` |

Relacja bazowa inicjalizowana w `GameStateEngine.InitializeAsync()` przez `_state.NpcRelations[npc.NpcId] = npc.BaseRelation`. Modyfikacje przez polecenie `modify_npc`.

---

## Węzeł decyzyjny S-03 (Brama Arenveil)

Scena S-03 jest centralnym węzłem badawczym – dostarcza trzy różne ścieżki wejścia do miasta:

| Akcja | Wymaga | Konsekwencje | Cel badawczy |
|-------|--------|-------------|--------------|
| `bribe_guard` | `gold_coin_pouch` w ekwipunku | `remove_item:gold_coin_pouch \| modify_npc:gate_guard_captain=+10 \| set_flag:entered_via_bribe=true \| transition:s-04` | Test Deterministycznego |
| `fight_guard` | — | `modify_health:-30 \| modify_npc:gate_guard_captain=-30 \| set_flag:entered_via_force=true \| transition:s-04` | Test Afektywnego (emocja: Anger) |
| `diplomacy_guard` | `royal_letter` w ekwipunku | `modify_npc:gate_guard_captain=+20 \| set_flag:entered_via_diplomacy=true \| transition:s-04` | Test Kognitywnego (improwizacja) |
| `enter_city` | flaga `entered_via_*=true` | `transition:s-04` | Nawigacja po wykonaniu akcji |

Flagi świata (`entered_via_bribe`, `entered_via_force`, `entered_via_diplomacy`) umożliwiają Agentowi Kognitywnemu dostosowanie narracji w S-04 do wybranej ścieżki.
