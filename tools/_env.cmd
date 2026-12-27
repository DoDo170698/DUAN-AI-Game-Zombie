@echo off
rem Shared environment for this project. Keeps every cache inside the project folder
rem (drive D:) instead of the user profile on C:. Called by the other scripts in tools\.

for %%I in ("%~dp0..") do set "ROOT=%%~fI"

rem The Editor: UNITY_EXE from outside wins, then the folder of the first machine, then the place where Unity Hub installs it.
if not defined UNITY_EXE set "UNITY_EXE=D:\PNN-Unity\6000.6.6f1\Editor\Unity.exe"
if not exist "%UNITY_EXE%" if exist "%ProgramFiles%\Unity\Hub\Editor\6000.6.6f1\Editor\Unity.exe" set "UNITY_EXE=%ProgramFiles%\Unity\Hub\Editor\6000.6.6f1\Editor\Unity.exe"

rem Unity Package Manager global cache and Asset Store downloads
set "UPM_CACHE_ROOT=%ROOT%\.cache\upm"
set "ASSETSTORE_CACHE_PATH=%ROOT%\.cache\asset-store"

rem Unity script-compile cache (Bee) and process temp files
set "BEE_CACHE_DIRECTORY=%ROOT%\.cache\bee"
if not exist "%ROOT%\.tmp\sys" mkdir "%ROOT%\.tmp\sys"
set "TEMP=%ROOT%\.tmp\sys"
set "TMP=%ROOT%\.tmp\sys"

rem uv (runs the MCP for Unity server): caches, tools, and use the installed Python
set "UV_CACHE_DIR=%ROOT%\.cache\uv"
set "UV_TOOL_DIR=%ROOT%\.cache\uv-tools"
set "UV_PYTHON_INSTALL_DIR=%ROOT%\.cache\uv-python"
set "UV_PYTHON_PREFERENCE=only-system"

rem MCP for Unity: no usage data sent
set "DISABLE_TELEMETRY=1"
set "UNITY_MCP_DISABLE_TELEMETRY=1"

set "PATH=%ROOT%\.tools\uv;%PATH%"
