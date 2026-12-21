using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // Settings › 키 설정: click an action's key, press the new key (Esc cancels). A key already in use swaps over.
    public partial class NOUI
    {
        RectTransform keyPanel;
        readonly List<TextMeshProUGUI> keyLabels = new List<TextMeshProUGUI>();
        TextMeshProUGUI keyHint;
        int capturing = -1;
        float captureArmed;

        void BuildKeyBinds(RectTransform settingsPanel)
        {
            keyPanel = NOUIKit.Rect(settingsPanel, "Key Binds", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1620, 720));
            var bg = keyPanel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.03f, 0.05f, 0.97f);
            NOUIKit.Frame(keyPanel, NOUIKit.AccentGold, 0.9f);
            NOUIKit.Text(keyPanel, "T", "키 설정", 30, NOUIKit.Ivory, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(800, 40));
            keyHint = NOUIKit.Text(keyPanel, "Hint", "", 16, NOUIKit.Muted, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -66), new Vector2(1300, 26));
            keyLabels.Clear();
            int n = NOKeys.Count, half = (n + 1) / 2;
            for (int i = 0; i < n; i++)
            {
                int col = i < half ? 0 : 1, row = i < half ? i : i - half;
                float x = col == 0 ? -360f : 360f, y = 225f - row * 60f;
                NOUIKit.Text(keyPanel, "Name", NOKeys.Names[i], 19, NOUIKit.Ivory, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x - 120f, y), new Vector2(400, 30));
                int idx = i;
                var b = NOUIKit.Button(keyPanel, "Key", "", new Vector2(0.5f, 0.5f), new Vector2(x + 190f, y), new Vector2(200, 46), NOUIKit.AccentGold, () => BeginCapture(idx), 20);
                keyLabels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
            }
            NOUIKit.Button(keyPanel, "Reset", "기본값으로", new Vector2(0.5f, 0f), new Vector2(-170, 44), new Vector2(300, 54), Red, () =>
            {
                NOKeys.ResetAll();
                capturing = -1;
                RefreshKeyLabels();
                NOAudio.Instance.PlayUI(NOConfig.Instance.uiClick, 0.6f);
            }, 22);
            NOUIKit.Button(keyPanel, "Close", "닫기", new Vector2(0.5f, 0f), new Vector2(170, 44), new Vector2(300, 54), Amber, () =>
            {
                capturing = -1;
                keyPanel.gameObject.SetActive(false);
            }, 22);
            keyPanel.gameObject.SetActive(false);
        }

        void ToggleKeyBinds()
        {
            bool open = !keyPanel.gameObject.activeSelf;
            keyPanel.gameObject.SetActive(open);
            if (open) { keyPanel.SetAsLastSibling(); capturing = -1; RefreshKeyLabels(); }
        }

        void BeginCapture(int i)
        {
            capturing = i;
            captureArmed = NOTime.Now + 0.15f;   // ignore the click that opened the prompt
            RefreshKeyLabels();
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiHover, 0.5f);
        }

        void RefreshKeyLabels()
        {
            for (int i = 0; i < keyLabels.Count; i++)
                keyLabels[i].text = i == capturing ? "<color=#FFC873>키 입력…</color>" : NOKeys.Label((NOKeys.Action)i);
            if (keyHint != null)
                keyHint.text = capturing >= 0 ? $"'{NOKeys.Names[capturing]}'에 쓸 키를 누르세요  ·  Esc 취소" : "바꿀 동작의 키를 클릭  ·  이미 쓰는 키를 고르면 두 동작의 키가 서로 바뀝니다  ·  게임패드는 고정";
            RefreshControlsGuide();
        }

        // called from NOUI.Update while the settings screen is up
        void UpdateKeyCapture()
        {
            if (capturing < 0 || keyPanel == null || !keyPanel.gameObject.activeInHierarchy || NOTime.Now < captureArmed) return;
            var k = NOKeys.Pressed();
            if (k == KeyCode.None) return;
            if (k == KeyCode.Escape) { capturing = -1; RefreshKeyLabels(); return; }
            if (!NOKeys.Allowed(k)) { NOAudio.Instance.PlayUI(NOConfig.Instance.uiDenied, 0.6f); return; }
            int swapped = NOKeys.Set((NOKeys.Action)capturing, k);
            if (swapped >= 0) Toast($"'{NOKeys.Names[swapped]}' 키가 {NOKeys.Label((NOKeys.Action)swapped)}(으)로 바뀌었습니다", NOUIKit.AccentGold);
            capturing = -1;
            RefreshKeyLabels();
            NOAudio.Instance.PlayUI(NOConfig.Instance.uiBuy, 0.6f);
        }

        public bool CapturingKey => capturing >= 0;

        public void DebugKeys(bool open)
        {
            if (keyPanel == null) return;
            keyPanel.gameObject.SetActive(!open);
            ToggleKeyBinds();
            if (!open) keyPanel.gameObject.SetActive(false);
        }
    }
}
