@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion

echo ====================================================================
echo   CAI DAT VTARCH BLOCK STUDIO v7.0 ALL-IN-ONE (AUTOCAD + AI MCP)
echo ====================================================================
echo.

set "SRC_BUNDLE=%~dp0VTARCH.BlockStudio.bundle"
set "DST_BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\VTARCH.BlockStudio.bundle"
set "SRC_RTK=%~dp0RTK.McpBridge.bundle"
set "DST_RTK=%APPDATA%\Autodesk\ApplicationPlugins\RTK.McpBridge.bundle"

if not exist "%SRC_BUNDLE%\Contents\VTARCH.BlockStudio.v70.dll" (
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

echo [1/4] Dang don cac phien ban DLL cu...
for %%F in ("%DST_BUNDLE%\Contents\VTARCH.BlockStudio*.dll") do (
    if /I not "%%~nxF"=="VTARCH.BlockStudio.v70.dll" (
        del /F /Q "%%~fF" 2>nul
        if exist "%%~fF" (
            ren "%%~fF" "%%~nF.bak" 2>nul
        )
    )
)

echo [2/4] Dang cai VTARCH Block Studio v7.0 + AI MCP Server...
copy /Y "%SRC_BUNDLE%\PackageContents.xml" "%DST_BUNDLE%\PackageContents.xml" >nul
copy /Y "%SRC_BUNDLE%\Contents\VTARCH.BlockStudio.v70.dll" "%DST_BUNDLE%\Contents\VTARCH.BlockStudio.v70.dll" >nul
if errorlevel 1 (
    echo.
    echo [CHU Y] File DLL dang bi AutoCAD mo khoa. Hay DONG AutoCAD roi chay lai file nay!
    pause
    exit /b 1
)

xcopy /E /I /Y "%SRC_BUNDLE%\Contents\Templates\*" "%DST_BUNDLE%\Contents\Templates\" >nul
if exist "%SRC_BUNDLE%\Contents\MCP" (
    xcopy /E /I /Y "%SRC_BUNDLE%\Contents\MCP\*" "%DST_BUNDLE%\Contents\MCP\" >nul
)

echo [3/4] Dang cai RTK.AcadBridge (Cau noi AI ve truc tiep trong AutoCAD)...
if exist "%SRC_RTK%" (
    if not exist "%DST_RTK%" mkdir "%DST_RTK%"
    copy /Y "%SRC_RTK%\PackageContents.xml" "%DST_RTK%\PackageContents.xml" >nul
    xcopy /E /I /Y "%SRC_RTK%\Contents\*" "%DST_RTK%\Contents\" >nul
)

echo [4/4] Hoan tat!
echo.
echo ====================================================================
echo   CAI DAT THANH CONG VTARCH BLOCK STUDIO v7.0 ALL-IN-ONE!
echo.
echo   1. Dong va mo lai AutoCAD 2025 / 2026.
echo   2. Go lenh VTSTUDIO (hoac bam tab VTARCH tren Ribbon).
echo   3. De bat AI ve truc tiep trong CAD:
echo      Vao tab [In ^& Tien ich] -^> bam [Cai vao Antigravity (1-Click)]
echo      (hoac [Cai vao Claude Desktop]) -^> mo lai AI la xong!
echo   4. De dung 1-Click sang SketchUp:
echo      Cai file SketchUp_Plugin\VTARCH_SketchUp_Import3D.rbz trong SketchUp.
echo ====================================================================
echo.
pause
