@echo off
chcp 65001 >nul
echo ========================================================
echo   GO CAI DAT VTARCH BLOCK STUDIO
echo ========================================================
echo.
set "DST_BUNDLE=%APPDATA%\Autodesk\ApplicationPlugins\VTARCH.BlockStudio.bundle"

if exist "%DST_BUNDLE%" (
    rmdir /S /Q "%DST_BUNDLE%" 2>nul
    if exist "%DST_BUNDLE%" (
        echo [CHU Y] Hay dong AutoCAD truoc khi go cai dat!
    ) else (
        echo Da go bo VTARCH Block Studio thanh cong!
    )
) else (
    echo Khong tim thay VTARCH Block Studio tren may nay.
)
echo.
pause
