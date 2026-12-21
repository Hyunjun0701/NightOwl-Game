using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    public enum Speaker { Mina = 0, Raven = 1 }

    // Radio chatter from the operator (Mina) and the commander (Raven), driven by game events.
    public class NOComms : MonoBehaviour
    {
        public static NOComms Instance { get; private set; }

        public static readonly string[] Names = { "미나 // 관제관", "레이븐 // 지휘관" };
        public static readonly Color[] Colors = { new Color(1f, 0.35f, 0.85f), new Color(0.35f, 0.85f, 1f) };

        struct Line
        {
            public Speaker who;
            public string text;
            public int priority;
        }

        readonly List<Line> queue = new List<Line>();
        float busyUntil;
        float idleTimer = 35f;
        readonly HashSet<string> once = new HashSet<string>();
        bool coreHalfSaid, coreCriticalSaid;
        float lastCoreHitLine = -99f, lastLowHpLine = -99f;

        void Awake() => Instance = this;

        public void Say(Speaker who, string text, int priority = 1)
        {
            if (NOGame.AutoTest && queue.Count > 3) return;
            // high priority lines jump the queue
            var line = new Line { who = who, text = text, priority = priority };
            if (priority >= 3) queue.Insert(0, line);
            else queue.Add(line);
            if (queue.Count > 4) queue.RemoveAt(queue.Count - 1);
        }

        public void SayOnce(string key, Speaker who, string text, int priority = 1)
        {
            if (once.Add(key)) Say(who, text, priority);
        }

        void Update()
        {
            var g = NOGame.Instance;
            if (g == null || g.Paused) return;
            if (NOTime.Now >= busyUntil && queue.Count > 0)
            {
                var l = queue[0];
                queue.RemoveAt(0);
                float dur = Mathf.Clamp(1.6f + l.text.Length * 0.07f, 2.6f, 5.5f);
                busyUntil = NOTime.Now + dur + 0.4f;
                NOUI.Instance.ShowComms((int)l.who, Names[(int)l.who], l.text, Colors[(int)l.who], dur);
                NOAudio.Instance.PlayUI(NOAudio.Instance.RadioOpen, 0.45f);
                NOAudio.Instance.Duck(0.22f, dur);   // the line is readable over the music
            }

            if (g.State == GameState.Wave)
            {
                idleTimer -= Time.deltaTime;
                if (idleTimer <= 0f)
                {
                    idleTimer = Random.Range(28f, 45f);
                    IdleChatter(g);
                }
                // core status
                float c = g.Core.Health01;
                if (!coreHalfSaid && c < 0.5f)
                {
                    coreHalfSaid = true;
                    Say(Speaker.Raven, "코어 내구도 절반 이하다. 무슨 수를 써서라도 버텨!", 3);
                }
                if (!coreCriticalSaid && c < 0.25f)
                {
                    coreCriticalSaid = true;
                    Say(Speaker.Mina, "코어가 무너지기 직전이야!! 플랫폼으로 돌아가!", 3);
                }
                var p = g.Player;
                if (!p.IsDead && p.Health / p.MaxHealth < 0.3f && Time.time - lastLowHpLine > 25f)
                {
                    lastLowHpLine = Time.time;
                    Say(Speaker.Mina, Pick("생체 신호가 위험해! 엄폐하고 회복해!", "피가 너무 많이 빠졌어, 올빼미. 물러서!"), 2);
                }
            }
        }

        void IdleChatter(NOGame g)
        {
            // which gate has the most enemies on the ground floor?
            int[] counts = new int[4];
            foreach (var e in g.Alive)
            {
                if (e == null) continue;
                Vector3 p = e.transform.position;
                int gate = Mathf.Abs(p.z) > Mathf.Abs(p.x) ? (p.z > 0 ? 0 : 2) : (p.x > 0 ? 1 : 3);
                counts[gate]++;
            }
            int best = 0;
            for (int i = 1; i < 4; i++) if (counts[i] > counts[best]) best = i;
            if (counts[best] >= 5)
                Say(Speaker.Mina, $"{NOGame.GateKorean((Gate)best)} 쪽에 떼가 몰리고 있어. {counts[best]}마리 이상!");
            else
                Say(Speaker.Raven, Pick("탄약 확인해. 재장전 타이밍 놓치지 마.", "포탑이 버티는 동안 네가 머리를 노려.", "비 때문에 센서가 흐려. 눈으로 확인해.", "그 레일건, 일렬로 선 놈들한테 써봐."));
        }

        static string Pick(params string[] options) => options[Random.Range(0, options.Length)];

        // ------------------------------------------------------------------ event hooks

        public void OnIntro()
        {
            Say(Speaker.Raven, NOArena.IsMegacity ? $"올빼미, 들리나? {NOStages.SectorWith("이", "가")} 감염체로 뒤덮였다. 움직이면서 사냥하고, 상자를 털어 강해져라." : "올빼미, 들리나? 스팀 아크 코어가 이 구역의 마지막 전력원이다. 무슨 일이 있어도 지켜내.", 2);
            if (NOGame.Instance.CanBuildTurrets)
                Say(Speaker.Mina, "개틀링 키트 하나 챙겨뒀어. Z로 홀로그램을 띄워 아무 바닥에나 박아. 키트가 없으면 크레딧으로 바로 지어져. 건설 중엔 좀비가 부술 수 있으니 지켜줘!", 2);
            else
                Say(Speaker.Mina, "자판기랑 드럼통은 부수면 크레딧이 쏟아져. 빨간 통은 터지니까 놈들이 몰렸을 때 쏴!", 2);
        }

        public void OnWaveStart(WaveDef w, int index)
        {
            string gates = "";
            foreach (var g in w.gates) gates += (gates.Length > 0 ? "·" : "") + NOGame.GateKorean(g);
            if (NOWaves.Source.IsFinal(index))
                Say(Speaker.Raven, $"마지막 파도다. 이것만 막으면 {NOStages.SectorWith("은", "는")} 안전해진다. 전부 쏟아부어!", 3);
            else if (w.boss)
                Say(Speaker.Raven, $"보스 웨이브다. 타이탄 {w.titans}체. 장판을 보고 피해!", 3);
            else
                Say(Speaker.Mina, NOArena.IsMegacity
                    ? Pick("지면 진동 감지! 발밑에서 올라온다!", "감염체 신호 급증… 사방에서 솟아오르고 있어!", "땅이 갈라진다! 서로 등 맡겨!")
                    : Pick($"{gates} 게이트 개방! 좀비가 몰려오고 있어!", $"감염체 신호 급증… {gates} 쪽에서 온다!", $"{gates} 블라스트 도어가 뚫렸어! 온다, 올빼미!"), 3);
            if (index == 1 && NOArena.IsMegacity) SayOnce("altars", Speaker.Raven, "맵에 제단이 있다. 붉은 도전 제단은 엘리트를 불러내고 황금 상자를 준다. 금빛 탐욕 제단은 전리품을 늘리는 대신 놈들을 끌어모은다. [E] 길게.", 2);
            if (w.runners > 0) SayOnce("runner", Speaker.Mina, "빠른 놈들이 섞여 있어. 러너다, 가까이 붙기 전에 끊어!");
            if (w.bruisers > 0) SayOnce("bruiser", Speaker.Raven, "중장갑 개체 확인. 저놈들은 포탑부터 부순다. 우선 처리해.");
        }

        public void OnTitan(Gate gate)
        {
            Say(Speaker.Raven, $"타이탄급 감염체… {NOGame.GateKorean(gate)} 게이트다. 걸어다니는 요새야, 모든 화력을 집중해!", 4);
        }

        public void OnCoreHit()
        {
            if (Time.time - lastCoreHitLine < 30f) return;
            lastCoreHitLine = Time.time;
            Say(Speaker.Mina, Pick("코어가 공격받고 있어! 플랫폼 확인해!", "놈들이 코어에 붙었어! 떼어내!"), 3);
        }

        public void OnTurretDestroyed() => Say(Speaker.Mina, Pick("포탑 하나 날아갔어. 다시 설치해!", "포탑 신호 소실! 새로 깔아줘."), 2);

        public void OnCombo(int combo)
        {
            if (combo == 6) Say(Speaker.Raven, Pick("좋은 솜씨군, 올빼미.", "그렇지. 그 리듬 유지해."));
            if (combo == 12) Say(Speaker.Mina, "와… 방금 그거 기록해 둘게!");
        }

        public void OnWaveClear(int index)
        {
            Say(Speaker.Mina, Pick("웨이브 정리 완료. 잠깐 숨 돌려.", "구역 조용해졌어. 보급 챙겨."), 2);
            if (index == 0 && NOArena.IsMegacity) SayOnce("lifts", Speaker.Mina, "순환도로의 주황 빛기둥은 그래브 리프트야. 타면 옥상까지 한 번에 날아가. 옥상에도 보급품이 있어!", 2);
            if (index >= 2) Say(Speaker.Raven, Pick("잘했다. 다음 파도는 더 크다.", "강화 모듈을 골라라. 다음이 진짜다."));
        }

        public void OnEnd(bool victory)
        {
            if (victory) Say(Speaker.Raven, "섹터 확보. 오늘 밤도 네가 이 도시를 지켰다, 올빼미.", 4);
            else Say(Speaker.Mina, "코어 신호 소실… 올빼미, 철수해! 철수하라고!!", 4);
        }
    }
}
