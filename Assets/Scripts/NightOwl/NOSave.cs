using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NightOwl
{
    // Persistent progress (lab shards / upgrades, quests, lifetime stats, best waves, threat level) in one JSON file
    // under persistentDataPath, so Steam Cloud can sync it. Settings stay in PlayerPrefs (per machine).
    // Values written by older builds into PlayerPrefs are pulled in the first time a key is read.
    public static class NOSave
    {
        [System.Serializable]
        class Data
        {
            public int version = 1;
            public List<string> keys = new List<string>();
            public List<int> values = new List<int>();
        }

        static Dictionary<string, int> map;
        static bool dirty;
        static float lastFlush;
        public static string FilePath => Path.Combine(Application.persistentDataPath, "nightowl_save.json");

        static void Ensure()
        {
            if (map != null) return;
            map = new Dictionary<string, int>();
            try
            {
                if (File.Exists(FilePath))
                {
                    var d = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                    if (d != null)
                        for (int i = 0; i < d.keys.Count && i < d.values.Count; i++) map[d.keys[i]] = d.values[i];
                }
            }
            catch (System.Exception ex)
            {
                // a corrupt file must never brick the game: keep a copy and start from PlayerPrefs / defaults
                Debug.LogWarning("[NightOwl] save file unreadable, starting fresh: " + ex.Message);
                try { File.Copy(FilePath, FilePath + ".corrupt", true); } catch { }
            }
        }

        public static int GetInt(string key, int def = 0)
        {
            Ensure();
            if (map.TryGetValue(key, out int v)) return v;
            if (PlayerPrefs.HasKey(key))
            {
                v = PlayerPrefs.GetInt(key, def);   // migrate from the registry era
                map[key] = v;
                dirty = true;
                return v;
            }
            return def;
        }

        public static void SetInt(string key, int value)
        {
            Ensure();
            if (map.TryGetValue(key, out int old) && old == value) return;
            map[key] = value;
            dirty = true;
        }

        // cheap to call every frame: writes at most every few seconds, and only when something changed
        public static void Tick()
        {
            if (dirty && NOTime.Now - lastFlush > 5f) Flush();
        }

        public static void Flush()
        {
            if (!dirty || map == null) return;
            lastFlush = NOTime.Now;
            dirty = false;
            try
            {
                var d = new Data();
                foreach (var kv in map) { d.keys.Add(kv.Key); d.values.Add(kv.Value); }
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(d, true));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak");
                else File.Move(tmp, FilePath);
            }
            catch (System.Exception ex)
            {
                dirty = true;
                Debug.LogWarning("[NightOwl] save failed: " + ex.Message);
            }
        }
    }
}
