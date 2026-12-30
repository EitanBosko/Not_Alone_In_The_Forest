using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NotAlone.Editor
{
    /// <summary>
    /// Fills the experiment config from the Hebrew sentence files in stimuli_pipeline, and links recordings
    /// named after the sentence id (for example Assets/Audio/01_wolf_H1.wav). Safe to run again.
    /// </summary>
    public static class SentenceImporter
    {
        const string ConfigPath = "Assets/Settings/ExperimentConfig.asset";
        const string AudioFolder = "Assets/Audio";
        const string DefaultAnimalPrefab = "Assets/Prefabs/Animal_Dummy.prefab";

        [MenuItem("Tools/Not Alone/Import Sentences and Audio")]
        public static void Import()
        {
            var config = AssetDatabase.LoadAssetAtPath<ExperimentConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ExperimentConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            string datasets = Path.GetFullPath(Path.Combine(Application.dataPath, "../../stimuli_pipeline/datasets"));
            var humorous = Read(Path.Combine(datasets, "selected_humor_hebrew.csv"));
            var neutral = Read(Path.Combine(datasets, "selected_neutral_hebrew.csv"));
            var defaultPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultAnimalPrefab);

            foreach (string id in humorous.Keys.Intersect(neutral.Keys).OrderBy(k => k, System.StringComparer.Ordinal))
            {
                var animal = config.animals.Find(a => a.id == id);
                if (animal == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnimalPrefabCheck.Folder}/{id}.prefab");
                    animal = new AnimalDefinition { id = id, prefab = prefab != null ? prefab : defaultPrefab };
                    config.animals.Add(animal);
                }
                animal.humorous = Sentences(id, "H", humorous[id], animal.humorous);
                animal.neutral = Sentences(id, "N", neutral[id], animal.neutral);
            }
            config.greeting.clip = FindClip(config.greeting.id) ?? config.greeting.clip;

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            int missing = config.animals.Sum(a => a.humorous.Concat(a.neutral).Count(s => s.clip == null));
            Debug.Log($"Imported {config.animals.Count} animals. Sentences without a recording: {missing}.");
            foreach (var s in config.animals.SelectMany(a => a.humorous.Concat(a.neutral)))
                if (s.clip != null && s.clip.length >= config.sentenceWindow)
                    Debug.LogWarning($"{s.id} is {s.clip.length:0.0} s long, but the screen opens after {config.sentenceWindow:0.0} s.", s.clip);
        }

        static List<Sentence> Sentences(string animal, string letter, List<string> texts, List<Sentence> existing)
        {
            return texts.Select((text, i) =>
            {
                string id = $"{animal}_{letter}{i + 1}";
                var old = existing.Find(s => s.id == id);
                return new Sentence { id = id, text = text, clip = FindClip(id) ?? old?.clip };
            }).ToList();
        }

        static AudioClip FindClip(string name)
        {
            if (!AssetDatabase.IsValidFolder(AudioFolder)) return null;
            return AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == name)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .FirstOrDefault();
        }

        static Dictionary<string, List<string>> Read(string path)
        {
            var result = new Dictionary<string, List<string>>();
            var rows = File.ReadAllLines(path, Encoding.UTF8).Where(l => l.Trim().Length > 0).Select(Split).ToList();
            int animal = rows[0].IndexOf("animal"), hebrew = rows[0].IndexOf("hebrew_translation");
            foreach (var row in rows.Skip(1))
            {
                if (!result.TryGetValue(row[animal], out var list)) result[row[animal]] = list = new List<string>();
                list.Add(row[hebrew]);
            }
            return result;
        }

        static List<string> Split(string line)
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = !quoted;
                else if (c == ',' && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
                else cell.Append(c);
            }
            cells.Add(cell.ToString());
            return cells;
        }
    }
}
