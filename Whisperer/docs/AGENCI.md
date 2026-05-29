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

**Uzasadnienie projektowe:** Wymienność agentów bez restartu sesji (wymaganie FR-08). `AgentSwitcher` przechowuje słownik `agentId → IAgentBrain` i udostępnia właściwość `ActiveAgentId`, którą UI może zmienić w dowolnym momencie sesji.

### AgentObservation (wejście)

```csharp
record AgentObservation(
    string SessionId,
    int TurnId,
    string TranscriptionText,
    IntentResult Intent,      // ActionId + Confidence + IsUnknown
    GameState CurrentState,   // snapshot stanu gry
    DateTimeOffset T2          // czas zakończenia transkrypcji
);
```

### AgentAction (wyjście)

```csharp
record AgentAction(
    string NarrativeText,                    // tekst do odczytania przez TTS
    EmotionTag Emotion,                      // parametry głosu ElevenLabs
    float EmotionIntensity,                  // 0.0 – 1.0
    IReadOnlyList<GameStateCommand> StateCommands  // zmiany stanu gry
);
```

---

## Tabela porównawcza agentów

| Cecha | Deterministyczny | Afektywny | Kognitywny |
|-------|-----------------|-----------|------------|
| `AgentId` | `"deterministic"` | `"affective"` | `"cognitive"` |
| Wywołania LLM / turę | 0 | 2 | 1+ (maks. 3 rundy FC) |
| Modele LLM | — | GPT-4o-mini + GPT-4o | GPT-4o |
| Latencja TTFT (typowa) | < 50 ms | 2–5 s | 3–8 s |
| Improwizacja dla nieznanych intencji | NIE (FallbackHandler) | NIE (FallbackHandler) | TAK (LLM) |
| Zmiany stanu gry | Ze skryptu scenariusza | Ze skryptu scenariusza | Ze skryptu scenariusza |
| Modulacja emocji TTS | Bazowa (z definicji sceny) | Wykryta z transkrypcji | Bazowa (z definicji sceny) |
| Rola w badaniu | Linia bazowa latencji | Test modulacji emocjonalnej | Test zdolności improwizacji |

---

## 1. DeterministicAgent (`Agents/DeterministicAgent.cs`)

### Opis

Agent zerowego opóźnienia. Nie korzysta z żadnego modelu językowego. Służy jako **linia bazowa latencji** – pozwala zmierzyć minimalny czas pętli OODA bez LLM.

### Algorytm

```
ProcessObservation(obs):
  jeśli obs.Intent.IsUnknown:
    zwróć FallbackHandler.GetUnknownIntentFallback(obs)

  sceneAction = scenarioLoader.GetAction(obs.Intent.ActionId)
  commands    = GameStateEngine.ParseConsequenceString(sceneAction.Consequence)

  zwróć AgentAction(
    NarrativeText = sceneAction.NarrativeHint,
    Emotion       = sceneAction.AmbientEmotion,
    Intensity     = sceneAction.AmbientIntensity,
    Commands      = commands
  )
```

### Cechy

- T3 rejestrowany natychmiast po wywołaniu (brak asynchroniczności LLM)
- Narracja = dosłownie `NarrativeHint` ze słownika scenariusza (bez modyfikacji)
- Emocja TTS = emocja otoczenia sceny (stała per akcja)

---

## 2. AffectiveAgent (`Agents/AffectiveAgent.cs`)

### Opis

Agent emocjonalny. Wykrywa emocję w wypowiedzi gracza i przepisuje narrację, dostosowując jej styl do tej emocji. Celem jest badanie, czy modulacja emocjonalna TTS poprawia subiektywną ocenę jakości.

### Algorytm

