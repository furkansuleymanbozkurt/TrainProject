using System;
using System.Collections.Generic;
using System.IO;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>What the player has done and chosen, kept in one JSON file next to the running game's save.</summary>
    public static class Profile
    {
        [Serializable]
        private sealed class LevelRecord
        {
            public string id;
            public int stars;
            public float best;
        }

        [Serializable]
        private sealed class Data
        {
            public List<LevelRecord> levels = new List<LevelRecord>();
            public float music = 0.6f;
            public float effects = 0.8f;
            public bool assist = true;
            public bool tutorialDone;
        }

        private static Data _data;

        private static string Folder;

        private static string ProfilePath => Path.Combine(Folder, "profile.json");
        private static string RunPath => Path.Combine(Folder, "run.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Use(Application.persistentDataPath);

        /// <summary>Where the files live; automated runs point this elsewhere to leave the player's own save alone.</summary>
        public static void Use(string folder)
        {
            _data = null;
            Folder = folder;
        }

        private static Data D
        {
            get
            {
                if (_data == null) _data = Read<Data>(ProfilePath) ?? new Data();
                return _data;
            }
        }

        public static float Music { get => D.music; set => D.music = value; }
        public static float Effects { get => D.effects; set => D.effects = value; }
        public static bool Assist { get => D.assist; set => D.assist = value; }
        public static bool TutorialDone { get => D.tutorialDone; set => D.tutorialDone = value; }

        public static int Stars(string level) => Find(level)?.stars ?? 0;
        public static float Best(string level) => Find(level)?.best ?? 0f;

        public static void Finish(string level, int stars, float seconds)
        {
            var r = Find(level);
            if (r == null)
            {
                r = new LevelRecord { id = level };
                D.levels.Add(r);
            }
            r.stars = Mathf.Max(r.stars, stars);
            if (r.best <= 0f || seconds < r.best) r.best = seconds;
            Save();
        }

        public static void Save() => Write(ProfilePath, D);

        public static void SaveRun(SessionSave run) => Write(RunPath, run);
        public static SessionSave LoadRun() => Read<SessionSave>(RunPath);

        public static void DropRun()
        {
            try { File.Delete(RunPath); }
            catch (IOException e) { Debug.LogWarning("Could not delete the save: " + e.Message); }
        }

        private static LevelRecord Find(string level)
        {
            foreach (var r in D.levels)
                if (r.id == level) return r;
            return null;
        }

        private static T Read<T>(string path) where T : class
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read the save ({path}): {e.Message}");
                return null;
            }
        }

        private static void Write(string path, object data)
        {
            try
            {
                // Write aside first, so a crash half way never destroys the old save.
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not write the save ({path}): {e.Message}");
            }
        }
    }
}
