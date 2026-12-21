using UnityEngine;

namespace NightOwl
{
    // Random wave modifiers so no two runs play the same (rolled by the host at wave start).
    public static class NOWaveEvents
    {
        public enum Kind { None, GoldRush, BloodMoon, EliteRaid, Swarm }

        public static Kind Current { get; private set; }
        public static float CreditMult => Current == Kind.GoldRush ? 2f : 1f;
        public static float ExpMult => Current == Kind.BloodMoon ? 1.6f : Current == Kind.Swarm ? 1.3f : 1f;
        public static float EnemySpeedMult => Current == Kind.BloodMoon ? 1.35f : 1f;
        public static float EliteMult => Current == Kind.EliteRaid ? 4f : 1f;

        static readonly string[] Titles = { "", "골드 러시", "블러드 문", "엘리트 습격", "스웜" };
        static readonly string[] Subs =
        {
            "",
            "이번 웨이브 크레딧 ×2",
            "감염체가 35% 빨라진다, 경험치 ×1.6",
            "엘리트 출현 ×4, 황금 상자를 노려라",
            "잔챙이 대량 출현, 경험치 ×1.3",
        };
        static readonly Color[] Colors = { Color.white, new Color(1f, 0.78f, 0.25f), new Color(1f, 0.15f, 0.2f), new Color(1f, 0.5f, 0.9f), new Color(0.45f, 1f, 0.6f) };

        public static void Clear() => Current = Kind.None;

        // short HUD tag for the tracker while the event runs
        public static string Tag => Current == Kind.None ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(Colors[(int)Current])}>이벤트 · {Titles[(int)Current]}</color>";

        // host: roll at wave start (never on the first wave or a boss wave)
        public static Kind Roll(System.Random rng, int waveIndex, bool boss)
        {
            Current = Kind.None;
            if (NOGame.AutoTest)
            {
                var a = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(a, "-autotest-event");
                if (i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int forced)) { Current = (Kind)Mathf.Clamp(forced, 0, 4); return Current; }
            }
            if (waveIndex < 1 || boss || rng.NextDouble() > 0.4) return Current;
            Current = (Kind)(1 + rng.Next(4));
            return Current;
        }

        public static void Announce(Kind k)
        {
            Current = k;
            if (k == Kind.None) return;
            NOUI.Instance.Banner("이벤트 · " + Titles[(int)k], Subs[(int)k], Colors[(int)k]);
            NOAudio.Instance.PlayUIPitched(NOSynth.RarityChord(Rarity.Epic), 0.7f, k == Kind.BloodMoon ? 0.7f : 1.1f);
            NOGame.AutoShot?.Invoke("wave_event");
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastFx(2, Vector3.zero, (int)k, 0f, Colors[(int)k]);
        }
    }
}
