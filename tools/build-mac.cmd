@echo off
rem The macOS version, built on Windows: one app for Intel and Apple processors, signed and packed as Release\GameZombie-<version>-macOS.zip.
rem The Editor must be closed and the content built (tools\full-build.cmd does it).
rem Needs the Editor module "Mac Build Support (Mono)", and rcodesign from: python -I tools\get-tools.py rcodesign
rem
rem Usage:   tools\build-mac.cmd
rem Log:     Logs\mac-player.log
setlocal
call "%~dp0unity-batch.cmd" mac-player -quit -buildTarget OSXUniversal -executeMethod GameZombie.Editor.PlayerBuilder.BuildMac
set "RC=%ERRORLEVEL%"
rem Back to Windows, otherwise the next start of the Editor stands on macOS and tools\full-build.cmd has to switch first.
call "%~dp0unity-batch.cmd" mac-back -quit -buildTarget Win64
if not "%RC%"=="0" endlocal & exit /b %RC%
python -X utf8 -I "%~dp0pack-mac.py"
endlocal & exit /b %ERRORLEVEL%
