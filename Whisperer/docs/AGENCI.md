# Agenci AI – opis i porównanie

## Wspólny interfejs `IAgentBrain`

Wszystkie trzy warianty agentów implementują jeden interfejs:

```csharp
public interface IAgentBrain
{
    string AgentId { get; }
    Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default);
}
```

**Uzasadnienie projektowe:** Wymienność agentów bez restartu sesji (wymaganie FR-08). `AgentSwitcher` przechowuje słownik `agentId → IAgentBrain` i udostępnia właściwość `ActiveAgentId`, którą UI może zmienić w dowolnym momencie sesji bez żadnej reinitialization.

---

## Modele wejścia/wyjścia

### AgentObservation (wejście)

```csharp
record AgentObservation(
    string SessionId,            // 8-znakowy hex, identyczny przez całą sesję
    int TurnId,                  // numer tury (rośnie monotonicznie)
    string TranscriptionText,    // tekst z Whisper (po przejściu przez Safety)
    IntentResult Intent,         // ActionId + Confidence + IsUnknown
    GameState CurrentState,      // niemutowalny snapshot stanu gry
    DateTimeOffset T2            // czas zakończenia transkrypcji
);
```

`IntentResult.IsUnknown` = true gdy żadne słowo kluczowe nie pasowało do sceny. `IntentResult.ActionId` = identyfikator dopasowanej akcji lub `""` gdy unknown.

### AgentAction (wyjście)

```csharp
record AgentAction(
    string NarrativeText,                          // tekst do odczytania przez TTS
    EmotionTag Emotion,                            // parametry głosu ElevenLabs
    float EmotionIntensity,                        // 0.0–1.0; mnożnik dla parametru style
    IReadOnlyList<GameStateCommand> StateCommands  // polecenia do zastosowania przez silnik gry
);
```

**Różnica kluczowa:** DET/AFF zwracają wypełnioną listę `StateCommands` (sparsowane z DSL). COG zawsze zwraca `Array.Empty<GameStateCommand>()` – zmiany stanu zostały już zastosowane przez FC WRITE tools.

**Pole `ResolvedActionId`** (opcjonalne, domyślnie `null`): agent może ustawić rozpoznaną przez siebie intencję, gdy wykroczył poza dosłowne dopasowanie słów kluczowych (np. fuzzy resolver `CognitiveAgent`). `OodaOrchestrator` preferuje tę wartość przy logowaniu `IntentActionId` / `IsUnknownIntent`, dzięki czemu metryki badawcze (np. Unknown Intent Rate) odzwierciedlają to, co agent faktycznie rozpoznał.

---

## Tabela porównawcza agentów

| Cecha | Deterministyczny | Afektywny | Kognitywny |
|-------|-----------------|-----------|------------|
| `AgentId` | `"deterministic"` | `"affective"` | `"cognitive"` |
| Wywołania LLM / turę | **0** | **2** | **1+** (maks. 3 rundy FC) |
| Modele LLM | — | GPT-4o-mini + GPT-4o | GPT-4o |
| Latencja TTFT (typowa) | **< 50 ms** | 2–5 s | 3–8 s |
| Rozpoznanie intencji | Tylko dosłowne słowa kluczowe | Tylko dosłowne słowa kluczowe | Słowa kluczowe **+ fuzzy LLM** (gdy brak trafienia) |
| Improwizacja (unknown intent) | NIE → FallbackHandler | NIE → FallbackHandler | **TAK → LLM improwizuje** |
| Zmiany stanu gry | DSL ze skryptu JSON | DSL ze skryptu JSON | **FC WRITE tools** bezpośrednio |
| `StateCommands` w wyniku | Wypełnione | Wypełnione | **Zawsze puste** |
| Modulacja emocji TTS | **Brak – zawsze Neutral** | **Wykryta z transkrypcji** | Stała z JSON sceny/akcji |
| TTS syntezator | **`BuiltInSynthesizer`** (wbudowany OS, zero sieci) | `ElevenLabsSynthesizer` | `ElevenLabsSynthesizer` |
| Narracja | Dosłowna z `NarrativeHint` | Przepisana przez GPT-4o | Generowana przez GPT-4o |
| Kernel Semantic Kernel | — | — | **Per tura** (nowy `Kernel` per `ProcessObservation`) |
| Rola badawcza | Linia bazowa latencji | Test modulacji emocjonalnej | Test zdolności improwizacji |

---

