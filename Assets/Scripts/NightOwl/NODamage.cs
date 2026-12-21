using System.Collections.Generic;

namespace NightOwl
{
    // Damage attribution for the end-of-run breakdown ("which part of my build carried the run").
    // Every damage entry point sets Source right before it hits; TakeDamage books the amount under it.
    public static class NODamage
    {
        public static string Source;
        public static bool TurretContext;   // set by turret fire so only real turret hits book as "포탑"
        static readonly Dictionary<string, float> totals = new Dictionary<string, float>();

        public static void Reset() { totals.Clear(); Source = null; }

        public static void Add(float amount, bool byPlayer)
        {
            if (amount <= 0f) return;
            if (!byPlayer && !TurretContext) return;   // enemy-on-enemy / scripted kills are not part of anyone's build
            string key = byPlayer ? (Source ?? "무기") : "포탑";
            totals.TryGetValue(key, out float v);
            totals[key] = v + amount;
        }

        public static List<KeyValuePair<string, float>> Top(int n, out float total)
        {
            total = 0f;
            var list = new List<KeyValuePair<string, float>>(totals);
            foreach (var kv in list) total += kv.Value;
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            if (list.Count > n) list.RemoveRange(n, list.Count - n);
            return list;
        }
    }
}
