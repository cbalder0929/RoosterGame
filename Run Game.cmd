@echo off
setlocal
set "gameExe=%~dp0bin\Debug\net8.0\RoosterLevel.exe"
if not exist "%gameExe%" (
    echo The game needs to be built first.
    echo Open this folder in a terminal and run: dotnet build RoosterLevel.csproj
    pause
    exit /b 1
)
start "" /D "%~dp0bin\Debug\net8.0" "%gameExe%"
