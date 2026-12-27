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
    /// VoiceBank.asset from tools/audio/voice/lines.json, the only place where the words are written, and every clip in
    /// Audio/Voice. The name of a clip says whose it is and when: VO_S1_Reload_07, or VO_S1_Reload_07_To3 when it calls survivor
    /// 3 by name. A line without a clip is only read by the player, a clip without a line only heard. Runs after AudioBuilder,
    /// which imports the clips.
    /// </summary>
    public static class VoiceBankBuilder
    {
        public const string Bank = BuildPaths.Config + "/VoiceBank.asset";
        public const string Script = "tools/audio/voice/lines.json";
        public const string Clips = BuildPaths.Root + "/Audio/Voice";

        private static readonly Regex ClipName = new Regex("^VO_([A-Za-z0-9]+)_([A-Za-z]+(?:_[A-Za-z]+)*)_[0-9]{2}(_To[1-6])?$"), Addressee = new Regex("_To([1-6])$");

        [Serializable] private sealed class ScriptFile { public ScriptLine[] lines; }
        [Serializable] private struct ScriptLine { public string id, speaker, bark, text, en; public float maxSeconds; }

        /// <summary>All there is to do after a clip was added or replaced.</summary>
        [MenuItem("GameZombie/Build Voice Bank")]
        private static void ImportAndBuild()
        {
            AudioBuilder.Build();
            Build();
        }

        public static void Build()
        {
            var bank = AssetDatabase.LoadAssetAtPath<VoiceBank>(Bank);
            if (bank == null)
            {
                BuildPaths.EnsureFolder(BuildPaths.Config);
                bank = ScriptableObject.CreateInstance<VoiceBank>();
                AssetDatabase.CreateAsset(bank, Bank);
            }
            if (!File.Exists(Script))
            {
                Debug.LogWarning("The voice bank stays as it is, because there is no " + Script);
                return;
            }
            var wrong = new List<string>();
            var clips = new Dictionary<string, AudioClip>();
            string[] found = AssetDatabase.IsValidFolder(Clips) ? AssetDatabase.FindAssets("t:AudioClip", new[] { Clips }) : new string[0];
            foreach (string path in found.Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal))
                if (!clips.TryAdd(Path.GetFileNameWithoutExtension(path), AssetDatabase.LoadAssetAtPath<AudioClip>(path))) wrong.Add(path + ": there is another clip with this name");
            VoiceBank.Line[] lines = Read(File.ReadAllText(Script), clips.Keys, wrong);
            for (int i = 0; i < lines.Length; i++)
                if (clips.TryGetValue(lines[i].Id, out lines[i].Clip)) lines[i].Seconds = lines[i].Clip.length;
            bank.SetLines(lines);
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            foreach (string error in wrong) Debug.LogError("Voice bank: " + error);
            string[] mute = lines.Where(line => line.Text == "").Select(line => line.Id).ToArray();
            if (mute.Length > 0) Debug.LogWarning("Voice bank: these clips can be heard but not read until their words are in " + Script + ": " + string.Join(", ", mute));
            string[] untold = lines.Where(line => line.Text != "" && line.English == "").Select(line => line.Id).ToArray();
            if (untold.Length > 0) Debug.LogWarning("Voice bank: whoever plays in English reads these in Vietnamese: " + string.Join(", ", untold));
            Debug.Log("Voice bank built: " + lines.Length + " lines, " + lines.Count(line => line.Clip != null) + " of them with a clip.");
        }

        /// <summary>In the order of speaker, occasion and id. BarkDirector asks for some lines by their number in that order.</summary>
        /// <param name="clips">The names of all clips there are.</param>
        /// <param name="wrong">Takes one message for every line and clip that is left out.</param>
        public static VoiceBank.Line[] Read(string json, IEnumerable<string> clips, ICollection<string> wrong)
        {
            var lines = new List<VoiceBank.Line>();
            var ids = new HashSet<string>();
            void Add(string id, string speaker, string bark, string text, string english, float seconds)
            {
                Bark when = Bark.None;
                string error = !Enum.IsDefined(typeof(Speaker), speaker ?? "") ? "nobody is called " + speaker
                    : !IsOccasion(bark, out when) ? "there is no occasion " + bark
                    : !ids.Add(id) ? "there is another one with this id" : null;
                if (error == null)
                {
                    var who = (Speaker)Enum.Parse(typeof(Speaker), speaker);
                    Match to = Addressee.Match(id);
                    if (Barks.IsOfTheTeam(when) ? who <= Speaker.S6 : who == Barks.OwnerOf(when))
                    {
                        lines.Add(new VoiceBank.Line { Id = id, Speaker = who, Bark = when, Text = text, English = english, Seconds = seconds, To = to.Success ? int.Parse(to.Groups[1].Value) : 0 });
                        return;
                    }
                    error = speaker + " never says " + bark;
                }
                wrong.Add(id + ": " + error);
            }

            // "QuickGo", or "quick_go" as the design has it.
            static bool IsOccasion(string name, out Bark bark) =>
                Enum.TryParse((name ?? "").Replace("_", ""), true, out bark) && bark != Bark.None && Enum.IsDefined(typeof(Bark), bark) && !char.IsDigit(name[0]);

            // JsonUtility reads no list on its own.
            ScriptLine[] script = JsonUtility.FromJson<ScriptFile>("{\"lines\":" + json + "}").lines;
            foreach (ScriptLine line in script)
            {
                if (string.IsNullOrWhiteSpace(line.text) || line.maxSeconds <= 0f) wrong.Add(line.id + ": it needs a text and maxSeconds");
                else Add(line.id, line.speaker, line.bark, line.text, string.IsNullOrWhiteSpace(line.en) ? "" : line.en, line.maxSeconds);
            }
            foreach (string clip in clips.Except(script.Select(line => line.id)))
            {
                Match name = ClipName.Match(clip);
                if (name.Success) Add(clip, name.Groups[1].Value, name.Groups[2].Value, "", "", 0f);
                else wrong.Add(clip + ": a clip is called VO_speaker_occasion_01 or VO_speaker_occasion_01_To3");
            }
            return lines.OrderBy(line => line.Speaker).ThenBy(line => line.Bark).ThenBy(line => line.Id, StringComparer.Ordinal).ToArray();
        }
    }
}
