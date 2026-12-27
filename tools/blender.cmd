@echo off
rem Runs the project's portable Blender (4.5 LTS, in .tools\blender).
rem Settings stay in .tools\blender\portable and temp files in .tmp\sys (see _env.cmd).
rem Scripts embedded in .blend files never run automatically (--disable-autoexec).
rem
rem Usage:   tools\blender.cmd [blender arguments...]
rem
rem Examples:
rem   Version:        tools\blender.cmd --version
rem   Run a script:   tools\blender.cmd -b --factory-startup --python tools\blender\some_script.py -- <script args>
rem
rem Exit code is Blender's exit code. A Python error only fails the run if --python-exit-code is passed.
setlocal
call "%~dp0_env.cmd"

set "BLENDER_EXE=%ROOT%\.tools\blender\blender.exe"
if not exist "%BLENDER_EXE%" (
  echo Blender not found: %BLENDER_EXE%
  exit /b 2
)
set "BLENDER_USER_RESOURCES=%ROOT%\.tools\blender\portable"

"%BLENDER_EXE%" --disable-autoexec %*
set "RC=%ERRORLEVEL%"
endlocal & exit /b %RC%
