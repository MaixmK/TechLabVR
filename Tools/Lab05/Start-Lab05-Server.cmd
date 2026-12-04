@echo off
cd /d "%~dp0"
py -3 --version >nul 2>&1
if not errorlevel 1 (
    py -3 -u server.py
    goto end
)
python --version >nul 2>&1
if not errorlevel 1 (
    python -u server.py
    goto end
)
echo Python 3 is required. Install it from https://www.python.org/downloads/ and try again.
:end
pause
