# Backend i komunikacja sieciowa (Bullet Nie-Heaven)

Pełna instrukcja eksportu gry na Windows (`.exe`) i budowania paczki wydania z serwerem znajduje się w pliku **[BUILD.md](../../BUILD.md)** w katalogu głównym repozytorium.

---

## 1. Uruchomienie serwera

### Wersja developerska (wymaga .NET 8+ SDK)
1. Kliknij dwukrotnie `scripts/network/run_server.bat` (działa niezależnie od katalogu roboczego).
2. Serwer uruchomi się pod adresem `http://localhost:5157` i **automatycznie utworzy bazę danych SQLite** (`bulletheaven.db`) przy pierwszym starcie.
3. Dokumentacja endpointów (Swagger UI w trybie Development): `http://localhost:5157/swagger`.

### Samodzielna paczka serwera (na czysty komputer bez .NET SDK)
1. Uruchom `scripts/network/publish_server.bat`.
2. Gotowy serwer pojawi się w `builds/server/` wraz ze skryptem `builds/server/run_server.bat`.

*Uwaga: Jeśli serwer nie jest uruchomiony, gra automatycznie przełączy się w tryb offline i zapisze wyniki lokalnie w `user://local_scores.json`.*

---

## 2. Konfiguracja adresu serwera (`ApiClient`)

Domyślny adres API to `http://localhost:5157/api`. W wyeksportowanej grze można go nadpisać bez rekompilacji:
1. Zmienną środowiskową `BULLET_API_URL`, lub
2. Plikiem `server_config.json` umieszczonym obok `BulletNieHeaven.exe` (albo w `user://server_config.json`):
   ```json
   {
     "baseUrl": "http://localhost:5157/api"
   }
   ```

---

## 3. Użycie `ApiClient` w Godocie (dla UI / Core)

`ApiClient` jest skonfigurowany jako **Autoload (Singleton)** dostępny z każdej sceny pod ścieżką `/root/ApiClient`. W `_Ready()` automatycznie tworzy dziecko `ScoreReporter`, które subskrybuje `GameEvents.OnRunEnded(RunResult)` i wysyła wynik po zakończeniu gry.

### Pobranie referencji w skrypcie C#
```csharp
private ApiClient _api;

public override void _Ready()
{
    _api = GetNodeOrNull<ApiClient>("/root/ApiClient");
}
```

### Dostępne metody i właściwości
- `await _api.Ping(timeoutSeconds = 3)` — sprawdza dostępność serwera i aktualizuje `ApiClient.IsServerOnline`.
- `await _api.Register(username, password)` — rejestracja konta (treść błędu w `ApiClient.LastErrorMessage`).
- `await _api.Login(username, password)` — logowanie i zapisanie tokenu sesji (`ApiClient.IsLoggedIn`, `CurrentUsername`, `CurrentUserId`).
- `_api.Logout()` — wylogowanie lokalnej sesji.
- `await _api.SubmitScore(survivalTimeSeconds, enemiesKilled)` — zapisuje wynik lokalnie oraz wysyła na serwer (jeśli zalogowano i serwer odpowiada).
- `await _api.GetTop10Scores()` — zwraca `List<ScoreEntry>` z serwera, a w trybie offline automatycznie zwraca lokalne TOP 10.
