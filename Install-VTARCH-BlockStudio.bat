@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion

echo ========================================================
echo   CAI DAT VTARCH BLOCK STUDIO v6.6 CHO AUTOCAD 2025/2026
echo ========================================================
echo.

set "SRC_BUNDLE=%~dp0VTARCH.BlockStudio.bundle"
set "DST_BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\VTARCH.BlockStudio.bundle"

if not exist "%SRC_BUNDLE%\Contents\VTARCH.BlockStudio.v66.dll" (
    echo [LOI] Khong tim thay file plugin trong "%SRC_BUNDLE%".
    echo Hay giai nen toan bo file ZIP truoc khi chay!
    pause
    exit /b 1
)

if not exist "%APPDATA%\Autodesk\ApplicationPlugins" (
    mkdir "%APPDATA%\Autodesk\ApplicationPlugins"
)

if not exist "%DST_BUNDLE%\Contents" (
    mkdir "%DST_BUNDLE%\Contents"
)

echo [1/3] Dang don cac phien ban DLL cu...
for %%F in ("%DST_BUNDLE%\Contents\VTARCH.BlockStudio*.dll") do (
    if /I not "%%~nxF"=="VTARCH.BlockStudio.v66.dll" (
        del /F /Q "%%~fF" 2>nul
        if exist "%%~fF" (
            ren "%%~fF" "%%~nF.bak" 2>nul
        )
    )
)

echo [2/3] Dang copy VTARCH Block Studio v6.6 vao AutoCAD Autoloader...
copy /Y "%SRC_BUNDLE%\PackageContents.xml" "%DST_BUNDLE%\PackageContents.xml" >nul
copy /Y "%SRC_BUNDLE%\Contents\VTARCH.BlockStudio.v66.dll" "%DST_BUNDLE%\Contents\VTARCH.BlockStudio.v66.dll" >nul
if errorlevel 1 (
    echo.
    echo [CHU Y] File DLL dang bi AutoCAD mo khoa. Hay DONG AutoCAD roi chay lai file nay!
    pause
    exit /b 1
)

if not exist "%DST_BUNDLE%\Contents\Templates\Doors" (
    mkdir "%DST_BUNDLE%\Contents\Templates\Doors"
)
xcopy /E /I /Y "%SRC_BUNDLE%\Contents\Templates\*" "%DST_BUNDLE%\Contents\Templates\" >nul

echo [3/3] Hoan tat!
echo.
echo ========================================================
echo   CAI DAT THANH CONG VTARCH BLOCK STUDIO v6.6!
echo   1. Dong va mo lai AutoCAD 2025 / 2026.
echo   2. Go lenh VTSTUDIO (hoac bam tab VTARCH tren Ribbon).
echo ========================================================
echo.
pause
