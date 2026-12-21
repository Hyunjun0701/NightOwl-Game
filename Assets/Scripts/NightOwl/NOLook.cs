using System.Collections.Generic;
using System.Globalization;

namespace NightOwl
{
    // Look-dev knobs for side-by-side captures of one build: -look albedo=0.6,ambient=0.5,spill=1.5
    // shortcut: temporary, the chosen values get baked into NOAmbience / NOPostFx and this class goes away
    public static class NOLook
    {
        static Dictionary<string, float> values;

        public static float Get(string key, float fallback)
        {
            if (values == null)
            {
                values = new Dictionary<string, float>();
                var args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-look");
                if (i >= 0 && i + 1 < args.Length)
                    foreach (var kv in args[i + 1].Split(','))
                    {
                        var p = kv.Split('=');
                        if (p.Length == 2 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) values[p[0]] = f;
                    }
            }
            return values.TryGetValue(key, out float v) ? v : fallback;
        }
    }
}
