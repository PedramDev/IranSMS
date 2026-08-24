@echo off
setlocal

set "SCRIPT=%~dp0Test-Pack-Open-IranSMS-NuGet.ps1"

if not exist "%SCRIPT%" (
    echo.
    echo FAIL ^| PowerShell script not found:
    echo %SCRIPT%
    echo.
    echo Put both files in the same folder and try again.
    echo.
    pause
    exit /b 1
)

where pwsh.exe >nul 2>&1
if errorlevel 1 (
    echo.
    echo FAIL ^| PowerShell 7 ^(pwsh.exe^) was not found.
    echo.
    pause
    exit /b 1
)

echo.
echo IranSMS NuGet Build
echo =====================================
echo.

pwsh.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
set "RC=%ERRORLEVEL%"

echo.
if "%RC%"=="0" (
    echo PASS ^| NuGet workflow completed successfully.
) else (
    echo FAIL ^| NuGet workflow exit code: %RC%
)

echo.
pause
exit /b %RC%
