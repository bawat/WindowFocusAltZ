@echo off
echo WindowRestore Log Viewer
echo ========================
echo.

set "LOGFILE=bin\Release\net8.0-windows\WindowRestore_Debug.log"

if exist "%LOGFILE%" (
    echo Log file location:
    echo %CD%\%LOGFILE%
    echo.
    echo Opening log file...
    start notepad "%LOGFILE%"
) else (
    echo Log file not found at:
    echo %CD%\%LOGFILE%
    echo.
    echo The log file will be created when you run WindowRestore.
    echo.
    echo To create it now, run: run.bat
)

echo.
pause
