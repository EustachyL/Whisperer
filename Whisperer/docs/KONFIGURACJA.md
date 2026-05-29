# Konfiguracja i uruchomienie

## Wymagania systemowe

### Windows (główna platforma testowa)

| Składnik | Wymaganie minimalne |
|----------|-------------------|
| System operacyjny | Windows 10 (build 19041) lub nowszy |
| .NET SDK | .NET 9.0 |
| Visual Studio | 2022, wersja 17.9+ z obciążeniem „.NET MAUI" |
| Procesor | x64, 4+ rdzenie (zalecane dla równoległego przetwarzania audio) |
| RAM | 8 GB (16 GB zalecane przy CognitiveAgent + SK) |
| Mikrofon | Dowolny mikrofon systemowy |

### Android

| Składnik | Wymaganie |
|----------|-----------|
| Wersja systemu | Android 8.0 (API 26)+ |
| Target SDK | Android 35 |
| Uprawnienia | `RECORD_AUDIO` |

### iOS / macOS

| Składnik | Wymaganie |
|----------|-----------|
| Wersja systemu | iOS 15+ / macOS 12+ |
| Xcode | 15+ |
| Uprawnienia | `NSMicrophoneUsageDescription` w `Info.plist` |

---

## Krok 1: Klucze API

### OpenAI

