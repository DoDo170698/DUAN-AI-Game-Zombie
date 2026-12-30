using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Import settings of every clip and CFG_Audio, the table of 08-audio-plan.md section 2. This file is the source of
    /// that table; tune it here. Throws when a clip is missing or belongs to no sound.
    /// </summary>
    public static class AudioBuilder
    {
        public const string Library = BuildPaths.Config + "/CFG_Audio.asset";
        private const string Folder = BuildPaths.Root + "/Audio";
        /// <summary>Spoken lines: VoiceBankBuilder says which belongs to whom.</summary>
        private const string Lines = Folder + "/Voice/";
        private const int RealVoices = 48, VirtualVoices = 96;

        private static readonly Regex Variant = new Regex(@"_\d\d$");

        public static void Build()
        {
            SetVoiceCounts();
            string[] files = AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in files) SetImport(path);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            var used = new HashSet<string>();
            AudioCueDef[] cues = Table().Select(row => Create(row, files, used)).ToArray();
            string[] unused = files.Where(path => !used.Contains(path) && !path.StartsWith(Lines, StringComparison.Ordinal)).ToArray();
            if (unused.Length > 0) throw new InvalidOperationException("Clips without a sound in AudioBuilder:\n" + string.Join("\n", unused));
            foreach (AudioCue cue in Enum.GetValues(typeof(AudioCue)))
                if (cue != AudioCue.None && cues.All(c => c.Cue != cue)) throw new InvalidOperationException("AudioBuilder has no row for " + cue);

            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(Library);
            if (library == null)
            {
                BuildPaths.EnsureFolder(BuildPaths.Config);
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, Library);
            }
            library.SetCues(cues);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("Audio library built: " + cues.Length + " sounds, " + used.Count + " clips.");
        }

        private static void SetVoiceCounts()
        {
            UnityEngine.Object manager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset").First();
            var serialized = new SerializedObject(manager);
            serialized.FindProperty("m_RealVoiceCount").intValue = RealVoices;
            serialized.FindProperty("m_VirtualVoiceCount").intValue = VirtualVoices;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Section 6. Normalising stays off: the levels of the clips are balanced against each other.</summary>
        private static void SetImport(string path)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            string name = Path.GetFileNameWithoutExtension(path), group = Path.GetFileName(Path.GetDirectoryName(path));
            AudioImporterSampleSettings wanted = importer.defaultSampleSettings;
            // Under a tin roof its rain has to be there at once, not when the disk is ready.
            bool stream = name.StartsWith("MUS_") || name.StartsWith("AMB_") && !name.StartsWith("AMB_Rain_");
            bool instant = group == "Weapons" || group == "Impacts" || group == "UI" || group == "Specials" && !name.EndsWith("_Loop") || name.Contains("Footstep");
            wanted.loadType = stream ? AudioClipLoadType.Streaming : instant ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            wanted.compressionFormat = instant ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            wanted.quality = stream ? 0.6f : 0.7f;
            wanted.preloadAudioData = !stream;
            var serialized = new SerializedObject(importer);
            SerializedProperty normalize = serialized.FindProperty("m_Normalize");
            if (importer.defaultSampleSettings.Equals(wanted) && importer.loadInBackground == stream && !importer.forceToMono && !normalize.boolValue) return;
            importer.defaultSampleSettings = wanted;
            importer.loadInBackground = stream;
            importer.forceToMono = false;
            serialized.Update();
            normalize.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        private struct Row
        {
            public AudioCue Cue;
            public string Clip;
            public AudioBus Bus;
            public VoiceGroup Group;
            public float Min, Max, Volume, Pitch, Spread;
            public int Priority;
        }

        private static Row R(AudioCue cue, string clip, AudioBus bus, VoiceGroup group, float min, float max, float volume, int priority,
            float pitch = 0.04f, float spread = 0f) =>
            new Row { Cue = cue, Clip = clip, Bus = bus, Group = group, Min = min, Max = max, Volume = volume, Priority = priority, Pitch = pitch, Spread = spread };

        private static IEnumerable<Row> Table()
        {
            const AudioBus guns = AudioBus.Guns, foley = AudioBus.Foley, hits = AudioBus.Impacts, dead = AudioBus.Zombies, voices = AudioBus.Voices,
                world = AudioBus.World, air = AudioBus.Ambience, music = AudioBus.Music, ui = AudioBus.UI;
            const VoiceGroup others = VoiceGroup.OtherGuns, impact = VoiceGroup.Impacts, groan = VoiceGroup.ZombieVoice, steps = VoiceGroup.ZombieFoley,
                crowd = VoiceGroup.Crowd, body = VoiceGroup.Survivors, place = VoiceGroup.World, bed = VoiceGroup.Ambience, free = VoiceGroup.Free;

            // A teammate's gun is played at 0.7 of these; the player's own in the group OwnGuns.
            yield return R(AudioCue.PistolFire, "Weapons/SFX_Pistol_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.RifleFire, "Weapons/SFX_Rifle_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.ShotgunFire, "Weapons/SFX_Shotgun_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.PistolFireFar, "Weapons/SFX_Pistol_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.RifleFireFar, "Weapons/SFX_Rifle_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.ShotgunFireFar, "Weapons/SFX_Shotgun_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.ShotgunPump, "Weapons/SFX_Shotgun_Pump", guns, free, 2f, 15f, 0.6f, 100);
            yield return R(AudioCue.Casing, "Weapons/SFX_Casing", foley, free, 1f, 8f, 0.35f, 200);
            yield return R(AudioCue.DryFire, "Weapons/SFX_Weapon_DryFire", guns, free, 1f, 8f, 0.8f, 60);
            yield return R(AudioCue.PistolReload, "Weapons/SFX_Pistol_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.RifleReload, "Weapons/SFX_Rifle_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.ShotgunReloadStart, "Weapons/SFX_Shotgun_ReloadStart", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.ShotgunShell, "Weapons/SFX_Shotgun_ShellInsert", guns, free, 2f, 15f, 0.7f, 70);
            yield return R(AudioCue.WeaponSwitch, "Weapons/SFX_Weapon_Switch", guns, free, 1f, 8f, 0.6f, 110);
            yield return R(AudioCue.Shove, "Weapons/SFX_Weapon_Shove", guns, free, 2f, 20f, 0.7f, 60);
            yield return R(AudioCue.ShoveHit, "Weapons/SFX_Weapon_ShoveHit", guns, free, 2f, 20f, 0.7f, 60);

            yield return R(AudioCue.ImpactConcrete, "Impacts/SFX_Impact_Concrete", hits, impact, 2f, 30f, 0.5f, 190);
            // Waits for surfaces that are tagged as metal.
            yield return R(AudioCue.ImpactMetal, "Impacts/SFX_Impact_Metal", hits, impact, 2f, 30f, 0.5f, 190);
            yield return R(AudioCue.ImpactFlesh, "Impacts/SFX_Impact_Flesh", hits, impact, 2f, 30f, 0.6f, 150);
            yield return R(AudioCue.ImpactHead, "Impacts/SFX_Impact_Head", hits, impact, 3f, 35f, 0.7f, 120);
            yield return R(AudioCue.HitBody, "UI/SFX_Hit_Body", ui, free, 1f, 8f, 0.8f, 30);
            yield return R(AudioCue.HitHead, "UI/SFX_Hit_Head", ui, free, 1f, 8f, 0.6f, 30);
            yield return R(AudioCue.HitKill, "UI/SFX_Hit_Kill", ui, free, 1f, 8f, 0.6f, 30);

            yield return R(AudioCue.ZombieIdle, "Zombies/SFX_Zombie_Idle", dead, groan, 2f, 25f, 0.6f, 170);
            yield return R(AudioCue.ZombieAlert, "Zombies/SFX_Zombie_Alert", dead, groan, 3f, 35f, 0.7f, 110);
            yield return R(AudioCue.ZombieAttack, "Zombies/SFX_Zombie_Attack", dead, groan, 2f, 25f, 0.85f, 40);
            yield return R(AudioCue.ZombiePain, "Zombies/SFX_Zombie_Pain", dead, groan, 2f, 25f, 0.5f, 180);
            yield return R(AudioCue.ZombieDeath, "Zombies/SFX_Zombie_Death", dead, groan, 2f, 30f, 0.6f, 140);
            yield return R(AudioCue.ZombieFall, "Zombies/SFX_Zombie_BodyFall", dead, steps, 2f, 30f, 0.5f, 200);
            yield return R(AudioCue.ZombieStep, "Zombies/SFX_Zombie_Footstep", dead, steps, 1.5f, 14f, 0.4f, 220);
            yield return R(AudioCue.ZombieStepTile, "Zombies/SFX_Zombie_Footstep_Tile", dead, steps, 1.5f, 14f, 0.4f, 220);
            yield return R(AudioCue.ZombieStepMetal, "Zombies/SFX_Zombie_Footstep_Metal", dead, steps, 1.5f, 14f, 0.4f, 220);
            yield return R(AudioCue.ZombieStepWater, "Zombies/SFX_Zombie_Footstep_Water", dead, steps, 1.5f, 14f, 0.4f, 220);
            yield return R(AudioCue.CrowdNear, "Zombies/SFX_Zombie_CrowdNear_Loop", dead, crowd, 6f, 45f, 0.7f, 50, 0f, 120f);
            yield return R(AudioCue.CrowdFar, "Zombies/SFX_Zombie_CrowdFar_Loop", dead, crowd, 15f, 90f, 0.7f, 50, 0f, 120f);
            yield return R(AudioCue.HordeHowl, "Zombies/SFX_Zombie_HordeHowl", dead, free, 25f, 200f, 1f, 5);

            // The level depends on the pace, see SurvivorAudio.
            yield return R(AudioCue.Footstep, "Survivors/SFX_Footstep_Concrete", foley, free, 1.5f, 16f, 1f, 210);
            yield return R(AudioCue.FootstepTile, "Survivors/SFX_Footstep_Tile", foley, free, 1.5f, 16f, 1f, 210);
            yield return R(AudioCue.FootstepMetal, "Survivors/SFX_Footstep_Metal", foley, free, 1.5f, 16f, 1f, 210);
            yield return R(AudioCue.FootstepWater, "Survivors/SFX_Footstep_Water", foley, free, 1.5f, 16f, 1f, 210);
            yield return R(AudioCue.Land, "Survivors/SFX_Survivor_Land", foley, free, 1.5f, 16f, 1f, 160);
            yield return R(AudioCue.Hurt, "Survivors/SFX_Survivor_Hurt", voices, body, 3f, 30f, 0.7f, 35);
            yield return R(AudioCue.BreathHurt, "Survivors/SFX_Survivor_BreathHurt", voices, body, 3f, 30f, 0.6f, 80);
            yield return R(AudioCue.Heartbeat, "Survivors/SFX_Survivor_Heartbeat", voices, body, 1f, 8f, 0.6f, 30, 0f);
            yield return R(AudioCue.Downed, "Survivors/SFX_Survivor_Downed", voices, free, 12f, 90f, 1f, 0, 0f);
            yield return R(AudioCue.DownedDrone, "Survivors/SFX_Survivor_DownedDrone_Loop", voices, free, 1f, 8f, 1f, 30, 0f);
            yield return R(AudioCue.Death, "Survivors/SFX_Survivor_Death", voices, free, 10f, 80f, 0.9f, 0, 0f);
            yield return R(AudioCue.ReviveLoop, "Survivors/SFX_Survivor_Revive_Loop", foley, body, 2f, 15f, 0.6f, 100, 0f);
            yield return R(AudioCue.Revived, "Survivors/SFX_Survivor_Revived", voices, body, 2f, 20f, 0.8f, 30, 0f);
            yield return R(AudioCue.HealLoop, "Survivors/SFX_Survivor_Heal_Loop", foley, body, 2f, 12f, 0.6f, 100, 0f);
            yield return R(AudioCue.Healed, "Survivors/SFX_Survivor_Healed", foley, body, 2f, 12f, 0.6f, 100, 0f);
            yield return R(AudioCue.PickupMedkit, "Survivors/SFX_Pickup_Medkit", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupAmmo, "Survivors/SFX_Pickup_Ammo", foley, free, 2f, 12f, 0.7f, 90);

            yield return R(AudioCue.GateSwitch, "World/SFX_Gate_Switch", world, place, 2f, 25f, 0.8f, 60, 0f);
            yield return R(AudioCue.GateStart, "World/SFX_Gate_Start", world, place, 8f, 70f, 0.9f, 25, 0f);
            yield return R(AudioCue.GateMove, "World/SFX_Gate_Move_Loop", world, place, 8f, 70f, 0.9f, 25, 0f);
            yield return R(AudioCue.GateStop, "World/SFX_Gate_Stop", world, place, 8f, 70f, 0.9f, 25, 0f);
            yield return R(AudioCue.RadioStatic, "World/SFX_Radio_Static_Loop", world, place, 1.5f, 12f, 0.6f, 90, 0f);
            yield return R(AudioCue.RadioKey, "World/SFX_Radio_Key", world, place, 1.5f, 12f, 0.6f, 90, 0f);
            yield return R(AudioCue.RadioCall, "World/SFX_Radio_Call", world, place, 3f, 30f, 0.9f, 15, 0f);
            yield return R(AudioCue.Siren, "World/SFX_Rescue_Siren_Loop", world, place, 15f, 150f, 0.55f, 15, 0f);
            yield return R(AudioCue.BusArrive, "World/SFX_Bus_Arrive", world, place, 8f, 90f, 0.9f, 25, 0f);
            yield return R(AudioCue.BusIdle, "World/SFX_Bus_Idle_Loop", world, place, 8f, 90f, 0.9f, 25, 0f);
            yield return R(AudioCue.BusHorn, "World/SFX_Bus_Horn", world, free, 15f, 150f, 0.9f, 10, 0f);
            yield return R(AudioCue.BusDoor, "World/SFX_Bus_Door", world, place, 10f, 120f, 0.9f, 15, 0f);
            yield return R(AudioCue.BusDepart, "World/SFX_Bus_Depart", world, free, 10f, 120f, 0.9f, 15, 0f);

            yield return R(AudioCue.AlleyNight, "Ambience/AMB_Alley_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.MarketNight, "Ambience/AMB_Market_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.InteriorDark, "Ambience/AMB_Interior_Dark_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.StationNight, "Ambience/AMB_Station_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.AirCon, "Ambience/SFX_Amb_AirCon_Loop", air, bed, 1.5f, 12f, 0.5f, 180, 0f);
            yield return R(AudioCue.NeonBuzz, "Ambience/SFX_Amb_NeonBuzz_Loop", air, bed, 1f, 8f, 0.35f, 180, 0f);
            yield return R(AudioCue.Thunder, "Ambience/SFX_Amb_ThunderFar", air, bed, 1f, 8f, 0.4f, 150);
            yield return R(AudioCue.MetalCreak, "Ambience/SFX_Amb_MetalCreak", air, bed, 5f, 50f, 0.4f, 150);
            yield return R(AudioCue.BoardingNight, "Ambience/AMB_Boarding_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.FoodStreetNight, "Ambience/AMB_FoodStreet_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.Fan, "Ambience/SFX_Amb_Fan_Loop", air, bed, 1f, 9f, 0.5f, 180, 0f);
            yield return R(AudioCue.DogFar, "Ambience/SFX_Amb_DogFar", air, bed, 14f, 70f, 0.5f, 150);
            yield return R(AudioCue.MotorbikeFar, "Ambience/SFX_Amb_MotorbikeFar", air, bed, 14f, 70f, 0.5f, 150);
            yield return R(AudioCue.Gecko, "Ambience/SFX_Amb_Gecko", air, bed, 6f, 45f, 0.5f, 150, 0.03f);
            yield return R(AudioCue.BrokenSpeaker, "Ambience/SFX_Amb_BrokenSpeaker", air, bed, 10f, 60f, 0.4f, 150);
            yield return R(AudioCue.Drip, "Ambience/SFX_Amb_Drip", air, bed, 2f, 20f, 0.6f, 180, 0.12f);
            yield return R(AudioCue.Shutter, "Ambience/SFX_Amb_Shutter", air, bed, 6f, 50f, 0.5f, 150, 0.08f);

            // Measured by tools/audio/rain.py --report. Tin is the only one that comes near a whistle, so it is the quietest for its size.
            yield return R(AudioCue.RainOpen, "Ambience/AMB_Rain_Open_Loop", air, bed, 1f, 8f, 0.85f, 40, 0f);
            yield return R(AudioCue.RainTin, "Ambience/AMB_Rain_Tin_Loop", air, bed, 1f, 8f, 0.7f, 40, 0f);
            yield return R(AudioCue.RainTarp, "Ambience/AMB_Rain_Tarp_Loop", air, bed, 1f, 8f, 0.85f, 40, 0f);
            yield return R(AudioCue.RainInside, "Ambience/AMB_Rain_Inside_Loop", air, bed, 1f, 8f, 0.8f, 40, 0f);
            yield return R(AudioCue.RainEave, "World/SFX_Rain_Eave_Loop", air, free, 1.2f, 9f, 0.5f, 200, 0f);
            yield return R(AudioCue.RainGutter, "World/SFX_Rain_Gutter_Loop", air, free, 1.5f, 14f, 0.6f, 190, 0f);
            yield return R(AudioCue.FootstepWet, "Survivors/SFX_Footstep_Wet", foley, free, 1.5f, 16f, 1f, 210);
            yield return R(AudioCue.ZombieStepWet, "Zombies/SFX_Zombie_Footstep_Wet", dead, steps, 1.5f, 14f, 0.4f, 220);

            // "Cúp Điện" (tools/audio/blackout.py). Its bed is the quietest: that nothing hums any more is what one hears.
            yield return R(AudioCue.BlackoutNight, "Ambience/AMB_Blackout_Night_Loop", air, bed, 1f, 8f, 0.6f, 40, 0f);
            yield return R(AudioCue.TransformerFar, "Ambience/SFX_Amb_TransformerFar", air, bed, 18f, 90f, 0.7f, 120, 0.05f);
            yield return R(AudioCue.GeneratorHum, "Ambience/SFX_Amb_Generator_Loop", air, bed, 2.5f, 24f, 0.6f, 160, 0f);
            // The loudspeakers of the karaoke rooms (tools/audio/karaoke.py): heard as far as the end of the lane.
            yield return R(AudioCue.KaraokeMusic, "World/SFX_Karaoke_Song", world, free, 10f, 80f, 0.85f, 14, 0f);

            // At 900 rounds a minute they overlap: a burst is 3 dB below one of the rifle (tools/audio/found_guns.py).
            yield return R(AudioCue.SmgFire, "Weapons/SFX_Smg_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.SmgFireFar, "Weapons/SFX_Smg_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.SmgReload, "Weapons/SFX_Smg_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.MacheteSwing, "Weapons/SFX_Machete_Swing", guns, free, 2f, 15f, 0.7f, 60);
            yield return R(AudioCue.MacheteHit, "Weapons/SFX_Machete_Hit", guns, free, 2f, 20f, 0.7f, 50);

            // Guns and gear that one finds (tools/audio/arsenal.py). A sniper rifle and a sawn-off are the loudest, a crossbow and a silenced gun
            // are not heard beyond the next corner.
            yield return R(AudioCue.CarbineFire, "Weapons/SFX_Carbine_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.CarbineFireFar, "Weapons/SFX_Carbine_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.CarbineReload, "Weapons/SFX_Carbine_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.SniperFire, "Weapons/SFX_Sniper_Fire", guns, others, 4f, 70f, 1f, 20, 0.02f);
            yield return R(AudioCue.SniperFireFar, "Weapons/SFX_Sniper_FireFar", guns, others, 12f, 160f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.SniperBolt, "Weapons/SFX_Sniper_Bolt", guns, free, 2f, 15f, 0.7f, 100);
            yield return R(AudioCue.SniperReload, "Weapons/SFX_Sniper_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.LmgFire, "Weapons/SFX_Lmg_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.LmgFireFar, "Weapons/SFX_Lmg_FireFar", guns, others, 10f, 130f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.LmgReload, "Weapons/SFX_Lmg_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.SawedFire, "Weapons/SFX_Sawed_Fire", guns, others, 4f, 70f, 1f, 20, 0.02f);
            yield return R(AudioCue.SawedFireFar, "Weapons/SFX_Sawed_FireFar", guns, others, 10f, 130f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.LauncherFire, "Weapons/SFX_Launcher_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.LauncherFireFar, "Weapons/SFX_Launcher_FireFar", guns, others, 8f, 90f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.LauncherReload, "Weapons/SFX_Launcher_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.CrossbowFire, "Weapons/SFX_Crossbow_Fire", guns, others, 2f, 18f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.CrossbowReload, "Weapons/SFX_Crossbow_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.RevolverFire, "Weapons/SFX_Revolver_Fire", guns, others, 4f, 70f, 0.85f, 20, 0.02f);
            yield return R(AudioCue.RevolverFireFar, "Weapons/SFX_Revolver_FireFar", guns, others, 10f, 120f, 0.6f, 130, 0.02f);
            yield return R(AudioCue.RevolverReload, "Weapons/SFX_Revolver_Reload", guns, free, 2f, 15f, 0.7f, 70, 0f);
            yield return R(AudioCue.AxeSwing, "Weapons/SFX_Axe_Swing", guns, free, 2f, 15f, 0.7f, 60);
            yield return R(AudioCue.AxeHit, "Weapons/SFX_Axe_Hit", guns, free, 2f, 20f, 0.7f, 50);
            yield return R(AudioCue.SilencedFire, "Weapons/SFX_Weapon_SilencedFire", guns, others, 3f, 28f, 0.85f, 20, 0.03f);
            yield return R(AudioCue.RoundBlast, "Impacts/SFX_Round_Blast", hits, impact, 9f, 70f, 1f, 110);
            yield return R(AudioCue.RoundFire, "Impacts/SFX_Round_Fire", hits, impact, 5f, 30f, 0.8f, 195);
            yield return R(AudioCue.ArrowHit, "Impacts/SFX_Arrow_Hit", hits, impact, 4f, 35f, 0.9f, 140);
            yield return R(AudioCue.ZombieIgnite, "Impacts/SFX_Zombie_Ignite", hits, impact, 5f, 40f, 0.9f, 160);

            yield return R(AudioCue.GrenadeThrow, "Weapons/SFX_Grenade_Throw", guns, free, 2f, 18f, 0.7f, 60);
            yield return R(AudioCue.MolotovThrow, "Weapons/SFX_Molotov_Throw", guns, free, 2f, 18f, 0.7f, 60);
            yield return R(AudioCue.FirecrackerThrow, "Weapons/SFX_Firecracker_Throw", guns, free, 2f, 18f, 0.7f, 60);
            yield return R(AudioCue.GrenadeLand, "World/SFX_Grenade_Land", world, free, 4f, 40f, 0.9f, 35);
            yield return R(AudioCue.MolotovBreak, "World/SFX_Molotov_Break", world, free, 8f, 80f, 0.9f, 22);
            yield return R(AudioCue.MolotovFire, "World/SFX_Molotov_Fire_Loop", world, free, 5f, 45f, 0.9f, 55, 0f, 70f);
            yield return R(AudioCue.FirecrackerLoop, "World/SFX_Firecracker_Loop", world, free, 7f, 110f, 0.9f, 24, 0f, 30f);
            yield return R(AudioCue.FirecrackerEnd, "World/SFX_Firecracker_End", world, free, 7f, 120f, 0.9f, 18, 0f, 30f);
            yield return R(AudioCue.Explosion, "World/SFX_Explosion_Near", world, free, 12f, 140f, 1f, 6, 0.03f);
            yield return R(AudioCue.ExplosionFar, "World/SFX_Explosion_Far", world, free, 25f, 220f, 1f, 12, 0.03f);
            yield return R(AudioCue.PickupRounds, "Survivors/SFX_Pickup_Rounds", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupGrenade, "Survivors/SFX_Pickup_Grenade", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupBottle, "Survivors/SFX_Pickup_Bottle", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupFirecracker, "Survivors/SFX_Pickup_Firecracker", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupVest, "Survivors/SFX_Pickup_Vest", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupDrink, "Survivors/SFX_Pickup_Drink", foley, free, 2f, 12f, 0.7f, 90);
            yield return R(AudioCue.PickupSilencer, "Survivors/SFX_Pickup_Silencer", foley, free, 2f, 12f, 0.7f, 90);

            yield return R(AudioCue.MusicExplore, "Music/MUS_Explore_Loop", music, free, 1f, 8f, 1f, 5, 0f);
            yield return R(AudioCue.MusicTension, "Music/MUS_Tension_Loop", music, free, 1f, 8f, 1f, 5, 0f);
            yield return R(AudioCue.MusicHordeDrums, "Music/MUS_HordeDrums_Loop", music, free, 1f, 8f, 1f, 5, 0f);
            yield return R(AudioCue.MusicHordeStrings, "Music/MUS_HordeStrings_Loop", music, free, 1f, 8f, 1f, 5, 0f);
            yield return R(AudioCue.MusicHoldout, "Music/MUS_Holdout_Loop", music, free, 1f, 8f, 1f, 5, 0f);
            yield return R(AudioCue.MusicMenu, "Music/MUS_Menu_Loop", music, free, 1f, 8f, 0.8f, 0, 0f);
            yield return R(AudioCue.MusicVictory, "Music/MUS_Victory", music, free, 1f, 8f, 1f, 0, 0f);
            yield return R(AudioCue.MusicDefeat, "Music/MUS_Defeat", music, free, 1f, 8f, 1f, 0, 0f);
            yield return R(AudioCue.StingerHorde, "Music/MUS_Stinger_Horde", music, free, 1f, 8f, 1f, 0, 0f);
            yield return R(AudioCue.StingerRescue, "Music/MUS_Stinger_Rescue", music, free, 1f, 8f, 1f, 0, 0f);

            // Measured by tools/audio/special.py --report: each of them stands out of the bed at the distance the design asks for.
            yield return R(AudioCue.HelmetBreath, "Specials/SFX_Helmet_Breath_Loop", dead, free, 12f, 70f, 1f, 45);
            yield return R(AudioCue.HelmetHit, "Specials/SFX_Helmet_Hit", hits, impact, 6f, 60f, 1f, 60);
            yield return R(AudioCue.HelmetDrop, "Specials/SFX_Helmet_Drop", world, place, 5f, 45f, 0.9f, 70);
            yield return R(AudioCue.KeoKeoMusic, "Specials/SFX_KeoKeo_Music_Loop", dead, free, 14f, 95f, 0.8f, 30, 0f);
            yield return R(AudioCue.KeoKeoScreech, "Specials/SFX_KeoKeo_Screech", dead, groan, 10f, 80f, 0.9f, 8, 0f);
            yield return R(AudioCue.KeoKeoSpeakerDie, "Specials/SFX_KeoKeo_SpeakerDie", dead, groan, 8f, 50f, 0.8f, 60, 0f);
            yield return R(AudioCue.MannequinStep, "Specials/SFX_Mannequin_Step", dead, groan, 10f, 65f, 1f, 45);
            yield return R(AudioCue.MannequinCrack, "Specials/SFX_Mannequin_Crack", hits, impact, 6f, 60f, 1f, 40);
            yield return R(AudioCue.MannequinWindup, "Specials/SFX_Mannequin_Windup", dead, groan, 8f, 50f, 1f, 5, 0f);
            yield return R(AudioCue.Whistle, "Survivors/SFX_Whistle", voices, body, 6f, 60f, 0.8f, 25, 0.02f);
            yield return R(AudioCue.CardLocker, "World/SFX_Card_Locker", world, place, 3f, 20f, 0.8f, 60);
            yield return R(AudioCue.CardDeal, "UI/SFX_UI_CardDeal", ui, free, 1f, 8f, 1f, 20, 0f);
            yield return R(AudioCue.CardPick, "UI/SFX_UI_CardPick", ui, free, 1f, 8f, 1f, 20, 0f);
            yield return R(AudioCue.CardTeam, "UI/SFX_UI_CardTeam", ui, free, 1f, 8f, 1f, 20, 0f);

            // Measured by tools/audio/boss.py --report.
            yield return R(AudioCue.ShowmanStep, "Specials/SFX_Showman_Step", dead, groan, 14f, 90f, 1f, 20);
            yield return R(AudioCue.ShowmanWaveWindup, "Specials/SFX_Showman_WaveWindup", dead, groan, 14f, 70f, 1f, 2, 0f);
            yield return R(AudioCue.ShowmanWave, "Specials/SFX_Showman_Wave", dead, groan, 14f, 90f, 1f, 4, 0f);
            yield return R(AudioCue.ShowmanShort, "Specials/SFX_Showman_Short", dead, groan, 14f, 90f, 0.9f, 10, 0f);
            yield return R(AudioCue.ShowmanSpeakerBreak, "Specials/SFX_Showman_SpeakerBreak", dead, groan, 16f, 120f, 1f, 6, 0f);
            yield return R(AudioCue.ShowmanDeath, "Specials/SFX_Showman_Death", dead, groan, 18f, 140f, 1f, 1, 0f);
            yield return R(AudioCue.GuardStep, "Specials/SFX_Guard_Step_Loop", dead, free, 14f, 75f, 1f, 45);
            yield return R(AudioCue.GuardWhistle, "Specials/SFX_Guard_Whistle", dead, groan, 16f, 110f, 0.9f, 7, 0f);
            yield return R(AudioCue.GuardWhistleCut, "Specials/SFX_Guard_WhistleCut", dead, groan, 10f, 60f, 0.9f, 20, 0f);
            yield return R(AudioCue.CircleOn, "World/SFX_Circle_On", world, place, 8f, 60f, 0.9f, 30, 0f);
            yield return R(AudioCue.CircleOff, "World/SFX_Circle_Off", world, place, 8f, 60f, 0.8f, 50, 0f);
            yield return R(AudioCue.CircleBurn, "World/SFX_Circle_Burn", world, place, 12f, 90f, 1f, 15, 0f);
            yield return R(AudioCue.LidRing, "World/SFX_Lid_Ring", world, place, 8f, 60f, 0.9f, 50);
            // Team cards D4 and D6, measured by tools/audio/special.py --report.
            yield return R(AudioCue.AlarmGong, "World/SFX_Alarm_Gong", world, free, 22f, 220f, 1f, 6, 0.01f);
            yield return R(AudioCue.LureMusic, "World/SFX_Lure_Music", world, free, 12f, 90f, 0.8f, 14, 0f);
            yield return R(AudioCue.UiMark, "UI/SFX_UI_Mark", ui, free, 1f, 8f, 1f, 20, 0f);
            yield return R(AudioCue.MusicBossFloor, "Music/MUS_Boss_L1", music, free, 1f, 8f, 0.6f, 5, 0f);
            yield return R(AudioCue.MusicBossBrass, "Music/MUS_Boss_L2", music, free, 1f, 8f, 0.6f, 5, 0f);
            yield return R(AudioCue.MusicBossTune, "Music/MUS_Boss_L3", music, free, 1f, 8f, 0.6f, 5, 0f);

            // Measured by tools/audio/special.py --report. The hum leaves the band of the mannequin's clatter free.
            yield return R(AudioCue.CableHum, "Specials/SFX_Cable_Hum_Loop", dead, free, 9f, 55f, 0.8f, 48);
            yield return R(AudioCue.CableCharge, "Specials/SFX_Cable_Charge", dead, free, 14f, 75f, 1f, 4, 0f);
            yield return R(AudioCue.CableFizzle, "Specials/SFX_Cable_Fizzle", dead, groan, 8f, 45f, 0.8f, 50);
            yield return R(AudioCue.CableShock, "Specials/SFX_Cable_Shock", dead, groan, 12f, 80f, 1f, 12, 0.02f);
            yield return R(AudioCue.CableJump, "Specials/SFX_Cable_Jump", dead, groan, 8f, 60f, 0.9f, 25);
            yield return R(AudioCue.CableShocked, "Specials/SFX_Cable_Shocked", voices, free, 1f, 8f, 0.8f, 15, 0.02f);
            yield return R(AudioCue.CableDying, "Specials/SFX_Cable_Dying", dead, free, 12f, 60f, 1f, 5, 0f);
            yield return R(AudioCue.CableBurst, "Specials/SFX_Cable_Burst", dead, groan, 14f, 90f, 1f, 10, 0.02f);
            yield return R(AudioCue.PorterStep, "Specials/SFX_Porter_Step", dead, groan, 9f, 50f, 1f, 46, 0.03f);
            yield return R(AudioCue.PorterWindup, "Specials/SFX_Porter_Windup", dead, free, 10f, 50f, 1f, 5, 0f);
            yield return R(AudioCue.PorterSweep, "Specials/SFX_Porter_Sweep", dead, groan, 10f, 50f, 1f, 15, 0.03f);
            yield return R(AudioCue.PorterHit, "Specials/SFX_Porter_Hit", hits, impact, 6f, 45f, 1f, 30);
            yield return R(AudioCue.BasketHit, "Specials/SFX_Basket_Hit", hits, impact, 6f, 60f, 1f, 60);
            yield return R(AudioCue.BasketBreak, "Specials/SFX_Basket_Break", hits, impact, 8f, 65f, 1f, 35);

            foreach ((AudioCue cue, string clip) in new[]
                     {
                         (AudioCue.UiHover, "Hover"), (AudioCue.UiClick, "Click"), (AudioCue.UiBack, "Back"), (AudioCue.UiToggle, "Toggle"),
                         (AudioCue.UiStart, "Start"), (AudioCue.UiVolumeTest, "VolumeTest"), (AudioCue.UiReject, "Reject"), (AudioCue.UiNotice, "Notice"),
                         (AudioCue.UiDanger, "NoticeDanger"), (AudioCue.UiObjective, "Objective"), (AudioCue.UiTick, "CountdownTick")
                     })
                yield return R(cue, "UI/SFX_UI_" + clip, ui, free, 1f, 8f, 1f, 20, 0f);
        }

        private static AudioCueDef Create(Row row, string[] files, HashSet<string> used)
        {
            string wanted = Folder + "/" + row.Clip;
            string[] found = files.Where(path => Variant.Replace(path.Substring(0, path.Length - 4), "") == wanted).ToArray();
            if (found.Length == 0) throw new InvalidOperationException("Missing clip " + wanted);
            used.UnionWith(found);
            return new AudioCueDef
            {
                Cue = row.Cue, Clips = found.Select(BuildPaths.Load<AudioClip>).ToArray(), Bus = row.Bus, Group = row.Group, MinDistance = row.Min,
                MaxDistance = row.Max, Volume = row.Volume, Priority = row.Priority, PitchSpread = row.Pitch, Spread = row.Spread, Loop = row.Clip.EndsWith("_Loop") || row.Clip.StartsWith("Music/MUS_Boss_")
            };
        }
    }
}
