@echo off
rem Builds one zombie body: LOD FBX, atlas textures, JSON report, re-import check, preview images.
rem Everything is written to a work folder first; the accepted files are replaced only when every step passed.
rem Stops at the first failing step and returns its exit code.
rem
rem Usage:   tools\blender\zombie-lod.cmd <Name> --input <model.fbx|.glb|.gltf> [--textures <folder>] [options]
rem Example: tools\blender\zombie-lod.cmd Zombie_A --input .tmp\asset-staging\extracted\x\scene.gltf --textures .tmp\asset-staging\extracted\x
rem Options: tools\blender\zombie-lod.cmd --help
rem          set GZ_STAGE_ONLY=1 to stop before the accepted files are replaced (look at the previews first).
rem
rem Work:    .tmp\asset-work\blender\stage\zombies\<Name>\ and ...\stage\previews\
rem Output:  .tmp\asset-staging\processed\zombies\<Name>\MS_<Name>.fbx and .json, T_<Name>_*.png
rem          .tmp\asset-staging\processed\previews\<Name>_lods.png, _pose.png, _atlas.png
setlocal
for %%I in ("%~dp0..\..") do set "PROJ=%%~fI"
set "RUN=call "%PROJ%\tools\blender.cmd" -b --factory-startup --python-exit-code 1 --python"
set "PROCESSED=%PROJ%\.tmp\asset-staging\processed"
set "STAGE=%PROJ%\.tmp\asset-work\blender\stage"
set "REPORT=%STAGE%\zombies\%~1\MS_%~1.json"

if "%~1"=="--help" (
  %RUN% "%~dp0zombie_lod_build.py" -- --help
  exit /b 0
)
%RUN% "%~dp0zombie_lod_build.py" -- %* --out "%STAGE%\zombies"
if errorlevel 1 exit /b 1
%RUN% "%~dp0zombie_lod_verify.py" -- --report "%REPORT%"
if errorlevel 1 exit /b 1
%RUN% "%~dp0zombie_lod_preview.py" -- --report "%REPORT%" --out "%STAGE%\previews"
if errorlevel 1 exit /b 1
if defined GZ_STAGE_ONLY exit /b 0

if not exist "%PROCESSED%\zombies\%~1" mkdir "%PROCESSED%\zombies\%~1"
if not exist "%PROCESSED%\previews" mkdir "%PROCESSED%\previews"
copy /y "%STAGE%\zombies\%~1\*" "%PROCESSED%\zombies\%~1\" >nul
if errorlevel 1 exit /b 1
copy /y "%STAGE%\previews\%~1_*.png" "%PROCESSED%\previews\" >nul
if errorlevel 1 exit /b 1
echo ACCEPTED %~1
exit /b 0
