# Konfiguracja i uruchomienie

## Wymagania systemowe

### Windows (główna platforma testowa)

| Składnik | Wymaganie minimalne |
|----------|-------------------|
| System operacyjny | Windows 10 (build 19041) lub nowszy |
| .NET SDK | .NET 9.0 |
| Visual Studio | 2022, wersja 17.9+ z obciążeniem „.NET MAUI" |
| Procesor | x64, 4+ rdzenie (zalecane dla równoległego przetwarzania audio) |
| RAM | 8 GB (16 GB zalecane przy CognitiveAgent + Semantic Kernel) |
| Mikrofon | Dowolny mikrofon systemowy |
| Sieć | Wymagane stałe połączenie (Whisper API + ElevenLabs API) |

### Android

| Składnik | Wymaganie |
|----------|-----------|
| Wersja systemu | Android 8.0 (API 26)+ |
| Target SDK | Android 35 |
| Uprawnienia | `RECORD_AUDIO` (runtime permission) |

### iOS / macOS

| Składnik | Wymaganie |
|----------|-----------|
| Wersja systemu | iOS 15+ / macOS 12+ |
| Xcode | 15+ |
| Uprawnienia | `NSMicrophoneUsageDescription` w `Info.plist` |

---

## Krok 1: Klucze API

### OpenAI (Whisper + GPT-4o)

