@echo off
rem Baut eine einzelne EXE mit dem C#-Compiler, der in Windows enthalten ist (C# 5).
rem Oberflaeche (ui) und WebView2 (lib) stecken danach in der EXE.
rem Optional: build.cmd ZIELORDNER (dann ohne Pause am Ende)
setlocal
pushd "%~dp0"
set OUT=%~1
if "%OUT%"=="" set OUT=bin
if not exist "%OUT%" mkdir "%OUT%"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ ^
  "/out:%OUT%\Roblox Account Manager.exe" /win32manifest:src\app.manifest /win32icon:src\app.ico ^
  /resource:ui\index.html,ui/index.html /resource:ui\app.css,ui/app.css /resource:ui\app.js,ui/app.js /resource:ui\lang.js,ui/lang.js ^
  /resource:lib\Microsoft.Web.WebView2.Core.dll,lib/Microsoft.Web.WebView2.Core.dll ^
  /resource:lib\Microsoft.Web.WebView2.WinForms.dll,lib/Microsoft.Web.WebView2.WinForms.dll ^
  /resource:lib\WebView2Loader.dll,lib/WebView2Loader.dll ^
  /r:System.Web.Extensions.dll /r:lib\Microsoft.Web.WebView2.Core.dll /r:lib\Microsoft.Web.WebView2.WinForms.dll src\*.cs
set ERR=%ERRORLEVEL%
if %ERR%==0 (echo Fertig: %OUT%\Roblox Account Manager.exe) else echo Build fehlgeschlagen. Laeuft die App noch, auch unten rechts im Infobereich?
popd
if "%~1"=="" pause
exit /b %ERR%
