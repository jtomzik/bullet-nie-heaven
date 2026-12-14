@echo off
setlocal
cd /d "%~dp0"
title Bullet Nie-Heaven - Publikacja serwera (Release)

set "OUTPUT_DIR=%~dp0..\..\builds\server"

echo Publikowanie samodzielnego serwera Windows x64 (self-contained) do:
echo   %OUTPUT_DIR%
echo.

dotnet publish "server\Bullet_Not_Heaven_DB\Bullet_Not_Heaven_DB.csproj" ^
    -c Release ^
    -r win-x64 ^
    --self-contained true ^
    -o "%OUTPUT_DIR%"

if errorlevel 1 (
    echo.
    echo [BLAD] Publikacja serwera nie powiodla sie.
    pause
    exit /b 1
)

(
    echo @echo off
    echo cd /d "%%~dp0"
    echo title Bullet Nie-Heaven - Backend API ^(Release^)
    echo echo Uruchamianie serwera backendowego na http://localhost:5157 ...
    echo echo Aby zatrzymac serwer, nacisnij Ctrl+C lub zamknij to okno.
    echo echo.
    echo "%%~dp0Bullet_Not_Heaven_DB.exe" --urls "http://localhost:5157"
    echo pause
) > "%OUTPUT_DIR%\run_server.bat"

echo.
echo [OK] Serwer gotowy w katalogu: %OUTPUT_DIR%
echo Aby uruchomic go na dowolnym komputerze z Windows x64 ^(bez .NET SDK^),
echo uruchom plik: builds\server\run_server.bat
echo.
if /i not "%~1"=="--no-pause" pause