1. Zaloguj się na [platform.openai.com](https://platform.openai.com)
2. Przejdź do **API Keys** → **Create new secret key**
3. Skopiuj klucz (pokazywany tylko raz)

**Wymagane modele w koncie:**
- `whisper-1` – transkrypcja STT
- `gpt-4o-mini` – analiza sentymentu (AffectiveAgent)
- `gpt-4o` – przepisanie narracji (AffectiveAgent) + Function Calling (CognitiveAgent)

### ElevenLabs (TTS streaming)

1. Zaloguj się na [elevenlabs.io](https://elevenlabs.io)
2. Przejdź do **Profile** → **API Key** → skopiuj klucz (format `sk_...`)
3. (Opcjonalnie) W zakładce **Voices** skopiuj Voice ID wybranego głosu

**Domyślny głos:** `21m00Tcm4TlvDq8ikWAM` (Rachel – wielojęzyczny, dobra jakość PL)  
**Model:** `eleven_multilingual_v2` (wspiera język polski)

### Konfiguracja pliku

```
Whisperer/
  AppConfiguration.template.cs   ← wzorzec (w repozytorium, bez kluczy)
  AppConfiguration.cs             ← Twój plik z kluczami (w .gitignore, NIE commituj)
```

Skopiuj szablon i wypełnij dane:

```csharp
// Plik: Whisperer/AppConfiguration.cs
namespace Whisperer;

public static class AppConfiguration
{
    public const string OpenAiApiKey      = "sk-proj-...";           // platform.openai.com
    public const string ElevenLabsApiKey  = "sk_...";                // elevenlabs.io → Profile
    public const string ElevenLabsVoiceId = "21m00Tcm4TlvDq8ikWAM"; // Voice ID (Rachel)
}
```

> **Bezpieczeństwo:** `AppConfiguration.cs` jest wymieniony w `.gitignore`. Nigdy nie commituj kluczy API. W przypadku przypadkowego ujawnienia – natychmiast rotuj klucze na platformach dostawców (OpenAI i ElevenLabs mają opcję „Revoke key").

---

## Krok 2: Build i uruchomienie

### Przez wiersz poleceń (dotnet CLI)

```powershell
# Przejdź do katalogu zawierającego plik .csproj
cd C:\Users\eusta\Documents\Whisperer\Whisperer\Whisperer

# Build (weryfikacja)
dotnet build -f net9.0-windows10.0.19041.0

# Uruchomienie
dotnet run -f net9.0-windows10.0.19041.0
```

### Przez Visual Studio 2022

1. Otwórz `Whisperer.sln` (katalog `Whisperer\Whisperer`)
2. W pasku narzędzi zmień target z `Android Emulator` na **Windows Machine**
3. Naciśnij **F5** lub kliknij ▶ Start

### Build dla Android

```powershell
dotnet build -f net9.0-android
dotnet run   -f net9.0-android  # wymaga podłączonego urządzenia lub emulatora ADB
```

---

## Krok 3: Uprawnienia mikrofonu

### Windows (unpackaged app)

Aplikacja działa w trybie **unpackaged** (`WindowsPackageType=None`). Systemowy dialog uprawnień MAUI zwraca `PermissionStatus.Unknown` zamiast `Granted` – aplikacja traktuje to jako zgodę i kontynuuje (patrz `StartSessionAsync` w `GameViewModel`).

Jeśli mikrofon **nie działa**:
1. Otwórz **Ustawienia** → **Prywatność i zabezpieczenia** → **Mikrofon**
2. Upewnij się, że „Zezwalaj aplikacjom desktopowym na dostęp do mikrofonu" jest **Włączone**
3. Po zmianie ustawień możliwy restart aplikacji

### Android

Uprawnienie `RECORD_AUDIO` deklarowane w `AndroidManifest.xml`. MAUI wyświetla systemowy dialog przy pierwszym wywołaniu `StartSessionCommand`. Jeśli użytkownik odmówi, `Permissions.RequestAsync` zwróci `Denied` – aplikacja wyświetla `DisplayAlert`.

---

## Szacunkowe koszty API

| Usługa | Model | Stawka | Koszt/sesja (~15 min, ~20 tur) |
|--------|-------|--------|-------------------------------|
| OpenAI Whisper | `whisper-1` | $0.006/min audio | ~$0.09 |
| OpenAI GPT-4o-mini | sentiment (AFF) | $0.15/1M input tokens | ~$0.02 |
| OpenAI GPT-4o | rewrite (AFF) | $2.50/1M input tokens | ~$0.05 |
| OpenAI GPT-4o | FC (COG) | $2.50/1M input tokens | ~$0.08 |
| ElevenLabs | multilingual v2 | $0.18/1000 znaków | ~$0.15 |
| **BuiltInSynthesizer (DET)** | OS TTS | **$0.00** | $0.00 |
| **Łącznie** | | | **~$0.34–0.44/uczestnika** |

> **Uwaga:** `DeterministicAgent` używa `BuiltInSynthesizer` (wbudowany TTS systemu operacyjnego) – zero kosztu ElevenLabs dla bloku DET. Szacunek kosztów zakłada jeden pełny blok AFF i jeden blok COG per uczestnika.

Przy N=20 uczestników (wszystkie trzy bloki per sesja): ~**$7–9 łącznie**.

---

## Tryb fallback (bez kluczy API)

Jeśli pola w `AppConfiguration.cs` są puste (`""`), aplikacja uruchamia się w trybie zdegradowanym:

| Funkcja | Tryb normalny | Tryb fallback |
|---------|--------------|--------------|
| Transkrypcja (STT) | Whisper API | Wyłączona – przycisk „Wyślij" nie przetwarza audio |
| TTS ElevenLabs | `/stream` endpoint, parametry emocji | `TextToSpeech.Default.SpeakAsync()` (wbudowany TTS systemu, brak emocji) |
| AffectiveAgent | 2 wywołania GPT | Działa jak DeterministicAgent (0 LLM) |
| CognitiveAgent | GPT-4o + FC | Działa jak DeterministicAgent (0 LLM) |
| Dane telemetrii | T4/T5 z ElevenLabs | T4 = T5 = DateTimeOffset.UtcNow (oba równe) |

Tryb fallback **nie nadaje się do badania**, ale pozwala testować UI, scenariusz i DeterministicAgent.

---

## Lokalizacja danych sesji

```powershell
# Szybkie otwarcie folderu z danymi sesji
explorer $env:APPDATA\Whisperer

# Lista plików telemetrii
Get-ChildItem "$env:APPDATA\Whisperer" -Filter "telemetry_*.csv"
```

Lub z poziomu aplikacji: kliknij **Eksportuj dane sesji** po zatrzymaniu sesji – plik zostanie udostępniony przez systemowy dialog `Share`.

Ścieżka debugowania dostępna w logach debug:
```
Debug.WriteLine($"Telemetry: {logger.FilePath}")
```

---

## Konfiguracja zaawansowana

### Zmiana głosu ElevenLabs

1. Zaloguj się na [elevenlabs.io](https://elevenlabs.io) → **Voices**
2. Wybierz lub sklonuj głos → skopiuj **Voice ID** (ciąg alfanumeryczny)
3. Zaktualizuj `AppConfiguration.ElevenLabsVoiceId`

Zalecane głosy dla języka polskiego (ElevenLabs):
- `21m00Tcm4TlvDq8ikWAM` – Rachel (wielojęzyczny, dobry PL)
- Głosy z kolekcji „Polish" w zakładce „Voices" → filter Language: Polish

### Zmiana progów Safety Guards

Progi zdefiniowane jako stałe w klasach guard:

| Plik | Stała | Domyślna wartość | Efekt zmiany |
|------|-------|-----------------|--------------|
| `Services/Safety/MinLengthGuard.cs` | `MinWordCount = 2` | 2 | Zmniejsz do 1 jeśli gracz mówi jednym słowem |
| `Services/Safety/ConfidenceThresholdGuard.cs` | `MinConfidence = 0.5` | 0.5 | Zwiększ do 0.7 dla głośniejszego środowiska |
| `Services/Safety/TranscriptionQualityGuard.cs` | (próg powtórzeń = 3) | 3+ słów pod rząd | Zakodowane w pętli |

### Zmiana modelu LLM

W `Agents/AffectiveAgent.cs` i `Agents/CognitiveAgent.cs` zmień stałe stringowe modeli:
- `"gpt-4o"` → np. `"gpt-4o-mini"` (tańszy, wolniejszy przy Function Calling)
- `"gpt-4o-mini"` → `"gpt-4o"` (droższy, lepsza klasyfikacja emocji)

Upewnij się, że konto OpenAI ma dostęp do wybranego modelu.

### Zmiana rozmiaru bufora ElevenLabs

W `Services/Voice/ElevenLabsSynthesizer.cs`:
```csharp
private const int BufferThresholdBytes = 32 * 1024; // 32 KB ≈ 2s MP3 128kbps
```
Zmniejszenie skróci T5 (szybszy start odtwarzania) kosztem większego ryzyka przerw podczas odtwarzania przy powolnym połączeniu.

---

## Rozwiązywanie problemów

| Objaw | Możliwa przyczyna | Rozwiązanie |
|-------|-------------------|-------------|
| `CS0246: AppConfiguration not found` przy build | Brak pliku `AppConfiguration.cs` | Skopiuj z `AppConfiguration.template.cs` |
| Aplikacja nie startuje, błąd DI w logach | `AppConfiguration.cs` nie kompiluje się | Sprawdź składnię pliku konfiguracyjnego |
| Brak dźwięku po nagraniu | Pusty `ElevenLabsApiKey` | Sprawdź klucz; akceptowalny fallback to wbudowany TTS |
| Wbudowany TTS zamiast ElevenLabs | Pusty klucz lub błąd HTTP ElevenLabs | Sprawdź klucz, saldo konta ElevenLabs |
| „Nagranie jest puste" po kliknięciu „Wyślij" | Mikrofon wyciszony lub niedostępny | Sprawdź ustawienia Windows → Prywatność → Mikrofon |
| Transkrypcja nie pojawia się, status „Transkrypcja…" wisi | Błąd HTTP do Whisper API | Sprawdź klucz OpenAI, saldo konta, połączenie sieciowe |
| Panel podpowiedzi pusty (brak chipów) | `displayLabel` nie ładuje się | Sprawdź `ScenarioLoader` – `SceneActionDto` musi mieć `DisplayLabel` |
| Nagłówek sceny pokazuje `"s-01"` zamiast `"Oberża"` | `RefreshHintsAsync` nie wywołane | Sprawdź `StartSessionAsync` i `StateChanged` w `GameViewModel` |
| Ekwipunek pokazuje `"gold_coin_pouch"` zamiast nazwy | `GetItemProperties` zwraca null | Sprawdź `items.json` – itemId musi pasować do kluczy w katalogu |
| Audio-to-Audio > 10 s | Wolne połączenie z ElevenLabs | Sprawdź sieć; dla testów użyj DeterministicAgent (0 ms LLM) |
| Plik CSV nie pojawia się | Sesja nie była zatrzymana prawidłowo | Kliknij „Stop" przed „Eksportuj"; sprawdź `%AppData%\Whisperer\` |
| `RULE_VIOLATION_FC` w CSV dla COG | LLM próbuje niedozwolonych akcji | Normalne; sprawdź detail – np. nieistniejący przedmiot, pełny ekwipunek |
| Okno za małe / treść ucięta | Zbyt małe okno lub niska rozdzielczość | Zmień `MinimumWidthRequest` / `MinimumHeightRequest` w `App.xaml.cs` |
| Build warning `MVVMTK0045` | AOT compatibility dla `[ObservableProperty]` | Pre-existing warnings, nie błędy; ignoruj lub wyłącz w `.csproj` |

---

## Weryfikacja end-to-end po konfiguracji

Przeprowadź poniższy smoke test przed badaniem:

1. **Cold start** → brak wyjątków w logach, okno pojawia się
2. Kliknij **Start** → status `"Słuchanie"`, nagłówek `"Oberża Pod Krukiem"`, panel podpowiedzi z 3 chipami
3. Ekwipunek: `"Złota sakiewka (50 monet)"`, `"Żelazny miecz"`, `"Pieczętowany list królewski"`
4. Kliknij **Nagraj** → status `"Nagrywanie…"`, mikrofon aktywny
5. Powiedz „opuść oberżę" (lub „wyjdź", „idź na drogę") → kliknij **Wyślij** → transkrypcja widoczna, TTS mówi narrację wyjścia
6. Nagłówek zmienia się na `"Leśna Droga do Arenveil"`, chipy: `"Rozejrzyj się"` / `"Walcz z bandytą"` / `"Przekup bandytę"` / `"Uciekaj"`
7. Kliknij **Stop** → status `"Sesja zakończona"`, pojawia się przycisk `"Eksportuj dane sesji"`
8. Kliknij **Eksportuj** → systemowy dialog Share z plikiem CSV
9. Otwórz CSV → sprawdź: `SESSION_START`, `TURN`, `SESSION_END`; kolumny T0–T5 niezerowe
10. **TTFT dla DET** (kolumna 15: LlmLatency) ≈ 0–5 ms; **Audio-to-Audio** (kolumna 16: TotalLatency) < 4000 ms
