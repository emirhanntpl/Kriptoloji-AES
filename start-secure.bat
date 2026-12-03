
@echo off
cd /d "%~dp0"

echo Eski uygulamalar kapatiliyor...

taskkill /IM ChatServer.exe /F >nul 2>&1
taskkill /IM ChatClient.exe /F >nul 2>&1
taskkill /IM SecureChatConsole.exe /F >nul 2>&1
taskkill /IM ChatServerTest.exe /F >nul 2>&1

timeout /t 2 /nobreak >nul

echo Proje derleniyor...

dotnet build cryptology.sln

if errorlevel 1 (
    echo Derleme basarisiz.
    pause
    exit /b 1
)

echo Sunucu baslatiliyor...

start "ChatServer" cmd /k dotnet run --no-build --project ChatServer/ChatServer.csproj

timeout /t 3 /nobreak >nul

echo Guvenli istemci arayuzleri baslatiliyor...

start "Guvenli Istemci 1" "SecureChatConsole\bin\Debug\net10.0-windows\SecureChatConsole.exe"

start "Guvenli Istemci 2" "SecureChatConsole\bin\Debug\net10.0-windows\SecureChatConsole.exe"

exit /b