## 1. DeterministicAgent (`Agents/DeterministicAgent.cs`)

### Opis

Agent zerowego opóźnienia. Nie korzysta z żadnego modelu językowego. Służy jako **linia bazowa latencji** – pozwala zmierzyć minimalny czas pętli OODA bez LLM. T3 rejestrowany praktycznie natychmiast po wywołaniu.

### Algorytm

```
ProcessObservation(obs):
  jeśli obs.Intent.IsUnknown:
    zwróć FallbackHandler.GetUnknownIntentFallback(currentScene)

  sceneAction = scene.AvailableActions
                     .FirstOrDefault(a => a.ActionId == obs.Intent.ActionId)

  jeśli sceneAction is null:
    zwróć FallbackHandler.GetUnknownIntentFallback(currentScene)

  commands = GameStateEngine.ParseConsequenceString(sceneAction.Consequence)
  // Parsuje pipe-delimited DSL, np. "modify_health:-20|set_flag:innkeeper_warned=true"

  zwróć AgentAction(
    NarrativeText = sceneAction.NarrativeHint,   // dosłowny tekst z JSON
    Emotion       = EmotionTag.Neutral,          // BEZ cechowania emocjonalnego
    Intensity     = 0f,
    Commands      = commands
  )
```

### Cechy

- Narracja = dosłownie `NarrativeHint` ze słownika scenariusza (bez żadnej modyfikacji)
- **Emocja TTS = zawsze `Neutral` (intensywność 0)** – agent deterministyczny **nie cechuje wypowiedzi emocjonalnie**. Głos odczytuje narrację neutralnie; modulacja emocji to domena AffectiveAgent i CognitiveAgent. Dotyczy także ścieżek fallbacku (neutralizowane przez `Neutralize(...)`).
- **TTS = `BuiltInSynthesizer`** – używa wbudowanego silnika OS (`TextToSpeech.Default.SpeakAsync`). Zero połączeń sieciowych; polskie locale (`pl-*`) wybierane przy pierwszym wywołaniu i cachowane. T4 ≈ T5 ≈ moment wywołania (brak bufora streamingowego).
- **Logika warunkowa:** po znalezieniu akcji agent sprawdza `action.IsAvailableFor(worldFlags)`. Jeśli akcja jest zablokowana (wymagane flagi nie są ustawione), zamiast `NarrativeHint` zwracany jest `BlockedNarrative` (lub fallback), a `StateCommands` parsowane z `BlockedConsequence` (zwykle puste). Dzięki temu np. `diplomacy_guard` wymaga wcześniejszej rozmowy z karczmarze (`innkeeper_warned=true`).
- Fallback dla nieznanych intencji: `FallbackHandler.GetUnknownIntentFallback(scene)`, następnie zneutralizowany do `Neutral`/0
- Konstruktor: `(IScenarioLoader loader, FallbackHandler fallback)`

---

## 2. AffectiveAgent (`Agents/AffectiveAgent.cs`)

### Opis

Agent emocjonalny. Wykrywa emocję w wypowiedzi gracza i przepisuje narrację, dostosowując jej styl. Cel badawczy: sprawdzenie, czy modulacja emocjonalna TTS poprawia subiektywną ocenę jakości (MOS) i zaangażowanie (UEQ Hedoniczny).

### Algorytm

```
ProcessObservation(obs):
  jeśli obs.Intent.IsUnknown:
    zwróć FallbackHandler.GetUnknownIntentFallback(currentScene)

  sceneAction = lookup akcji wg ActionId
  commands    = ParseConsequenceString(sceneAction.Consequence)

  // Sprawdzenie warunków: jeśli akcja wymaga flag, których nie ma w stanie świata,
  // zwróć BlockedNarrative bez wywołania LLM (brak kosztu, minimalna latencja)
  jeśli !sceneAction.IsAvailableFor(worldFlags):
    blockedText = sceneAction.BlockedNarrative ?? fallback
    blockedCmds = ParseConsequenceString(sceneAction.BlockedConsequence)  // zwykle puste
    zwróć AgentAction(blockedText, Neutral, 0.3, blockedCmds)

  // LLM #1: Klasyfikacja emocji (GPT-4o-mini)
  sentimentJson = await POST /v1/chat/completions {
    model: "gpt-4o-mini",
    messages: [system: klasyfikuj emocję, user: transcriptionText],
    max_tokens: 60,
    response_format: "json_object"
  }
  (detectedEmotion, intensity) = parse(sentimentJson) ?? (Neutral, 0.5)

  // LLM #2: Przepisanie narracji (GPT-4o)
  rewritten = await POST /v1/chat/completions {
    model: "gpt-4o",
    messages: [system: przepisz w stylu emocji, user: sceneAction.NarrativeHint],
    max_tokens: originalWordCount × 5
  }

  zwróć AgentAction(rewritten, detectedEmotion, intensity, commands)
```

