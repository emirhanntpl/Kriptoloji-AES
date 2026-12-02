
@echo off
cd /d "%~dp0"

echo Eski uygulamalar kapatiliyor...

taskkill /IM ChatServer.exe /F >nul 2>&1
taskkill /IM ChatClient.exe /F >nul 2>&1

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

echo Istemciler baslatiliyor...

start "Client 1" dotnet run --no-build --project ChatClient/ChatClient.csproj

start "Client 2" dotnet run --no-build --project ChatClient/ChatClient.csproj

exit /b
