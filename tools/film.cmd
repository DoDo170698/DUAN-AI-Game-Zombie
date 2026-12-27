@echo off
rem Films a walkthrough of the build picture by picture: tools\film.cmd <name> [game options, for example -gz-seed 3]
rem With -gz-view <view> and -gz-duration <seconds> it films a fixed view instead: horde-close, market-wide, holdout, boss, room.
rem The film is smooth even when the machine is busy. Result: .tmp\film\<name>\film.mp4
setlocal
cd /d "%~dp0.."
if "%~1"=="" (echo Usage: tools\film.cmd ^<name^> [game options] & exit /b 2)
set "name=%~1"
set "out=%cd%\.tmp\film\%name%"
set "mode=-gz-walkthrough"
for %%a in (%*) do if /i "%%~a"=="-gz-view" set "mode="
if not exist "%out%" mkdir "%out%"
if exist "%out%\film.mjpeg" del "%out%\film.mjpeg"
call "%~dp0run-build.cmd" film-%name% %mode% -gz-film "%out%" -gz-report "%out%\report.json" -popupwindow -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 %2 %3 %4 %5 %6 %7 %8 %9
if not exist "%out%\film.mjpeg" (echo No film was written, see Logs\film-%name%.log & exit /b 1)
rem veryfast: "slow" needs 2.7 GB of memory, and this film is cut again anyway.
".tools\ffmpeg\bin\ffmpeg.exe" -y -hide_banner -loglevel warning -r 60 -f mjpeg -i "%out%\film.mjpeg" -i "%out%\film.wav" -vf vflip -c:v libx264 -preset veryfast -threads 6 -crf 17 -pix_fmt yuv420p -c:a aac -b:a 192k -shortest -movflags +faststart "%out%\film.mp4"
if errorlevel 1 exit /b 1
rem The raw pictures take about 30 MB per second of film.
del "%out%\film.mjpeg"
exit /b 0
