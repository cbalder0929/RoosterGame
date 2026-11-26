@echo off
setlocal
cd /d "%~dp0"

git --version >nul 2>&1
if errorlevel 1 (
    echo Git is required. Install Git for Windows, then run this launcher again.
    goto failed
)

if not exist ".git" (
    git init -b main
    if errorlevel 1 goto failed
)

git remote get-url origin >nul 2>&1
if errorlevel 1 (
    git remote add origin https://github.com/cbalder0929/RoosterGame.git
) else (
    git remote set-url origin https://github.com/cbalder0929/RoosterGame.git
)
if errorlevel 1 goto failed

git add -- .gitignore .config Code Content Preview Tools Program.cs RoosterLevel.csproj README.md "Run Game.cmd" "Push to GitHub.cmd" asset_manifest.json "Embroidered Rooster Walking Sprite Sheet.png"
if errorlevel 1 goto failed

git diff --cached --quiet
if errorlevel 1 (
    git commit -m "Add playable MonoGame rooster level"
    if errorlevel 1 goto failed
)

git push -u origin HEAD:main
if errorlevel 1 goto failed

echo.
echo Pushed to https://github.com/cbalder0929/RoosterGame
pause
exit /b 0

:failed
echo.
echo The push did not complete. Review the Git error above.
pause
exit /b 1
