@echo off
call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "%~dp0"
if not exist netze mkdir netze
cl /nologo /O2 /LD /EHsc /MT qem.cpp /Fo:netze\ /Fe:netze\qem.dll || exit /b 1
