@echo off
chcp 65001 >nul
dotnet publish "%~dp0DesktopCountdown.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish"
echo.
echo 输出：%~dp0publish\DesktopCountdown.exe
pause
