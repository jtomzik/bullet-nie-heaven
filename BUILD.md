# Bullet Nie-Heaven — Build wydania i instrukcja uruchomienia (Windows)

Ten dokument opisuje, jak wyeksportować grę **Bullet Nie-Heaven** do pliku `.exe` dla systemu Windows x64, jak przygotować samodzielną paczkę z lokalnym serwerem oraz jak uruchomić grę w trybie **online** i **offline** (również na czystym komputerze bez zainstalowanego Godota ani .NET SDK).

---

## 1. Wymagania do zbudowania wydania (komputer developerski)

- **Godot 4.7 (.NET / Mono)** — wersja z obsługą C#.
- **.NET 8+ SDK** (używane do kompilacji projektu gry `BulletNieHeaven.csproj` oraz backendu ASP.NET Core).
- **Szablony eksportu Godota (Export Templates)** dla zainstalowanej wersji Godota 4.7:
  1. Otwórz projekt w edytorze Godot.
  2. Wybierz z górnego menu **Edytor → Zarządzaj szablonami eksportu…** (*Editor → Manage Export Templates…*).
  3. Kliknij **Pobierz i zainstaluj** (*Download and Install*).

---

## 2. Eksport gry na Windows (`.exe`)

W repozytorium znajduje się gotowy plik `export_presets.cfg` z presetem **Windows Desktop** (x86_64, .NET), który eksportuje grę do katalogu `builds/` (ignorowanego przez Git).

### Wariant A — z edytora Godot (zalecany)
1. Uruchom najpierw **Build** projektu C# w Godocie (ikona młotka w prawym górnym rogu) lub w terminalu:
   ```powershell
   dotnet build BulletNieHeaven.csproj
   ```
2. W górnym menu wybierz **Projekt → Eksportuj…** (*Project → Export…*).
3. Zaznacz gotowy preset **Windows Desktop**.
4. Upewnij się, że katalog `builds/` istnieje (albo utwórz go w oknie zapisu) i kliknij **Eksportuj projekt…** (*Export Project…*), pozostawiając ścieżkę `builds/BulletNieHeaven.exe`.
   - Dla wersji produkcyjnej odznacz opcję **Eksportuj z debugowaniem** (*Export With Debug*).

### Wariant B — z wiersza poleceń (CLI)
```powershell
New-Item -ItemType Directory -Force -Path builds | Out-Null
godot --headless --export-release "Windows Desktop" "builds/BulletNieHeaven.exe"
```

Po eksporcie w folderze `builds/` pojawią się:
- `BulletNieHeaven.exe`
- `BulletNieHeaven.pck`
- `data_BulletNieHeaven_windows_x86_64/` (samodzielne biblioteki .NET — nie wymagają instalacji .NET Runtime na docelowym komputerze)

---

## 3. Przygotowanie i uruchomienie serwera backendowego

### Opcja A — uruchomienie z repozytorium (komputer z .NET SDK)
Kliknij dwukrotnie plik:
```text
scripts\network\run_server.bat
```
Serwer uruchomi się na `http://localhost:5157` i automatycznie utworzy bazę danych SQLite (`bulletheaven.db`) przy pierwszym starcie.

### Opcja B — samodzielna paczka serwera na czysty komputer (bez .NET SDK)
Aby przekazać grę wraz z serwerem na komputer bez zainstalowanego .NET SDK, uruchom:
```text
scripts\network\publish_server.bat
```
Skrypt zbuduje samodzielną wersję serwera (`--self-contained true` dla `win-x64`) w katalogu `builds\server\` i utworzy w nim skrypt `builds\server\run_server.bat`.

Gotowa struktura katalogu `builds\` do spakowania w `.zip` i przeniesienia na czysty komputer:
```text
builds/
├── BulletNieHeaven.exe
├── BulletNieHeaven.pck
├── data_BulletNieHeaven_windows_x86_64/
└── server/
    ├── Bullet_Not_Heaven_DB.exe
    ├── run_server.bat
    └── ... (biblioteki runtime .NET)
```

---

## 4. Uruchomienie wyeksportowanej gry (dla gracza / testera)

### Tryb ONLINE (z lokalnym serwerem)
1. Uruchom `server\run_server.bat` (w paczce wydania) lub `scripts\network\run_server.bat` (w repozytorium).
2. Poczekaj na komunikat, że serwer nasłuchuje pod adresem `http://localhost:5157` (nie zamykaj okna konsoli podczas gry).
3. Uruchom `BulletNieHeaven.exe`.
4. Gra automatycznie połączy się z `http://localhost:5157/api` — rejestracja, logowanie, wysyłka wyników po zakończeniu podejścia (`OnRunEnded`) i ranking TOP 10 będą działać online.

### Tryb OFFLINE (bez serwera)
1. Uruchom bezpośrednio `BulletNieHeaven.exe` (bez uruchamiania serwera).
2. Gra wykryje brak serwera, przełączy się w tryb offline i będzie zapisywać oraz odczytywać lokalny ranking TOP 10 w pliku `user://local_scores.json` (na Windows: `%APPDATA%\Godot\app_userdata\BulletNieHeaven\local_scores.json`).

---

## 5. Opcjonalna zmiana adresu serwera API

Domyślnie `ApiClient` łączy się z `http://localhost:5157/api`. Jeśli serwer działa na innym komputerze (np. w sieci LAN), możesz zmienić adres bez rekompilowania gry na jeden z dwóch sposobów:

1. **Plik `server_config.json` obok `BulletNieHeaven.exe`** (lub w katalogu `user://`):
   ```json
   {
     "baseUrl": "http://192.168.1.10:5157/api"
   }
   ```
2. **Zmienna środowiskowa `BULLET_API_URL`** (ma najwyższy priorytet):
   ```powershell
   $env:BULLET_API_URL = "http://192.168.1.10:5157/api"
   .\builds\BulletNieHeaven.exe
   ```

---

## 6. Szybka checklista testu wydania

- [ ] `BulletNieHeaven.exe` uruchamia się poza edytorem na czystym komputerze i otwiera `MainMenu`.
- [ ] Bez włączonego serwera: status pokazuje tryb offline, rozgrywka działa normalnie, a po śmierci wynik zapisuje się w `local_scores.json` i jest widoczny w rankingu.
- [ ] Z włączonym serwerem (`run_server.bat`): rejestracja/logowanie działa, po śmierci wynik trafia do bazy SQLite i pojawia się w rankingu TOP 10.
