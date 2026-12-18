@echo off
setlocal
cd /d "%~dp0"
echo.
echo  === NovaLLM.exe keszitese ===
echo.
dotnet publish NovaLLM\NovaLLM.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
if errorlevel 1 goto fail
echo.
echo  Kesz! Itt van:  %~dp0dist\NovaLLM.exe
echo.
pause
exit /b 0

:fail
echo.
echo  Hiba tortent. Gorgess feljebb a reszletekert.
echo.
pause
exit /b 1
