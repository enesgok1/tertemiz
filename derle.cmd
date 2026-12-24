@echo off
rem Tertemiz.exe'yi yeniden uretir. Asil is araclar\derle.ps1 dosyasinda: cmd, Turkce harfli satirlarda yerini kaybediyor.
rem
rem   derle.cmd              kucuk surum, .NET 10 kurulu bilgisayarda calisir
rem   derle.cmd -TekBasina   buyuk surum, .NET kurulu olmayan bilgisayarda da calisir
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0araclar\derle.ps1" %*
set "SONUC=%errorlevel%"
echo.
pause
exit /b %SONUC%
