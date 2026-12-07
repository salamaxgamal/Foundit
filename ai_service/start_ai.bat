@echo off
setlocal
cd /d "%~dp0"
set "HF_HOME=%~dp0model_cache"

where py >nul 2>nul
if errorlevel 1 (
    echo Python Launcher was not found. Install Python 3.11 or newer, then run this file again.
    pause
    exit /b 1
)

if not exist ".venv\Scripts\python.exe" (
    py -3.11 -m venv .venv
    if errorlevel 1 goto failed
)

call ".venv\Scripts\activate.bat"
if errorlevel 1 goto failed

if not exist ".dependencies-installed-v2" (
    python -m pip install --upgrade pip
    if errorlevel 1 goto failed
    python -m pip install torch --index-url https://download.pytorch.org/whl/cpu
    if errorlevel 1 goto failed
    python -m pip install grpcio
    if errorlevel 1 goto failed
    python -m pip install -r requirements.txt
    if errorlevel 1 goto failed
    echo ready>.dependencies-installed-v2
)

echo Starting FindIt AI. First start downloads the CLIP model weights and can take a while.
python -m uvicorn main:app --host 127.0.0.1 --port 8000
goto finished

:failed
echo AI setup failed. Check your internet connection and Python installation.
pause

:finished
endlocal
