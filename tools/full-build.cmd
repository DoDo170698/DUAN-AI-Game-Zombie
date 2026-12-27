@echo off
rem Everything from sources to the game in two Editor starts: content and scenes, then stale light and the Windows player.
rem The Editor must be closed. Logs: Logs\full-content.log and Logs\full-player.log.
rem
rem Usage:   tools\full-build.cmd
setlocal
call "%~dp0unity-batch.cmd" full-content -quit -executeMethod GameZombie.Editor.ProjectBuilder.FullBuildContent
if errorlevel 1 (
  rem A failure after the cache was moved must not leave the user's preference changed.
  if exist "%~dp0..\.cache\gi-preferences.txt" call "%~dp0unity-batch.cmd" bake-restore -quit -executeMethod GameZombie.Editor.EnvBake.RestoreCache
  endlocal & exit /b 1
)
call "%~dp0unity-batch.cmd" full-player -quit -executeMethod GameZombie.Editor.ProjectBuilder.FullBuildPlayer
endlocal & exit /b %ERRORLEVEL%
