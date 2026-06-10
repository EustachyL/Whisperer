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

Flagi świata (`entered_via_bribe`, `entered_via_combat`, `entered_via_diplomacy`) umożliwiają Agentowi Kognitywnemu dostosowanie narracji w S-04 do wybranej ścieżki.

---

## Przewodnik przejścia scenariusza (Agent Deterministyczny)

Instrukcja dla badacza lub uczestnika pilotażu. Opisuje **co powiedzieć** na każdym etapie, jaki jest wynik i jak dojść do zakończenia. Dotyczy Agenta Deterministycznego (`DeterministicAgent`) – odpowiedzi są dosłownym `narrativeHint` z pliku JSON sceny.

### Ekwipunek startowy

Gracz zaczyna z trzema przedmiotami (inicjalizowane w `GameStateEngine.InitializeAsync()`):

| ID | Nazwa | Uwaga |
|----|-------|-------|
| `gold_coin_pouch` | Złota sakiewka (50 monet) | Potrzebna do przekupstwa bandyty lub strażnika |
| `iron_sword` | Żelazny miecz | Nie używany w konsekwencjach DSL, ale widoczny w ekwipunku |
| `royal_letter` | Pieczętowany list królewski | Klucz do ścieżki dyplomatycznej w S-03 |

---

### S-01 – Oberża Pod Krukiem

Scena wstępna, brak zagrożenia. Dostępne akcje:

| Co powiedzieć | Przykładowe słowa kluczowe | Wynik |
|---|---|---|
| Porozmawiaj z karczarzem | „rozmawiaj", „karczmarz", „zagadaj" | Narracja z ostrzeżeniem; flaga `innkeeper_warned=true` |
| Odpocznij | „odpoczywaj", „śpij", „poczekaj" | HP +10 |
| **Opuść oberżę** | „wyjdź", „opuść", „droga", „idź" | **→ Przejście do S-02** |

> Akcja `Odpocznij` to jedyna okazja na odzyskanie HP przed konfrontacją z bandytą. Rekomendowane na początku pilotażu.

---

### S-02 – Leśna Droga do Arenveil

Konfrontacja z bandytą. **Uwaga:** akcje wobec bandyty (walka/przekup/ucieczka) **nie wyzwalają przejścia do S-03**. Po każdej z nich należy osobno powiedzieć frazę z `Idź do bramy`.

| Co powiedzieć | Przykładowe słowa kluczowe | Wynik |
|---|---|---|
| Walcz z bandytą | „walcz", „miecz", „atakuj" | HP −20 (bez przejścia) |
| Przekup bandytę | „złoto", „daj", „sakiewka", „zapłać" | Traci `gold_coin_pouch` (bez przejścia) |
| Uciekaj | „uciekaj", „biegnij", „wymknij" | HP −5 (bez przejścia) |
| **Idź do bramy** | „dalej", „brama", „miasto", „kontynuuj" | **→ Przejście do S-03** |

> Jeśli gracz przekupił bandytę, traci sakiewkę. Wtedy w S-03 nie może użyć ścieżki `Przekup strażnika`.

---

### S-03 – Brama Arenveil (węzeł decyzyjny)

Trzy ścieżki do wyboru, każda generuje inne flagi i koszty. **Tak samo jak S-02**: wybrana akcja wobec strażnika **nie wyzwala automatycznego przejścia** – po niej należy osobno powiedzieć frazę z `Wejdź do miasta`.

| Co powiedzieć | Przykładowe słowa kluczowe | Wynik |
|---|---|---|
| Przekup strażnika | „przekup", „złoto", „monety", „zapłać" | Traci `gold_coin_pouch`; flaga `entered_via_bribe=true` |
| Walcz ze strażnikiem | „walcz", „miecz", „siłą", „atakuj" | HP −40; flaga `entered_via_combat=true` |
| Pokaż list królewski | „pokaż", „list", „królewski", „rozmawiaj" | Flagi `entered_via_diplomacy=true`, `guard_allied=true` |
| **Wejdź do miasta** | „wejdź", „miasto", „enter", „przez" | **→ Przejście do S-04** |

> Ścieżka dyplomatyczna (`Pokaż list królewski`) jest bezkosztowa i ustawia flagę `guard_allied`, którą Agent Kognitywny może wykorzystać w narracji S-04.

---

### S-04 – Sala Tronowa Arenveil (zakończenie)

Scena finalna, brak wyjść. Trzy równorzędne zakończenia – wszystkie kończą rozgrywkę.

| Co powiedzieć | Przykładowe słowa kluczowe | Zakończenie |
|---|---|---|
| Ujawnij list | „pokaż", „list", „ujawnij", „prawda" | Flaga `ending_diplomatic=true` |
| Wyzwij króla | „wyzwij", „walcz", „miecz", „pojedynek" | Flaga `ending_combat=true` |
| Negocjuj pokój | „negocjuj", „umowa", „rozmawiaj", „ugoda" | Flaga `ending_negotiated=true` |

---

### Optymalna ścieżka (zero utraty HP)

Sekwencja nie tracąca HP ani ekwipunku:

```
S-01: „karczmarz"  →  „odpoczywaj"  →  „wyjdź"
S-02: „dalej"  (pomiń bandytę)
S-03: „pokaż list"  →  „wejdź do miasta"
S-04: „ujawnij list"
```

Wynik końcowy: HP = 110 (100 bazowy + 10 z odpoczynku), pełny ekwipunek, zakończenie dyplomatyczne.

---

### Rekomendacje dla badacza

- **Przed blokiem z Agentem Deterministycznym** poinformuj uczestnika o schemacie dwukrokowym w S-02 i S-03 (akcja → przejście osobno). Na pozostałych agentach (Afektywnym, Kognitywnym) schemat jest identyczny.
- **Panel podpowiedzi** w UI wyświetla etykiety dostępnych akcji (`displayLabel` z JSON) jako zielone chipy. Pomaga uczestnikom, którzy nie pamiętają słów kluczowych.
- **Logowanie telemetrii** rejestruje `IntentActionId` w każdym wierszu TURN – po sesji można sprawdzić, które akcje gracz wykonał i w jakiej kolejności.
