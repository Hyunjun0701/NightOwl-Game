using System;
using UnityEngine;

namespace NightOwl
{
    // Rebindable keyboard actions (gamepad stays fixed). Stored in PlayerPrefs as "no.key.<Action>".
    // Binding a key that another action already uses swaps the two, so no action is ever left unbound.
    public static class NOKeys
    {
        public enum Action { Forward, Back, Left, Right, Jump, Sprint, Slide, Reload, Interact, Grenade, WeaponSkill, ClassSkill, Holster, Shop, LevelUp, Stats, View }

        public static readonly string[] Names =
        {
            "앞으로", "뒤로", "왼쪽", "오른쪽", "점프", "질주", "슬라이딩", "재장전", "상호작용 (길게: 상자·상인·부활)",
            "수류탄", "무기 스킬", "직업 스킬", "맨손 전환 / 포탑 판매 (길게)", "정비 콘솔", "레벨업 강화 선택", "빌드 · 스탯 패널",
            "시점 전환 (1인칭 / 3인칭)",
        };

        static readonly KeyCode[] Defaults =
        {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Space, KeyCode.LeftShift, KeyCode.C, KeyCode.R, KeyCode.E,
            KeyCode.G, KeyCode.F, KeyCode.Q, KeyCode.X, KeyCode.B, KeyCode.T, KeyCode.Tab, KeyCode.V,
        };

        // keys a binding may never take (menus / fixed controls)
        static readonly KeyCode[] Reserved = { KeyCode.Escape, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Return };

        static KeyCode[] keys;

        public static int Count => Defaults.Length;

        static void Ensure()
        {
            if (keys != null) return;
            keys = new KeyCode[Defaults.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                int v = PlayerPrefs.GetInt("no.key." + (Action)i, (int)Defaults[i]);
                keys[i] = Enum.IsDefined(typeof(KeyCode), v) ? (KeyCode)v : Defaults[i];
            }
        }

        public static KeyCode Get(Action a) { Ensure(); return keys[(int)a]; }

        public static bool Allowed(KeyCode k) => k != KeyCode.None && Array.IndexOf(Reserved, k) < 0 && !(k >= KeyCode.JoystickButton0);

        // returns the action that lost the key in a swap (or -1)
        public static int Set(Action a, KeyCode k)
        {
            Ensure();
            if (!Allowed(k)) return -1;
            int other = Array.IndexOf(keys, k);
            if (other >= 0 && other != (int)a) keys[other] = keys[(int)a];
            keys[(int)a] = k;
            Save();
            return other == (int)a ? -1 : other;
        }

        public static void ResetAll()
        {
            Ensure();
            Array.Copy(Defaults, keys, Defaults.Length);
            Save();
        }

        static void Save()
        {
            for (int i = 0; i < keys.Length; i++) PlayerPrefs.SetInt("no.key." + (Action)i, (int)keys[i]);
            PlayerPrefs.Save();
        }

        public static bool Held(Action a) => Input.GetKey(Get(a));
        public static bool Down(Action a) => Input.GetKeyDown(Get(a));
        public static bool Up(Action a) => Input.GetKeyUp(Get(a));

        public static string Label(Action a) => Label(Get(a));

        public static string Label(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.LeftShift: return "L-Shift";
                case KeyCode.RightShift: return "R-Shift";
                case KeyCode.LeftControl: return "L-Ctrl";
                case KeyCode.RightControl: return "R-Ctrl";
                case KeyCode.LeftAlt: return "L-Alt";
                case KeyCode.RightAlt: return "R-Alt";
                case KeyCode.Mouse2: return "휠 클릭";
                case KeyCode.Mouse3: return "마우스 4";
                case KeyCode.Mouse4: return "마우스 5";
                case KeyCode.Mouse5: return "마우스 6";
                case KeyCode.Mouse6: return "마우스 7";
                case KeyCode.BackQuote: return "`";
                case KeyCode.CapsLock: return "Caps";
            }
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "Num " + (int)(k - KeyCode.Keypad0);
            return k.ToString();
        }

        // the key pressed this frame (for the rebinding prompt), None if nothing
        public static KeyCode Pressed()
        {
            if (!Input.anyKeyDown) return KeyCode.None;
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (k >= KeyCode.JoystickButton0) break;
                if (Input.GetKeyDown(k)) return k;
            }
            return KeyCode.None;
        }
    }
}
