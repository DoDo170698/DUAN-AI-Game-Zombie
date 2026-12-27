@echo off
rem Runs the Unity Editor in batch mode on this project and waits for it to finish.
rem Caches stay inside the project folder (see _env.cmd). The Editor GUI must be closed.
rem
rem Usage:   tools\unity-batch.cmd <log-name> [unity arguments...]
rem Log:     Logs\<log-name>.log
rem
rem Examples:
rem   Compile check:   tools\unity-batch.cmd compile -quit
rem   EditMode tests:  tools\unity-batch.cmd editmode -runTests -testPlatform EditMode -testResults "%CD%\.tmp\test-results\editmode.xml" -perfTestResults "%CD%\.tmp\test-results\perf-editmode.json"
if exist "%~dp0..\.tmp\locks\skip-%~1" echo Skipped, .tmp\locks\skip-%~1 exists& exit /b 9                                                                                                            
rem   Static method:   tools\unity-batch.cmd build -quit -executeMethod Namespace.Class.Method
rem
rem Without -perfTestResults the performance test package writes TestResults.xml to AppData on drive C.
rem Do not pass -quit together with -runTests. Exit code is Unity's exit code (0 = success).
setlocal
call "%~dp0_env.cmd"

if "%~1"=="" (
  echo Usage: tools\unity-batch.cmd ^<log-name^> [unity arguments...]
  exit /b 2
)
if not exist "%UNITY_EXE%" (
  echo Unity Editor not found: %UNITY_EXE%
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
if not exist "%ROOT%\.tmp\test-results" mkdir "%ROOT%\.tmp\test-results"
start "" /wait "%UNITY_EXE%" -batchmode -projectPath "%ROOT%" -logFile "%ROOT%\Logs\%LOGNAME%.log" %ARGS%
set "RC=%ERRORLEVEL%"
echo Unity exit code: %RC%  (log: Logs\%LOGNAME%.log)
endlocal & exit /b %RC%
