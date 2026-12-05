@echo off
setlocal
cd /d "%~dp0"

where python >nul 2>nul
if errorlevel 1 (
    echo Python was not found. Install Python 3.11 or newer, then run this file again.
    pause
    exit /b 1
)

if not exist ".venv\Scripts\python.exe" (
    python -m venv .venv
    if errorlevel 1 goto failed
)

call ".venv\Scripts\activate.bat"
if errorlevel 1 goto failed

if not exist ".dependencies-installed" (
    python -m pip install --upgrade pip
    if errorlevel 1 goto failed
    python -m pip install torch --index-url https://download.pytorch.org/whl/cpu
    if errorlevel 1 goto failed
    python -m pip install -r requirements.txt
    if errorlevel 1 goto failed
    echo ready>.dependencies-installed
)

echo Starting FindIt AI. First start downloads the CLIP model weights and can take a while.
set HF_HOME=%~dp0model_cache
python -m uvicorn main:app --host 127.0.0.1 --port 8000
goto finished

:failed
echo AI setup failed. Check your internet connection and Python installation.
pause

:finished
endlocal
