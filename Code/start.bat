@echo off
setlocal

where dotnet >nul 2>&1
if errorlevel 1 (
    echo Error: dotnet SDK was not found in PATH.
    pause
    exit /b 1
)

where npm.cmd >nul 2>&1
if errorlevel 1 (
    echo Error: Node.js and npm were not found in PATH.
    pause
    exit /b 1
)

if not exist "%~dp0frontend\node_modules\vite" (
    echo Error: frontend dependencies are missing.
    echo Run: cd /d "%~dp0frontend" ^&^& npm install
    pause
    exit /b 1
)

start "Food Safety - Backend" /d "%~dp0backend" cmd /k "dotnet run --launch-profile http"
start "Food Safety - Frontend" /d "%~dp0frontend" cmd /k "npm run dev"

echo Starting backend: http://localhost:5052
echo Starting frontend: http://localhost:5173
echo Close the two service windows to stop them.
endlocal
