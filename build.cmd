@echo off
rem Builds the two programs into the "out" folder, using the C# compiler that is part of Windows.
rem   build.cmd           both, then waits for a key (double-click)
rem   build.cmd all       both, without waiting
rem   build.cmd screen    TaskbarMonitor.exe      the numbers in the taskbar
rem   build.cmd cpu       TaskbarMonitorCpu.exe   reads the CPU temperature
setlocal
cd /d "%~dp0"
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%NET%\csc.exe" echo The C# compiler was not found: "%NET%\csc.exe"& set FAILED=1& goto end
if not exist out mkdir out
set FAILED=
if /i not "%~1"=="cpu" call :build TaskbarMonitor app.manifest src /r:System.Drawing.dll /r:System.Windows.Forms.dll "/r:%NET%\WPF\UIAutomationClient.dll" "/r:%NET%\WPF\UIAutomationTypes.dll" "/r:%NET%\WPF\WindowsBase.dll"
if /i not "%~1"=="screen" call :build TaskbarMonitorCpu cpu_helper\app.manifest cpu_helper
if defined FAILED echo Failed. If the program is running, close it and try again.

:end
if "%~1"=="" pause
if defined FAILED exit /b 1
exit /b 0

:build
"%NET%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /codepage:65001 "/out:out\%~1.exe" "/win32manifest:%~2" /r:System.dll /r:System.Core.dll %4 %5 %6 %7 %8 "%~3\*.cs" shared\*.cs
if errorlevel 1 (set FAILED=1) else echo Built: out\%~1.exe
exit /b 0
