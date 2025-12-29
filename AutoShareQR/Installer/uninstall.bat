@echo off
:: AutoShareQR - Context Menu Uninstaller
:: Run this script as Administrator

echo ============================================
echo   AutoShareQR - Context Menu Uninstaller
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

echo Removing context menu entries...
echo.

:: Remove from file context menu
echo Removing from file context menu...
reg delete "HKEY_CLASSES_ROOT\*\shell\ShareViaQR" /f >nul 2>&1
echo   [OK] File context menu removed

:: Remove from folder context menu
echo Removing from folder context menu...
reg delete "HKEY_CLASSES_ROOT\Directory\shell\ShareViaQR" /f >nul 2>&1
echo   [OK] Folder context menu removed

:: Remove from folder background context menu
echo Removing from folder background context menu...
reg delete "HKEY_CLASSES_ROOT\Directory\Background\shell\ShareViaQR" /f >nul 2>&1
echo   [OK] Folder background context menu removed

echo.
echo ============================================
echo   Uninstallation Complete!
echo ============================================
echo.
echo The "Share via QR" context menu has been removed.
echo.
echo You can safely delete the AutoShareQR folder now.
echo.
pause