```
ProcessObservation(obs):
  jeśli obs.Intent.IsUnknown:
    zwróć FallbackHandler.GetUnknownIntentFallback(obs)

  sceneAction = scenarioLoader.GetAction(obs.Intent.ActionId)
  commands    = ParseConsequenceString(sceneAction.Consequence)

  // LLM #1: Klasyfikacja emocji (GPT-4o-mini)
  (detectedEmotion, intensity) = SentimentAnalysis(obs.TranscriptionText, sceneAction.AmbientEmotion)

  // LLM #2: Przepisanie narracji (GPT-4o)
  rewrittenNarrative = AffectiveRewrite(sceneAction.NarrativeHint, detectedEmotion, intensity)

  zwróć AgentAction(rewrittenNarrative, detectedEmotion, intensity, commands)
```

### Prompt analizy emocji (GPT-4o-mini)

```
System: Klasyfikuj dominującą emocję narracyjną w wypowiedzi gracza w grze RPG.
        Kontekst sceny: {ambientEmotion}
        Odpowiedz WYŁĄCZNIE obiektem JSON: { "emotion": "<kategoria>", "intensity": <0.0-1.0> }
        Dozwolone kategorie: Fear, Triumph, Sadness, Suspense, Anger, Joy, Neutral

User:   "{transcriptionText}"
```

- Model: `gpt-4o-mini`
- Max tokens: 60
- Fallback przy błędzie parsowania: `Neutral`, intensity=0.5

### Prompt przepisania narracji (GPT-4o)

```
System: Jesteś narracyjnym stylistą gry fabularnej (dark fantasy, j. polski).
        Przepisz poniższą narrację tak, aby oddawała emocję: {emotion} z intensywnością {intensity:.1f}.
        Zasady:
        - Nie zmieniaj faktów ani lokacji
        - Nie wprowadzaj nowych postaci
        - Maksymalna długość: {maxWords * 1.5} słów
        - Tylko narracja (bez komentarzy meta)

User:   "Narracja oryginalna: {baseNarrative}"
```

- Model: `gpt-4o`
- Max tokens: `originalWordCount × 5`

### Mapowanie EmotionTag → parametry ElevenLabs

| EmotionTag | stability | similarity_boost | style |
|------------|-----------|-----------------|-------|
| Neutral    | 0.75 | 0.75 | 0.0 |
| Fear       | 0.30 | 0.85 | 0.8 |
| Anger      | 0.20 | 0.90 | 1.0 |
| Sadness    | 0.65 | 0.70 | 0.6 |
| Suspense   | 0.40 | 0.85 | 0.7 |
| Joy        | 0.55 | 0.80 | 0.5 |
| Triumph    | 0.25 | 0.85 | 0.9 |

Parametr `style` jest dodatkowo mnożony przez `EmotionIntensity` (0–1).

---

## 3. CognitiveAgent (`Agents/CognitiveAgent.cs`)

### Opis

Agent kognitywny oparty na modelu BDI (Beliefs–Desires–Intentions). Korzysta z GPT-4o z Function Calling do dynamicznej improwizacji w ramach reguł scenariusza. Jest jedynym agentem zdolnym do tworzenia narracji dla **nieznanych intencji** (zamiast FallbackHandler).

### Prompt systemowy (kompozytowy, 5 bloków)

```
[ROLA – stały, ~150 tokenów]
Jesteś Mistrzem Gry (GM) w interaktywnej grze RPG (dark fantasy, j. polski).
Interpretujesz działania gracza w ramach reguł świata – nie tworzysz nowych faktów poza scenariuszem.

[RULEBOOK – stały, ~200 tokenów]
Ograniczenia świata gry:
- Zdrowie gracza: 0–100; Mana: 0–100
- Limit ekwipunku: 10 przedmiotów
- Znane przedmioty: {knownItemIds}
- Znane NPC: {knownNpcIds}

[STAN GRY – per tura, ~150 tokenów]
Beliefs (aktualny stan):
- Scena: {currentSceneId}
- HP: {health}/{maxHealth}, MP: {mana}/{maxMana}
- Ekwipunek: {inventoryList}
- Flagi świata: {worldFlags}
- Relacje z NPC: {npcRelations}

[KONTEKST SCENY – per scena, ~200 tokenów]
Desires (dostępne akcje):
- Narracja wstępna: {narrativeSeed}
- Dostępne akcje: {availableActions}

[INSTRUKCJA]
Wygeneruj narrację 40–80 słów.
Dla ZNANYCH intencji: użyj opisu akcji jako podstawy.
Dla NIEZNANYCH intencji: improwizuj w granicach RuleBook, nie zmieniaj stanu gry.
```