### Prompt analizy emocji (LLM #1, GPT-4o-mini)

```
System:
Klasyfikuj dominującą emocję narracyjną w wypowiedzi gracza w grze RPG.
Kontekst sceny: {ambientEmotion}
Odpowiedz WYŁĄCZNIE obiektem JSON: { "emotion": "<kategoria>", "intensity": <0.0-1.0> }
Dozwolone kategorie: Fear, Triumph, Sadness, Suspense, Anger, Joy, Neutral

User: "{transcriptionText}"
```

- Model: `gpt-4o-mini`; Max tokens: 60; Temperature: domyślna
- Fallback przy błędzie parsowania JSON: `(Neutral, 0.5)`

### Prompt przepisania narracji (LLM #2, GPT-4o)

```
System:
Jesteś narracyjnym stylistą gry fabularnej (dark fantasy, j. polski).
Przepisz poniższą narrację tak, aby oddawała emocję: {emotion} z intensywnością {intensity:.1f}.
Zasady:
- Nie zmieniaj faktów ani lokacji
- Nie wprowadzaj nowych postaci
- Maksymalna długość: {originalWordCount × 1.5} słów
- Tylko narracja (bez komentarzy meta)

User: "Narracja oryginalna: {sceneAction.NarrativeHint}"
```

- Model: `gpt-4o`; Max tokens: `originalWordCount × 5`
- HTTP: `IHttpClientFactory.CreateClient("openai")` – dedykowany klient DI

### Mapowanie EmotionTag → parametry ElevenLabs

| EmotionTag | stability | similarity_boost | style (× intensity) |
|------------|-----------|-----------------|---------------------|
| Neutral    | 0.75 | 0.75 | 0.0 × i |
| Fear       | 0.30 | 0.85 | 0.8 × i |
| Anger      | 0.20 | 0.90 | 1.0 × i |
| Sadness    | 0.65 | 0.70 | 0.6 × i |
| Suspense   | 0.40 | 0.85 | 0.7 × i |
| Joy        | 0.55 | 0.80 | 0.5 × i |
| Triumph    | 0.25 | 0.85 | 0.9 × i |

Parametr `style` jest mnożony przez `EmotionIntensity` (0–1) przed wysłaniem do ElevenLabs. Wyższy `style` = bardziej wyraziste emocje; niższy `stability` = bardziej dynamiczny głos.

### Konstruktor

`AffectiveAgent(IScenarioLoader loader, FallbackHandler fallback, IHttpClientFactory httpClientFactory)`

---

## 3. CognitiveAgent (`Agents/CognitiveAgent.cs`)

### Opis

Agent kognitywny oparty na modelu BDI (Beliefs–Desires–Intentions) z podejściem ReAct (Reason + Act). Korzysta z GPT-4o z Function Calling – LLM może wielokrotnie wywoływać narzędzia READ (odczyt stanu) i WRITE (modyfikacja stanu) przed wygenerowaniem narracji. Jedyny agent zdolny do **improwizacji** dla nieznanych intencji oraz do **rozpoznawania intencji bez dosłownych słów kluczowych** (fuzzy resolver).

### Różnica od DET/AFF

| Aspekt | DET/AFF | COG |
|--------|---------|-----|
| Rozpoznanie intencji | Tylko dosłowne słowa kluczowe (`KeywordMatcher`) | Słowa kluczowe **+ fuzzy LLM** przy braku trafienia |
| Zmiany stanu | Przez `StateCommands` → `OodaOrchestrator` → `engine.ExecuteCommandsAsync` | FC WRITE tools → `engine.ExecuteCommandAsync` bezpośrednio |
| `StateCommands` | Wypełnione z DSL | **Zawsze `Array.Empty()`** |
| Nieznana intencja | FallbackHandler | LLM improwizuje w granicach świata |
| Kernel | — | **Per-turn** (nowy `Kernel` per `ProcessObservation`) |

