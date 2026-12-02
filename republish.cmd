@echo off
rem Builds TestMachine from the EpsilonCombatEngine folder next to this one and puts the result in "machine",
rem which is the copy the bot runs. Double-click it, or run it from a terminal.
rem
rem The bot itself can stay up: it starts the new copy for the next /play. A fight in progress can't,
rem since its TestMachine holds the old files open, so this stops and says so if one is running.
rem Only a TestMachine started from "machine" counts. One run from the engine's own folder, as when
rem scenarios are being tried there, holds none of these files open.
setlocal
cd /d "%~dp0"
set "ENGINE=..\EpsilonCombatEngine"

if not exist "%ENGINE%\TestMachine\TestMachine.csproj" (
    echo There is no TestMachine at %ENGINE%\TestMachine. This expects the two repositories side by side.
    goto failed
)

powershell -NoProfile -Command "if (Get-Process TestMachine -ErrorAction SilentlyContinue | Where-Object { $_.Path -like (Join-Path (Get-Location) 'machine\*') }) { exit 1 }"
if errorlevel 1 (
    echo The bot's TestMachine is running: a fight is in progress.
    echo Wait for it to end, or stop it with /stop in Discord, and run this again.
    goto failed
)

echo Building TestMachine from %ENGINE% as it is on disk now, committed or not...
dotnet publish "%ENGINE%\TestMachine" -c Release -o machine --nologo -v q -clp:NoSummary
if errorlevel 1 (
    echo.
    echo The build failed, with the reason above. The copy in "machine" may be part old and part new: fix the build and run this again before anyone plays.
    goto failed
)

echo.
rem The date of the program's own file is the proof: it is only written when the build made a new one
for %%F in (machine\TestMachine.dll) do echo Done. The bot's copy was built %%~tF.
echo The next /play uses it. The bot doesn't need restarting.
if /I not "%~1"=="--no-pause" pause
exit /b 0

:failed
if /I not "%~1"=="--no-pause" pause
exit /b 1
