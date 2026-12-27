@echo off
rem Starts the game for a person to play. The log stays in Logs\play.log instead of the user profile on drive C.
rem
rem Usage:   double-click, or tools\play.cmd [game arguments...]
setlocal
for %%I in ("%~dp0..") do set "ROOT=%%~fI"
set "GAME_EXE=%ROOT%\Builds\Windows\GameZombie.exe"
if not exist "%GAME_EXE%" (
  echo Build not found: %GAME_EXE%
  echo Run tools\full-build.cmd first.
  pause
  exit /b 2
)
if not exist "%ROOT%\Logs" mkdir "%ROOT%\Logs"
rem Unity remembers the window of the last run, and the test runs use small windows on any screen. Ask for the main screen, full size.
set "SCREEN_ARGS=-monitor 1 -screen-fullscreen 1"
for /f "tokens=1,2" %%a in ('powershell -NoProfile -Command "Add-Type -A System.Windows.Forms; $b=[Windows.Forms.Screen]::PrimaryScreen.Bounds; Write-Output ('{0} {1}' -f $b.Width,$b.Height)" 2^>nul') do set "SCREEN_ARGS=%SCREEN_ARGS% -screen-width %%a -screen-height %%b"
start "" "%GAME_EXE%" -logFile "%ROOT%\Logs\play.log" %SCREEN_ARGS% %*
endlocal