### Fuzzy intent resolution (rozpoznanie bez słów kluczowych)

`KeywordMatcher` (faza Orient) dopasowuje tylko **dosłowne** n-gramy. Gdy gracz powie parafrazę spoza listy słów kluczowych (np. „pogadaj z karczmarzem" zamiast „rozmawiaj"), matcher zwraca `IsUnknown`. Tylko w takim przypadku `CognitiveAgent` uruchamia lekki resolver LLM:

```
ResolveFuzzyIntentAsync(transcription, scene):
  jeśli brak transkrypcji lub brak akcji → null
  menu = lista "actionId: displayLabel" wszystkich akcji sceny
  odpowiedź = POST /v1/chat/completions {
    model: "gpt-4o-mini",
    temperature: 0,
    response_format: json_object,
    max_tokens: 30,
    system: "dopasuj do JEDNEJ akcji TYLKO gdy wyraźnie zbieżne, inaczej none",
    user: transcription
  }
  { actionId, confidence } = parse(odpowiedź)
  jeśli actionId == "none" lub confidence < FuzzyIntentThreshold (0.6) → null
  zwróć scene.AvailableActions[actionId]
```

**Logika warunkowa (condition gate):** po fuzzy resolverze, jeśli `sceneAction` jest nie-null, agent sprawdza `sceneAction.IsAvailableFor(worldFlags)`. Jeśli akcja jest zablokowana – `sceneAction` jest zerowana i `resolvedActionId` czyszczone. LLM nie dostaje sugerowanej akcji ani jej konsekwencji, więc improwizuje w granicach świata. Kontekst flag światowych jest już zawarty w bloku BELIEFS promptu systemowego, więc LLM wie o aktualnym stanie i może opisać, dlaczego gracz napotyka przeszkodę.

**Charakterystyka wydajnościowa** (zaprojektowana pod częste użycie):

| Aspekt | Wartość | Po co |
|--------|---------|-------|
| Model | `gpt-4o-mini` | Tani i szybki (~200–400 ms) |
| `temperature` | 0 | Deterministyczna klasyfikacja |
| `response_format` | `json_object` | Niezawodne parsowanie, bez markdown |
| `max_tokens` | 30 | Minimalna odpowiedź `{actionId, confidence}` |
| Prompt | `actionId: displayLabel` | Zwięzłe menu = mało tokenów |
| Kiedy uruchamiany | **tylko przy braku trafienia słów kluczowych** | Dosłowne dopasowania są bezkosztowe (0 LLM) |

**Próg `FuzzyIntentThreshold = 0.6`:** poniżej tej pewności wypowiedź jest traktowana jak nieznana (agent improwizuje). Zapobiega to wciskaniu każdej luźnej wypowiedzi w „najbliższą" akcję. Każde niepowodzenie (HTTP / parsowanie) także zwraca `null` → improwizacja.

Gdy resolver zwróci akcję, jej `ActionId` trafia do `AgentAction.ResolvedActionId` – dzięki czemu `OodaOrchestrator` zaloguje w telemetrii poprawne `IntentActionId` z `IsUnknownIntent = false` (istotne dla metryki Unknown Intent Rate, hipoteza H4).

### Tworzenie Kernel per tura

```csharp
// CognitiveAgent.BuildKernel(sessionId, turnId):
var builder = Kernel.CreateBuilder();
builder.AddOpenAIChatCompletion("gpt-4o", AppConfiguration.OpenAiApiKey);
var kernel = builder.Build();
kernel.Plugins.AddFromObject(
    new GameEnginePlugin(_engine, _telemetry, sessionId, turnId),
    "GameEngine");
return kernel;
```

Tworzenie `Kernel` jest lekkie (bez wywołań sieciowych). `GameEnginePlugin` ma wstrzyknięty `turnId` bieżącej tury, co zapewnia poprawne logowanie naruszeń w telemetrii.

### Prompt systemowy (4 bloki, budowany per tura)

