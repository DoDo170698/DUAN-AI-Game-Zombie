@echo off
rem What the six survivors carry, their clothes with real folds, and all their textures. Run from the project root:
rem     tools\blender\survivor-gear.cmd            all six
rem     tools\blender\survivor-gear.cmd Nurse      one of Worker, Nurse, Doctor, Guard, Vendor, Mechanic
rem Needs survivors.cmd (the plain bodies) and the downloads of tools\fetch-assets.py. Writes over Assets\...\Survivors;
rem survivor_base.py keeps the plain bodies first, so running it twice does not put gear on gear. Afterwards: SurvivorArtBuilder in Unity.
setlocal
set "OUT=Assets\GameZombie\Art\Characters\Survivors"
set "PEOPLE=%~1"
if "%PEOPLE%"=="" set "PEOPLE=Worker Nurse Doctor Guard Vendor Mechanic"
python -X utf8 -I tools\art\survivor_base.py || exit /b 1
python -X utf8 -I tools\art\gear_sources.py || exit /b 1
python -X utf8 -I tools\art\rucksack.py || exit /b 1
for %%P in (%PEOPLE%) do call :one %%P || exit /b 1
exit /b 0

:one
call tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\survivor_gear.py -- %1 || exit /b 1
python -X utf8 -I tools\art\survivor_cloth.py %1 --out %OUT% || exit /b 1
python -X utf8 -I tools\art\survivor_paint.py %1 --out %OUT% || exit /b 1
call tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\survivor_pack.py -- %1 --out %OUT% || exit /b 1
python -X utf8 -I tools\art\survivor_fit.py rig %1 --new %OUT% || exit /b 1
exit /b 0
