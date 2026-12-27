@echo off
rem Builds the six survivors one after another: textures, LOD FBX, atlas, check, previews (see zombie-lod.cmd).
rem Usage: tools\blender\survivors.cmd [Name]     without a name: all six
rem Output stays in .tmp\asset-work\blender\stage\zombies\<Name> until it is copied to processed\survivors.
setlocal
for %%I in ("%~dp0..\..") do set "PROJ=%%~fI"
cd /d "%PROJ%"
set GZ_STAGE_ONLY=1
set "WANT=%~1"
call :one Survivor_Worker Construction_Male_01 1.74 "--far-from 1 --drop-materials opacity --cover dust" || exit /b 1
call :one Survivor_Nurse Medical_Female_01 1.60 "--far-from 1 --cover medical_white" || exit /b 1
call :one Survivor_Doctor Medical_Male_01 1.72 "--far-from 1 --cover medical_blue" || exit /b 1
call :one Survivor_Guard Security_Male_01 1.76 "--far-from 1 --cover black" || exit /b 1
call :one Survivor_Mechanic Construction_Male_01 1.68 "--far-from 1 --drop-materials opacity,helmet,tools --cover scarf" || exit /b 1
call :one Survivor_Vendor Medical_Female_01 1.54 "--far-from 1 --cover cloth --leaf-hat" || exit /b 1
exit /b 0

:one
if not "%WANT%"=="" if /i not "%WANT%"=="%~1" exit /b 0
call tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\survivor_prep.py -- %~1
if errorlevel 1 exit /b 1
set "EXTRA="
if not "%~4"=="" set EXTRA=%~4
call tools\blender\zombie-lod.cmd %~1 --input .tmp\asset-work\blender\survivor-src\%~1\Export\%~2.fbx --textures .tmp\asset-work\blender\survivor-src\%~1\Textures --tris 25000,6000,2800,1200 --influences 4,4,4,2 --max-bones 60 --drop-bones "eye|brow|lid|cheek|nose|lip|mouth|tongue|teeth|masseter|caninus|nub|footsteps" --height %3 --socket Socket_Weapon_R=right.hand --socket Socket_Weapon_L=left.hand --mirrored-uv %EXTRA% --credit "Microsoft Rocketbox - MIT License - Copyright (c) 2020 Microsoft"
exit /b %errorlevel%