```
[ROLA – stały, ~100 tokenów]
Jesteś Mistrzem Gry w świecie dark fantasy Królestwo Arenveil.
Jesteś INTERPRETATOREM – działasz wyłącznie w ramach dostarczonego kontekstu.
Odpowiadaj ZAWSZE po polsku. Narracja: 40-80 słów, klimat dark fantasy.

[RULEBOOK – stały, ~100 tokenów]
- Zdrowie gracza: zakres [0, 100]; Mana: [0, 100]
- Pojemność ekwipunku: max 10 przedmiotów
- Nie twórz postaci, lokacji ani przedmiotów spoza listy w kontekście
- Przejście do innej sceny tylko przez dostępne wyjścia

[STAN ŚWIATA – BELIEFS, per tura – ~150 tokenów]
Scena: {scene.SceneId} – {scene.DisplayName}
Opis: {scene.NarrativeSeed}
HP gracza: {health}/{maxHealth}
Mana: {mana}/{maxMana}
Ekwipunek: {lista ItemId lub "pusty"}
Flagi świata: {klucz=wartość, ... lub "brak"}

[DESIRES – CELE SCENY, per tura – ~200 tokenów]
Dostępne akcje: {availableActionIds}
Dostępne wyjścia: {akcje z "transition" w consequence}
Dopasowana akcja: {actionId lub "BRAK – improwizuj w granicach świata"}
Sugerowane konsekwencje (DSL): {sceneAction.Consequence}   ← gdy akcja znana

[ZADANIE]
1. Przeanalizuj intencję gracza używając narzędzi READ jeśli potrzeba.
2. Zastosuj zmiany stanu świata używając narzędzi WRITE zgodnie z sugerowanymi
   konsekwencjami lub własną oceną sytuacji.
3. Jeśli akcja znana – narruj jej konsekwencje (40-80 słów).
4. Jeśli akcja nieznana – improwizuj narrację logicznie spójną ze stanem świata.
5. NIE twórz postaci, lokacji ani przedmiotów spoza kontekstu.
6. Zwróć WYŁĄCZNIE tekst narracji, bez wyjaśnień meta ani znaczników.
```

### Parametry wywołania

- Model główny (FC): `gpt-4o`; Max tokens: 600
- Model fuzzy resolvera: `gpt-4o-mini` (osobne, lekkie zapytanie, tylko przy braku trafienia słów kluczowych)
- `FunctionChoiceBehavior.Auto()` (LLM decyduje kiedy i ile razy wywoływać narzędzia)
- Maks. rundy FC: SK domyślnie 3 → po 3 rundach SK kończy bez dalszych wywołań
- Fallback gdy brak klucza API: działa jak `DeterministicAgent` (wywołuje `ParseConsequenceString`; fuzzy resolver pomijany)

> **Uwaga o liczbie wywołań LLM:** Przy dosłownym trafieniu słów kluczowych COG wykonuje 1+ wywołań (sam FC). Przy parafrazie dochodzi **jedno dodatkowe** lekkie wywołanie `gpt-4o-mini` (fuzzy resolver) wykonywane przed głównym FC.

### Konstruktor

`CognitiveAgent(IGameStateEngine engine, IScenarioLoader loader, FallbackHandler fallback, ITelemetryLogger telemetry, IHttpClientFactory httpClientFactory)`

`httpClientFactory.CreateClient("openai")` zasila fuzzy resolver (ten sam named client co AffectiveAgent).

---

## 4. GameEnginePlugin (`Agents/Plugins/GameEnginePlugin.cs`)

Plugin Semantic Kernel eksponujący 14 metod stanu gry jako narzędzia Function Calling dla `CognitiveAgent`. Wszystkie oznaczone `[KernelFunction]` + `[Description]` (opisy dla LLM). Instancja tworzona **per tura**.

### Konstruktor

```csharp
public GameEnginePlugin(
    IGameStateEngine engine,
    ITelemetryLogger telemetry,
    string sessionId,
    int turnId)
```

### READ – 7 funkcji (tylko odczyt)

| Funkcja | Opis | Przykładowy zwrot |
|---------|------|------------------|
| `GetPlayerStats()` | HP i mana gracza | `"Health: 80/100, Mana: 60/100"` |
| `GetInventoryItems()` | Lista ItemId z ekwipunku | `"iron_sword, gold_coin_pouch"` lub `"Inventory is empty."` |
| `CheckWorldFlag(key)` | Sprawdzenie flagi świata | `true` / `false` |
| `GetNpcRelation(npcId)` | Relacja z NPC | `"gate_guard_captain: -10"` |
| `GetAvailableExits()` | Dostępne wyjścia sceny | `"s-02"` lub `"No exits available."` |
| `GetNpcProperties(npcId)` | Właściwości NPC | `"Kapitan Straży – bribable: true, minBribe: 30, faction: city_guard"` |
| `GetItemProperties(itemId)` | Właściwości przedmiotu | `"Złota sakiewka – bribable: true, minBribeAmount: 30, weight: 1"` |

