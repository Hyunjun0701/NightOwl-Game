using UnityEngine;

namespace NightOwl
{
    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

    // Megabonk-style rarity: every upgrade card / chest item rolls a tier. Higher tiers multiply stat
    // effects and give skills extra levels. Luck bends the odds upwards.
    public static class NORarity
    {
        public static readonly Color[] Colors =
        {
            new Color(0.8f, 0.83f, 0.95f),   // common
            new Color(0.55f, 1f, 0.3f),      // uncommon
            new Color(0.15f, 0.8f, 1f),      // rare
            new Color(0.88f, 0.35f, 1f),     // epic
            new Color(1f, 0.86f, 0.1f),      // legendary
        };
        public static readonly string[] Names = { "일반", "고급", "희귀", "영웅", "전설" };
        public static readonly float[] Mult = { 1f, 1.4f, 1.9f, 2.6f, 3.5f };
        static readonly float[] BaseWeight = { 60f, 25f, 10f, 4f, 1f };

        public static float Multiplier(Rarity r) => Mult[(int)r];
        public static Color ColorOf(Rarity r) => Colors[(int)r];
        public static int ExtraLevels(Rarity r) => r >= Rarity.Legendary ? 2 : r >= Rarity.Rare ? 1 : 0;

        // luck 0 = base odds; each +0.1 luck makes every tier above common ~1.1x likelier per step
        public static Rarity Roll(System.Random rng, float luck, Rarity floor = Rarity.Common)
        {
            float total = 0f;
            var w = new float[5];
            for (int i = (int)floor; i < 5; i++)
            {
                w[i] = BaseWeight[i] * Mathf.Pow(1f + Mathf.Max(0f, luck), i);
                total += w[i];
            }
            double roll = rng.NextDouble() * total;
            for (int i = (int)floor; i < 5; i++)
            {
                if (roll < w[i]) return (Rarity)i;
                roll -= w[i];
            }
            return Rarity.Legendary;
        }

        public static string Hex(Rarity r) => ColorUtility.ToHtmlStringRGB(ColorOf(r));
    }
}
