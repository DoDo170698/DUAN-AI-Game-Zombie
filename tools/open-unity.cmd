@echo off
rem Opens this project in the Unity Editor with all caches kept inside the project folder.
call "%~dp0_env.cmd"

if not exist "%UNITY_EXE%" (
  echo Unity Editor not found: %UNITY_EXE%
  echo Edit UNITY_EXE in tools\_env.cmd.
  pause
  exit /b 1
)

start "" "%UNITY_EXE%" -projectPath "%ROOT%"
