@echo off
setlocal
cd /d "%~dp0"
title Building PinStart

rem The C# compiler that ships with Windows (.NET Framework 4.x). Nothing to install.
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FW%\csc.exe" (
  echo Could not find the .NET Framework 4 compiler ^(csc.exe^).
  goto fail
)
if not exist "%FW%\WPF\PresentationFramework.dll" (
  echo Could not find WPF in "%FW%\WPF".
  goto fail
)

rem Close running copies so the .exe files can be replaced. Remember if the agent was running.
set AGENT_WAS_RUNNING=
tasklist /fi "imagename eq PinStartAgent.exe" 2>nul | find /i "PinStartAgent.exe" >nul && set AGENT_WAS_RUNNING=1
taskkill /im PinStart.exe /f >nul 2>&1
taskkill /im PinStartAgent.exe /f >nul 2>&1
ping -n 2 127.0.0.1 >nul

set "CSC="%FW%\csc.exe" -nologo -optimize+ -codepage:65001 -target:winexe -platform:anycpu -win32icon:PinStart.ico -win32manifest:PinStart.manifest"

echo Building PinStartAgent.exe ...
%CSC% -out:PinStartAgent.exe -r:System.Runtime.Serialization.dll src\Common.cs src\Agent.cs
if errorlevel 1 goto fail

echo Building PinStart.exe ...
%CSC% -out:PinStart.exe -resource:PinStart.ico,PinStart.ico -lib:"%FW%\WPF" ^
  -r:PresentationFramework.dll -r:PresentationCore.dll -r:WindowsBase.dll -r:System.Xaml.dll ^
  -r:System.Runtime.Serialization.dll src\Common.cs src\Styles.cs src\App.cs
if errorlevel 1 goto fail

if defined AGENT_WAS_RUNNING start "" "%~dp0PinStartAgent.exe"

echo.
echo Done. Run PinStart.exe to choose your pins and switch the agent on.
echo.
pause
exit /b 0

:fail
echo.
echo Build failed.
pause
exit /b 1