### Narzędzia Function Calling (`GameEnginePlugin`)

Agent ma dostęp do read-only narzędzi stanu gry:

| Funkcja | Zwraca |
|---------|--------|
| `GetPlayerStats()` | `"Health: 80/100, Mana: 60/100"` |
| `GetInventoryItems()` | `"iron_sword, gold_coin_pouch"` |
| `CheckWorldFlag(key)` | `true / false` |
| `GetNpcRelation(npcId)` | `"gate_guard_captain: -10"` |
| `GetAvailableExits()` | `"s-02"` |
| `GetNpcProperties(npcId)` | `"Kapitan Straży – bribable: true, minBribe: 30, faction: city_guard"` |
| `GetItemProperties(itemId)` | `"Złota sakiewka – bribable: true, minBribeAmount: 30, weight: 1"` |

Wszystkie operacje są **tylko do odczytu** – zmiany stanu gry odbywają się wyłącznie przez DSL konsekwencji scenariusza.

### Parametry wywołania

- Model: `gpt-4o`
- Max tokens: 600
- `FunctionChoiceBehavior.Auto()` (LLM decyduje kiedy wywoływać narzędzia)
- Maks. 3 rundy Function Calling
- Fallback do `DeterministicAgent` gdy brak klucza API

---

## 4. FallbackHandler (`Agents/FallbackHandler.cs`)

Klasa pomocnicza (nie implementuje `IAgentBrain`) zwracająca bezpieczne odpowiedzi narracyjne gdy intencja jest nieznana lub wystąpił wyjątek.

### Frazy dla nieznanych intencji (cykliczna rotacja)

1. *„Świat zdaje się wstrzymywać oddech, czekając na twój ruch."*
2. *„Możliwości roztaczają się przed tobą niczym mgła – żadnej nie możesz dosięgnąć."*
3. *„Coś w tym miejscu opiera się twojej woli. Spróbuj inaczej."*
4. *„Słowa rwą się do ust, lecz rzeczywistość ich nie słucha."*

Emocja: dziedziczona z `AmbientEmotion` sceny (domyślnie Suspense, 0.4).

### Frazy dla błędów krytycznych (cykliczna rotacja)

1. *„Narracja się urywa – świat oddycha głęboko i czeka."*
2. *„Chwila zakłócenia. Opowieść toczy się dalej."*

Emocja: Neutral, 0.3.

---

## 5. GameEnginePlugin (`Agents/Plugins/GameEnginePlugin.cs`)

Plugin Semantic Kernel eksponujący metody stanu gry jako narzędzia Function Calling dla `CognitiveAgent`. Wszystkie metody oznaczone `[KernelFunction]`.

Wstrzykiwany przez DI: `IGameStateEngine` → odczytuje aktualny stan przez `GetCurrentState()`, `GetPlayerStats()`, itp.

```csharp
[KernelFunction("GetPlayerStats")]
[Description("Returns current player health and mana.")]
public string GetPlayerStats() { ... }

[KernelFunction("GetInventoryItems")]
[Description("Returns list of items in player inventory.")]
public string GetInventoryItems() { ... }

[KernelFunction("CheckWorldFlag")]
[Description("Checks if a world flag is set to true.")]
public bool CheckWorldFlag(string key) { ... }
// ... (7 funkcji łącznie)
```
