@echo off
REM Lanza el backend E3_Smishing con el Python del entorno virtual.
cd /d "%~dp0"
if not exist ".venv\Scripts\python.exe" (
    echo No existe el entorno virtual. Crealo primero:
    echo   python -m venv .venv
    echo   .venv\Scripts\python.exe -m pip install -r requirements.txt
    pause
    exit /b 1
)
echo Servidor E3_Smishing en http://localhost:5000  (Ctrl+C para detener)
".venv\Scripts\python.exe" app.py
pause
