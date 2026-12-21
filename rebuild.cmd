@echo off
setlocal

set "DOTNET=%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\Microsoft\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"

taskkill /im Islet.exe >nul 2>&1
ping -n 3 127.0.0.1 >nul
taskkill /im Islet.exe /f >nul 2>&1
taskkill /im DynamicIsland.exe /f >nul 2>&1
ping -n 2 127.0.0.1 >nul

echo Building...
"%DOTNET%" publish "%~dp0DynamicIsland.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o "%~dp0dist" -nologo -v q
if errorlevel 1 (
    echo.
    echo Build failed - see the errors above.
    pause
    exit /b 1
)

start "" "%~dp0dist\Islet.exe"
echo Done - the island has been restarted.