1. Zaloguj się na [platform.openai.com](https://platform.openai.com)
2. Przejdź do **API Keys** → **Create new secret key**
3. Skopiuj klucz (widoczny tylko raz)

**Wymagane modele:** `whisper-1` (STT), `gpt-4o` (CognitiveAgent + AffectiveAgent rewrite), `gpt-4o-mini` (AffectiveAgent sentiment)

### ElevenLabs

1. Zaloguj się na [elevenlabs.io](https://elevenlabs.io)
2. Przejdź do **Profile** → **API Key** → skopiuj klucz
3. (Opcjonalnie) Wybierz lub sklonuj głos w zakładce **Voices** → skopiuj Voice ID

**Domyślny Voice ID:** `21m00Tcm4TlvDq8ikWAM` (Rachel – wielojęzyczny, angielski/polski)

### Konfiguracja pliku

```
Whisperer/
  AppConfiguration.template.cs   ← wzorzec (w repozytorium)
  AppConfiguration.cs             ← Twój plik z kluczami (NIE w repozytorium)
```

Skopiuj szablon i wypełnij dane:

```csharp
// Plik: Whisperer/AppConfiguration.cs
public static class AppConfiguration
{
    public const string OpenAiApiKey     = "sk-proj-...";
    public const string ElevenLabsApiKey = "sk_...";
    public const string ElevenLabsVoiceId = "21m00Tcm4TlvDq8ikWAM";
}
```

> **Bezpieczeństwo:** `AppConfiguration.cs` jest wymieniony w `.gitignore`. Nigdy nie commituj kluczy API. W przypadku przypadkowego ujawnienia – natychmiast zrotuj klucze na platformach dostawców.

---

## Krok 2: Build i uruchomienie

### Przez wiersz poleceń (dotnet CLI)

```powershell
# Przejdź do katalogu projektu (tam gdzie .csproj)
cd C:\Users\eusta\Documents\Whisperer\Whisperer\Whisperer

# Build
dotnet build -f net9.0-windows10.0.19041.0

# Uruchomienie
dotnet run -f net9.0-windows10.0.19041.0
```

### Przez Visual Studio 2022

1. Otwórz `Whisperer.sln`
2. W pasku narzędzi zmień target z `Android Emulator` / `Local Machine` na **Windows Machine**
3. Naciśnij **F5** lub kliknij ▶

### Build dla Android

```powershell
dotnet build -f net9.0-android
dotnet run   -f net9.0-android   # wymaga podłączonego urządzenia lub emulatora
```

---

## Krok 3: Uprawnienia mikrofonu

### Windows

Aplikacja działa w trybie **unpackaged** (`WindowsPackageType=None`). Systemowy dialog uprawnień MAUI zwraca `Unknown` zamiast `Granted` – aplikacja traktuje to jako zgodę.

Jeśli mikrofon nie działa:
1. Otwórz **Ustawienia Windows** → **Prywatność i zabezpieczenia** → **Mikrofon**
2. Upewnij się, że **„Zezwalaj aplikacjom na dostęp do mikrofonu"** jest włączone
3. Upewnij się, że aplikacja `Whisperer` ma dostęp

### Android

Uprawnienie `RECORD_AUDIO` deklarowane w `AndroidManifest.xml`. MAUI wyświetla systemowy dialog przy pierwszym uruchomieniu sesji (`StartSessionCommand`).

---

## Szacunkowe koszty API

| Usługa | Model | Stawka | Koszt/sesja (~15 min) |
|--------|-------|--------|----------------------|
| OpenAI Whisper | `whisper-1` | $0.006/min | ~$0.09 |
| OpenAI GPT-4o-mini | sentiment | $0.15/1M input tokens | ~$0.02 |
| OpenAI GPT-4o | rewrite + cognitive | $2.50/1M input tokens | ~$0.08 |
| ElevenLabs | multilingual v2 | $0.18/1000 znaków | ~$0.15 |
| **Łącznie** | | | **~$0.34–0.44/uczestnika** |

Przy N=20 uczestników: ~**$7–9 łącznie**.

---

## Tryb fallback (bez kluczy API)

Jeśli klucze są puste (`""`), aplikacja uruchamia się w trybie zdegradowanym:

| Funkcja | Tryb fallback |
|---------|--------------|
| Transkrypcja (STT) | Wyłączona – przycisk "Wyślij" nie przetwarza audio |
| TTS ElevenLabs | Zastąpiony przez `TextToSpeech.Default.SpeakAsync()` (wbudowany TTS systemu) |
| Agenci LLM (AFF, COG) | Działają jak `DeterministicAgent` (brak dostępu do GPT) |

Tryb fallback przydatny do **testowania UI** bez kosztów API.

---

## Rozwiązywanie problemów

| Objaw | Możliwa przyczyna | Rozwiązanie |
|-------|-------------------|-------------|
| Aplikacja nie startuje, błąd DI | Brak `AppConfiguration.cs` | Skopiuj z template i wypełnij |
| Brak dźwięku po nagraniu | Pusty klucz ElevenLabs | Sprawdź klucz, lub akceptuj wbudowany TTS |
| `Nagranie jest puste` po kliknięciu "Wyślij" | Mikrofon niedostępny lub wyciszony | Sprawdź ustawienia Windows → Mikrofon |
| Brak transkrypcji, status `Transkrypcja…` wisi | Błąd HTTP do OpenAI | Sprawdź klucz OpenAI, saldo konta |
| `CS0246: AppConfiguration not found` przy build | Nie skopiowano `AppConfiguration.cs` | Skopiuj z template |
| Okno za małe / treść ucięta | Zła rozdzielczość ekranu | Zmień `MinimumWidthRequest` w `App.xaml.cs` |
| Audio-to-Audio > 10 s | Powolne połączenie z API | Sprawdź sieć; dla testu użyj DeterministicAgent |
| Plik CSV nie pojawia się | Sesja nie była w pełni zatrzymana | Kliknij "Stop" przed "Eksportuj" |

---

## Lokalizacja danych sesji

Po zakończeniu sesji pliki telemetrii dostępne są pod ścieżką wypisywaną w konsoli debug przy starcie (`Debug.WriteLine($"Telemetry: {logger.FilePath}")`).

Szybkie otwieranie w Eksploratorze Windows:

```powershell
explorer $env:APPDATA\Whisperer
```

Lub z poziomu aplikacji: kliknij **Eksportuj dane sesji** po zakończeniu sesji – plik zostanie udostępniony przez systemowy dialog `Share`.

---

## Konfiguracja zaawansowana

### Zmiana głosu ElevenLabs

1. Zaloguj się na [elevenlabs.io](https://elevenlabs.io) → **Voices**
2. Wybierz lub sklonuj głos → skopiuj Voice ID
3. Zaktualizuj `AppConfiguration.ElevenLabsVoiceId`

### Zmiana progów Safety Guards

Progi zdefiniowane bezpośrednio w implementacjach guard:

| Plik | Stała | Domyślna wartość |
|------|-------|-----------------|
| `Services/Safety/MinLengthGuard.cs` | Min. słowa | 2 |
| `Services/Safety/ConfidenceThresholdGuard.cs` | Min. confidence | 0.5 |
| `Services/Safety/TranscriptionQualityGuard.cs` | Powtórzeń | 3+ |

### Zmiana modelu LLM

W `Agents/AffectiveAgent.cs` i `Agents/CognitiveAgent.cs` zmień stałe stringowe z nazwami modeli (`"gpt-4o"`, `"gpt-4o-mini"`) – upewnij się, że Twoje konto OpenAI ma dostęp do wybranego modelu.
