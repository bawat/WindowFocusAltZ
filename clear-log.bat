@echo off
echo Clearing WindowRestore Log File
echo ================================
echo.

set "LOGFILE=bin\Release\net8.0-windows\WindowRestore_Debug.log"

if exist "%LOGFILE%" (
    del "%LOGFILE%"
    echo Log file deleted successfully!
    echo Location was: %CD%\%LOGFILE%
) else (
    echo No log file found to delete.
    echo Looking for: %CD%\%LOGFILE%
)

echo.
echo The log will be recreated when you next run WindowRestore.
echo.
pause
