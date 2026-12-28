@echo off
rem Runs the Windows build and waits for it. Temp files and the player log stay in the project.
rem
rem Usage:   tools\run-build.cmd <log-name> [game arguments...]
rem Log:     Logs\<log-name>.log
rem
rem Example: tools\run-build.cmd perf1 -gz-perf -gz-seed 1 -gz-duration 70 -gz-report "%CD%\.tmp\perf\run1.json" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
rem
rem Exit code is the game's exit code (0 = no exception and no error was logged).
setlocal
call "%~dp0_env.cmd"

if "%~1"=="" (
  echo Usage: tools\run-build.cmd ^<log-name^> [game arguments...]
  exit /b 2
)
set "GAME_EXE=%ROOT%\Builds\Windows\DeadWayOut.exe"
if not exist "%GAME_EXE%" (
  echo Build not found: %GAME_EXE%
  exit /b 2
)

set "LOGNAME=%~1"
set "ARGS="
:collect
shift
if "%~1"=="" goto run
set ARGS=%ARGS% %1
goto collect

:run
if not exist "%ROOT%\Logs" mkdir "%ROOT%\Logs"
start "" /wait "%GAME_EXE%" -logFile "%ROOT%\Logs\%LOGNAME%.log" %ARGS%
set "RC=%ERRORLEVEL%"
echo Game exit code: %RC%  (log: Logs\%LOGNAME%.log)
endlocal & exit /b %RC%
