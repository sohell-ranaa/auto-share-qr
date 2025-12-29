@echo off
:: AutoShareQR - Context Menu Installer
:: Run this script as Administrator

echo ============================================
echo   AutoShareQR - Context Menu Installer
echo ============================================
echo.

:: Check for admin rights
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: This script requires Administrator privileges.
    echo Please right-click and select "Run as administrator"
    echo.
    pause
    exit /b 1
)

:: Get the directory where the script is located
set "SCRIPT_DIR=%~dp0"
set "EXE_PATH=%SCRIPT_DIR%AutoShareQR.exe"

:: Check if exe exists
if not exist "%EXE_PATH%" (
    echo ERROR: AutoShareQR.exe not found in:
    echo %SCRIPT_DIR%
    echo.
    echo Please ensure AutoShareQR.exe is in the same folder as this script.
    echo.
    pause
    exit /b 1
)

echo Installing context menu entries...
echo.

:: Add to file context menu (for all files)
echo Adding "Share via QR" to file context menu...
reg add "HKEY_CLASSES_ROOT\*\shell\ShareViaQR" /ve /d "Share via QR" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\*\shell\ShareViaQR" /v "Icon" /d "\"%EXE_PATH%\"" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\*\shell\ShareViaQR\command" /ve /d "\"%EXE_PATH%\" \"%%1\"" /f >nul 2>&1

if %errorLevel% neq 0 (
    echo ERROR: Failed to add file context menu entry.
    pause
    exit /b 1
)
echo   [OK] File context menu added

:: Add to folder context menu
echo Adding "Share via QR" to folder context menu...
reg add "HKEY_CLASSES_ROOT\Directory\shell\ShareViaQR" /ve /d "Share via QR" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\Directory\shell\ShareViaQR" /v "Icon" /d "\"%EXE_PATH%\"" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\Directory\shell\ShareViaQR\command" /ve /d "\"%EXE_PATH%\" \"%%1\"" /f >nul 2>&1

if %errorLevel% neq 0 (
    echo ERROR: Failed to add folder context menu entry.
    pause
    exit /b 1
)
echo   [OK] Folder context menu added

:: Add to folder background context menu (right-click in empty space)
echo Adding "Share via QR" to folder background context menu...
reg add "HKEY_CLASSES_ROOT\Directory\Background\shell\ShareViaQR" /ve /d "Share via QR" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\Directory\Background\shell\ShareViaQR" /v "Icon" /d "\"%EXE_PATH%\"" /f >nul 2>&1
reg add "HKEY_CLASSES_ROOT\Directory\Background\shell\ShareViaQR\command" /ve /d "\"%EXE_PATH%\" \"%%V\"" /f >nul 2>&1

echo   [OK] Folder background context menu added

echo.
echo ============================================
echo   Installation Complete!
echo ============================================
echo.
echo You can now right-click on any file or folder
echo and select "Share via QR" to share it.
echo.
echo NOTE: The first time you use this, it may need
echo to download cloudflared.exe (~30MB). This is
echo a one-time download.
echo.
echo To uninstall, run uninstall.bat as Administrator.
echo.
pause