### WRITE – 7 funkcji (modyfikacja stanu)

Każda metoda WRITE:
1. Wywołuje odpowiedni `engine.ExecuteCommandAsync(command, turnId)` (per-command, nie per-batch)
2. Jeśli `CommandResult.Success = false` → loguje `RULE_VIOLATION_FC` w telemetrii + zwraca `[REJECTED] reason` do LLM
3. LLM może dostosować dalsze działania na podstawie odpowiedzi `[REJECTED]`

| Funkcja | Walidacja | Efekt przy sukcesie |
|---------|-----------|---------------------|
| `ModifyPlayerHealth(int delta)` | Zawsze OK; clamp do [0, MaxHealth] | HP zmienione o delta |
| `ModifyPlayerMana(int delta)` | Zawsze OK; clamp do [0, MaxMana] | Mana zmieniona o delta |
| `AddItemToInventory(string itemId)` | Inventory < limit (10) + ItemId w KnownItemIds | Przedmiot dodany |
| `RemoveItemFromInventory(string itemId)` | ItemId w ekwipunku gracza | Przedmiot usunięty |
| `SetWorldFlag(string key, bool value)` | Zawsze OK | Flaga ustawiona |
| `TransitionToScene(string sceneId)` | sceneId w `GetAvailableExits()` (własna walidacja przed engine) | Scena zmieniona |
| `ModifyNpcRelation(string npcId, int delta)` | Zawsze OK | Relacja zmodyfikowana |

**Uwaga na `TransitionToScene`:** Plugin najpierw sprawdza `engine.GetAvailableExits()` samodzielnie, przed wywołaniem silnika. Jeśli scena jest niedostępna, naruszenie jest logowane i zwracana jest informacja zwrotna bez modyfikacji stanu.

---

## 5. FallbackHandler (`Agents/FallbackHandler.cs`)

Klasa pomocnicza (nie implementuje `IAgentBrain`). Zwraca bezpieczne odpowiedzi narracyjne dla `DeterministicAgent` i `AffectiveAgent` gdy intencja jest nieznana lub wystąpił wyjątek.

### Frazy dla nieznanych intencji (`GetUnknownIntentFallback`)

Cykliczna rotacja 4 fraz – indeks inkrementowany po każdym wywołaniu:

1. *„Świat zdaje się wstrzymywać oddech, czekając na twój ruch."*
2. *„Możliwości roztaczają się przed tobą niczym mgła – żadnej nie możesz dosięgnąć."*
3. *„Coś w tym miejscu opiera się twojej woli. Spróbuj inaczej."*
4. *„Słowa rwą się do ust, lecz rzeczywistość ich nie słucha."*

**Emocja:** dziedziczona z `scene.AmbientEmotion` i `scene.AmbientIntensity` (domyślnie Suspense, 0.4 dla S-01).  
`StateCommands` = puste (brak zmian stanu).

### Frazy dla błędów krytycznych (`GetErrorFallback`)

Cykliczna rotacja 2 fraz:

1. *„Narracja się urywa – świat oddycha głęboko i czeka."*
2. *„Chwila zakłócenia. Opowieść toczy się dalej."*

**Emocja:** Neutral, 0.3.

### Użycie w agentach

- `DeterministicAgent`: wywołuje `GetUnknownIntentFallback(scene)` gdy `intent.IsUnknown`
- `AffectiveAgent`: tak samo jak DET
- `CognitiveAgent`: **nie** używa FallbackHandler dla unknown intent (LLM improwizuje); używa `GetErrorFallback()` w `catch` (wyjątek w pipeline)

---

## 6. AgentSwitcher (`Pipeline/AgentSwitcher.cs`)

```csharp
public class AgentSwitcher
{
    private readonly Dictionary<string, IAgentBrain> _agents;
    public string ActiveAgentId { get; set; }   // walidacja w setterze
    public IAgentBrain ActiveAgent => _agents[ActiveAgentId];
    public IReadOnlyList<string> AvailableAgentIds => [.._agents.Keys];
}
```

Budowany z `IEnumerable<IAgentBrain>` wstrzykniętych przez DI. Domyślny agent: pierwszy z kolekcji (`"deterministic"`). Zmiana `ActiveAgentId` waliduje klucz; nieznany klucz jest ignorowany (brak wyjątku).
