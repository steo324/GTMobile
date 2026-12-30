@echo off
setlocal
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "%~dp0"
if not exist out mkdir out
cl /nologo /LD /O2 /EHsc /MT /W3 MozaFFB.cpp /Fo:out\ /Fe:out\MozaFFB.dll dinput8.lib dxguid.lib user32.lib || exit /b 1
set DEST=%~dp0..\Assets\Plugins\x86_64
if exist "%~dp0..\Assets" (
  if not exist "%DEST%" mkdir "%DEST%"
  copy /y out\MozaFFB.dll "%DEST%\MozaFFB.dll" >nul
)
echo OK
