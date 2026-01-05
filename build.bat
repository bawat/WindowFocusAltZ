@echo off
echo Building WindowRestore...
echo.

REM Try to find dotnet.exe
set "DOTNET_EXE=dotnet"

REM Check common installation paths if dotnet not in PATH
where dotnet >nul 2>&1
if errorlevel 1 (
    if exist "C:\Program Files\dotnet\dotnet.exe" (
        set "DOTNET_EXE=C:\Program Files\dotnet\dotnet.exe"
        echo Found .NET at: C:\Program Files\dotnet\
    ) else if exist "C:\Program Files (x86)\dotnet\dotnet.exe" (
        set "DOTNET_EXE=C:\Program Files (x86)\dotnet\dotnet.exe"
        echo Found .NET at: C:\Program Files (x86)\dotnet\
    ) else (
        echo ERROR: .NET SDK is not installed
        echo Please install .NET 8.0 SDK or later from:
        echo https://dotnet.microsoft.com/download
        pause
        exit /b 1
    )
)

echo Found .NET SDK version:
"%DOTNET_EXE%" --version
echo.

REM Build the project
echo Building project...
"%DOTNET_EXE%" build -c Release

if errorlevel 1 (
    echo.
    echo BUILD FAILED!
    echo Check the errors above.
    pause
    exit /b 1
)

echo.
echo BUILD SUCCESSFUL!
echo.
echo Executable location:
echo %CD%\bin\Release\net8.0-windows\WindowRestore.exe
echo.

REM Check if executable exists
if exist "bin\Release\net8.0-windows\WindowRestore.exe" (
    echo The application has been built successfully.
    echo You can run it from the location above.
    echo.
    choice /C YN /M "Do you want to run it now"
    if errorlevel 2 goto end
    if errorlevel 1 start "" "bin\Release\net8.0-windows\WindowRestore.exe"
) else (
    echo Warning: Executable not found at expected location.
)

:end
echo.
pause
