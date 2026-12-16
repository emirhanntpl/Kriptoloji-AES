@echo off
cd /d "%~dp0"

tasklist /FI "IMAGENAME eq ChatServer.exe" | find /I "ChatServer.exe" >nul
if not errorlevel 1 if exist "SecureChatConsole\bin\Debug\net10.0-windows\SecureChatConsole.exe" goto clients

echo Proje derleniyor...

dotnet build SecureChatConsole\SecureChatConsole.csproj

if errorlevel 1 (
    echo Derleme basarisiz.
    pause
    exit /b 1
)

echo Sunucu baslatiliyor...

start "ChatServer" "ChatServer\bin\Debug\net10.0\ChatServer.exe"

timeout /t 3 /nobreak >nul

:clients
echo standard istemci arayuzleri baslatiliyor...

start "standard Istemci 1" "SecureChatConsole\bin\Debug\net10.0-windows\SecureChatConsole.exe" --standard

start "standard Istemci 2" "SecureChatConsole\bin\Debug\net10.0-windows\SecureChatConsole.exe" --standard

exit /b
