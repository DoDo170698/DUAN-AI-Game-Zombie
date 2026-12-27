@echo off
rem Bakes the light of every scene whose inputs changed (about 10 minutes on a GTX 1660 SUPER).
rem Unity reads the folder of its light cache only at start and keeps it in user-wide preferences, so this takes three
rem starts: point the cache into .cache\gi of this project, bake, put the old preference back. The Editor must be closed.
rem
rem Usage:   tools\bake-lighting.cmd
setlocal
call "%~dp0unity-batch.cmd" bake-cache -quit -executeMethod GameZombie.Editor.EnvBake.UseLocalCache
if errorlevel 1 exit /b 1
call "%~dp0unity-batch.cmd" bake -quit -executeMethod GameZombie.Editor.ProjectBuilder.BakeLighting
set "BAKED=%ERRORLEVEL%"
call "%~dp0unity-batch.cmd" bake-restore -quit -executeMethod GameZombie.Editor.EnvBake.RestoreCache
endlocal & exit /b %BAKED%
