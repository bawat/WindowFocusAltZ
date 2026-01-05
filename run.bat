@echo off
echo Starting WindowRestore...
echo.

if exist "bin\Release\net8.0-windows\WindowRestore.exe" (
    start "" "bin\Release\net8.0-windows\WindowRestore.exe"
    echo WindowRestore is now running in the system tray.
    echo.
    echo Press Alt+Z to restore previous window order
    echo Press Ctrl+Shift+Z to show debug info
    echo Right-click the tray icon to exit
) else (
    echo ERROR: WindowRestore.exe not found!
    echo Please run build.bat first to build the application.
    pause
    exit /b 1
)

timeout /t 3
