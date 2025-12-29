@echo off
:: AutoShareQR Build Script
:: Requires .NET 8 SDK installed

echo ============================================
echo   AutoShareQR - Build Script
echo ============================================
echo.

:: Check if dotnet is available
where dotnet >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: .NET SDK not found.
    echo Please install .NET 8 SDK from:
    echo https://dotnet.microsoft.com/download/dotnet/8.0
    echo.
    pause
    exit /b 1
)

echo Building AutoShareQR...
echo.

cd /d "%~dp0AutoShareQR"

:: Restore packages
echo [1/3] Restoring NuGet packages...
dotnet restore

if %errorLevel% neq 0 (
    echo ERROR: Failed to restore packages.
    pause
    exit /b 1
)

:: Build
echo [2/3] Building...
dotnet build -c Release

if %errorLevel% neq 0 (
    echo ERROR: Build failed.
    pause
    exit /b 1
)

:: Publish as single file
echo [3/3] Publishing single-file executable...
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "..\Installer"

if %errorLevel% neq 0 (
    echo ERROR: Publish failed.
    pause
    exit /b 1
)

echo.
echo ============================================
echo   Build Complete!
echo ============================================
echo.
echo Output files are in the "Installer" folder:
echo   - AutoShareQR.exe
echo   - install.bat
echo   - uninstall.bat
echo.
echo To install:
echo   1. Copy the Installer folder to desired location
echo   2. Run install.bat as Administrator
echo.
pause
