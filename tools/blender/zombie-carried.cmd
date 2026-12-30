@echo off
rem What ordinary zombies carry, from the downloads to Assets\GameZombie\Art\Characters\Zombies\Headwear. Run from the project root:
rem     tools\blender\zombie-carried.cmd
rem Needs the cleaned pictures of tools\art\gear_sources.py. Afterwards: ZombieArtBuilder.Build in Unity.
setlocal
set "ART=Assets\GameZombie\Art\Characters"
python -X utf8 -I tools\art\gear_sources.py || exit /b 1
call tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\zombie_carried.py -- build || exit /b 1
python -X utf8 -I tools\art\survivor_paint.py Carried --out %ART%\Survivors || exit /b 1
call tools\blender.cmd -b --factory-startup --python-exit-code 1 --python tools\blender\zombie_carried.py -- pack --out %ART%\Zombies\Headwear || exit /b 1
