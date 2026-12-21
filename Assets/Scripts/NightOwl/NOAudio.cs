using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Pooled one-shot audio, music crossfading and procedurally synthesized fallback clips.
    public class NOAudio : MonoBehaviour
    {
        public static NOAudio Instance { get; private set; }
        public AudioClip RadioOpen { get; private set; }
        public AudioClip RadioClose { get; private set; }

        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource uiSource;
        AudioSource musicA, musicB;
        AudioSource ambience;
        bool musicFlip;
        // Measured in a busy first wave at the default sliders (r55), the music came out at half the level of the
        // effects and was lost under the gunfire. At 1.8 it played level with them, and the shots and hits were
        // lost under it instead: at 1.2 the effects sit some 4 dB over it.
        const float MusicGain = 1.2f;
        float musicTarget = 0.5f;
        AudioClip currentMusic;
        AudioClip footstep;
        AudioLowPassFilter pauseFilter;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("SFX " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;
                s.rolloffMode = AudioRolloffMode.Linear;
                pool.Add(s);
            }
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.ignoreListenerPause = true;
            musicA = gameObject.AddComponent<AudioSource>();
            musicB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musicA, musicB })
            {
                m.loop = true;
                m.playOnAwake = false;
                m.volume = 0f;
                m.ignoreListenerPause = true;
            }
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.loop = true;
            ambience.volume = 0.35f;

            var cfg = NOConfig.Instance;
            if (cfg.hitMarker == null) cfg.hitMarker = NOSynth.Tick();
            if (cfg.killConfirm == null) cfg.killConfirm = NOSynth.KillDing();
            if (cfg.grenadeExplode == null) cfg.grenadeExplode = NOSynth.Explosion();
            if (cfg.enemyGrowl == null) cfg.enemyGrowl = NOSynth.Growl();
            if (cfg.enemyDeath == null) cfg.enemyDeath = NOSynth.Growl(0.6f, 0.7f);
            if (cfg.coreHit == null) cfg.coreHit = NOSynth.Thud();
            if (cfg.alarm == null) cfg.alarm = NOSynth.Alarm();
            if (cfg.playerHurt == null) cfg.playerHurt = NOSynth.Thud(0.25f);
            footstep = NOSynth.Step();
            RadioOpen = NOSynth.RadioStatic();
            RadioClose = NOSynth.Squelch();
        }

        void Start()
        {
            var amb = NOConfig.Instance;
            if (amb.musicCalm == null) amb.musicCalm = NOSynth.Drone();
        }

        // ---- mix: voice stealing by audible weight, per-clip spam limit, crowd loudness compression
        readonly Dictionary<AudioSource, float> weight = new Dictionary<AudioSource, float>();
        readonly Dictionary<AudioClip, (float t, int n)> recent = new Dictionary<AudioClip, (float, int)>();
        float busLoad;          // decaying sum of recently started one-shot volume
        const int PerClipBurst = 3;      // same clip at most 3x per 70 ms (horde deaths / hits)
        const float BurstWindow = 0.07f;

        // how loud this voice is for the listener right now (volume x distance falloff)
        float Audible(float volume, Vector3 pos, float spatial, float maxDistance)
        {
            if (spatial <= 0.01f) return volume;
            var l = listener != null && listener.isActiveAndEnabled ? listener : (listener = LiveListener());
            if (l == null) return volume;
            float d = Vector3.Distance(l.transform.position, pos);
            float fall = 1f - Mathf.Clamp01((d - 2f) / Mathf.Max(1f, maxDistance - 2f));
            return volume * Mathf.Lerp(1f, fall, spatial);
        }
        AudioListener listener;

        // The listener that is switched on. The title camera and the player's view each carry one, and "any listener"
        // was often the title camera's, long switched off: the master bus then sat on a dead listener and the mix
        // went out without its ceiling (three of four measured runs, r55).
        public static AudioListener LiveListener()
        {
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) return l;
            return null;
        }

        AudioSource NextSource(float audible)
        {
            AudioSource weakest = null;
            float weakestW = float.MaxValue;
            foreach (var s in pool)
            {
                if (!s.isPlaying) return s;
                float w = weight.TryGetValue(s, out var v) ? v : 0f;
                // older voices count for less (most of their energy is already spent)
                if (s.clip != null && s.clip.length > 0f) w *= 1f - 0.7f * Mathf.Clamp01(s.time / s.clip.length);
                if (w < weakestW) { weakestW = w; weakest = s; }
            }
            // every voice busy with something louder: drop the new sound instead of cutting an important one
            return audible > weakestW ? weakest : null;
        }

        public void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, float spatial, float maxDistance = 50f)
        {
            if (clip == null) return;
            float now = NOTime.Now;
            if (recent.TryGetValue(clip, out var r) && now - r.t < BurstWindow)
            {
                if (r.n >= PerClipBurst) return;
                recent[clip] = (r.t, r.n + 1);
            }
            else recent[clip] = (now, 1);
            // many sounds at once: each new one a little quieter so the sum doesn't clip into mush
            float comp = 1f / Mathf.Sqrt(1f + busLoad * 0.35f);
            float audible = Audible(volume, pos, spatial, maxDistance);
            var s = NextSource(audible);
            if (s == null) return;
            busLoad += audible;
            weight[s] = audible;
            Count(clip);
            s.transform.position = pos;
            s.clip = clip;
            s.volume = volume * comp * NOSettings.SfxVolume;
            s.pitch = pitch;
            s.spatialBlend = spatial;
            s.minDistance = 2f;
            s.maxDistance = maxDistance;
            s.Play();
        }

        float duck, duckHold;

        // pull the music down under radio calls, boss roars, big moments (amount 0..1, held for `hold` seconds)
        public void Duck(float amount, float hold)
        {
            duck = Mathf.Max(duck, Mathf.Clamp01(amount));
            duckHold = Mathf.Max(duckHold, hold);
        }

        public void PlayUI(AudioClip clip, float volume)
        {
            if (clip == null) return;
            uiSource.PlayOneShot(clip, volume * NOSettings.SfxVolume);
            Count(clip);
        }

        // -autotest-audio: how many times each clip was started, to see what a fight's sound is made of
        public static Dictionary<string, int> Tally;

        static void Count(AudioClip clip)
        {
            if (Tally == null) return;
            Tally.TryGetValue(clip.name, out int n);
            Tally[clip.name] = n + 1;
        }

        readonly AudioSource[] pitchVoices = new AudioSource[6];
        int pitchCursor;

        // 2D one-shot at a given pitch (pickup streaks, slot-machine ticks, rarity reveals)
        public void PlayUIPitched(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var src = pitchVoices[pitchCursor];
            if (src == null)
            {
                src = pitchVoices[pitchCursor] = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.ignoreListenerPause = true;
                src.spatialBlend = 0f;
            }
            pitchCursor = (pitchCursor + 1) % pitchVoices.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume * NOSettings.SfxVolume);
            Count(clip);
        }

        public void PlayFootstep(Vector3 pos) => PlayAt(NOConfig.Pick(NOConfig.Instance.footsteps) ?? footstep, pos, 0.22f, Random.Range(0.9f, 1.1f), 0f);

        public void PlayAmbience(AudioClip clip, float volume)
        {
            if (clip == null) return;
            ambience.clip = clip;
            ambience.volume = volume;
            ambience.Play();
        }

        // what the music is doing right now, for the autotest log
        public string MusicState
        {
            get
            {
                var active = musicFlip ? musicA : musicB;
                return $"{(currentMusic != null ? currentMusic.name : "none")} volume={active.volume:F2} playing={active.isPlaying} at={active.time:F1}s";
            }
        }

        public void PlayMusic(AudioClip clip, float volume)
        {
            musicTarget = volume;
            if (clip == currentMusic) return;
            currentMusic = clip;
            musicFlip = !musicFlip;
            var incoming = musicFlip ? musicA : musicB;
            var outgoing = musicFlip ? musicB : musicA;
            StopAllCoroutines();
            StartCoroutine(Crossfade(incoming, outgoing, clip));
        }

        IEnumerator Crossfade(AudioSource incoming, AudioSource outgoing, AudioClip clip)
        {
            if (clip != null)
            {
                incoming.clip = clip;
                incoming.volume = 0f;
                incoming.Play();
            }
            float t = 0f;
            float startOut = outgoing.volume;
            while (t < 2f)
            {
                t += NOTime.Delta;
                float k = t / 2f;
                if (clip != null) incoming.volume = Mathf.Lerp(0f, musicTarget * MusicGain * NOSettings.MusicVolume, k);
                outgoing.volume = Mathf.Lerp(startOut, 0f, k);
                yield return null;
            }
            outgoing.Stop();
        }

        AudioSource heart;
        float danger, busCheck;

        void Update()
        {
            // low HP: heartbeat swells and speeds up, the music ducks under it
            var g = NOGame.Instance;
            var p = g != null ? g.Player : null;
            float want = 0f;
            if (p != null && !p.IsDead && (g.State == GameState.Wave || g.State == GameState.Ready))
            {
                float hp01 = p.Health / Mathf.Max(1f, p.MaxHealth);
                want = Mathf.Clamp01((0.35f - hp01) / 0.3f);
            }
            danger = Mathf.MoveTowards(danger, want, NOTime.Delta * 1.5f);
            if (heart == null && danger > 0f)
            {
                heart = gameObject.AddComponent<AudioSource>();
                heart.clip = NOSynth.Heartbeat();
                heart.loop = true;
                heart.playOnAwake = false;
            }
            if (heart != null)
            {
                heart.volume = danger * 0.75f;
                heart.pitch = 1f + danger * 0.45f;
                if (danger > 0.01f && !heart.isPlaying) heart.Play();
                else if (danger <= 0.01f && heart.isPlaying) heart.Stop();
            }
            busLoad = Mathf.MoveTowards(busLoad, 0f, busLoad * 6f * NOTime.Delta + 0.01f);
            // the listener moves between cameras (title, player): whichever one is live carries the master bus
            busCheck -= NOTime.Delta;
            if (busCheck <= 0f)
            {
                busCheck = 0.25f;
                var live = LiveListener();
                if (live != null && live.GetComponent<NOMasterBus>() == null) live.gameObject.AddComponent<NOMasterBus>();
            }
            duckHold -= NOTime.Delta;
            if (duckHold <= 0f) duck = Mathf.MoveTowards(duck, 0f, NOTime.Delta * 0.8f);
            var active = musicFlip ? musicA : musicB;
            if (active.isPlaying && currentMusic != null)
                active.volume = Mathf.MoveTowards(active.volume, musicTarget * MusicGain * NOSettings.MusicVolume * (1f - danger * 0.55f) * (1f - duck),
                    NOTime.Delta * (duck > 0.01f ? 1.6f : 0.5f));
        }

        public void SetPausedMix(bool paused)
        {
            AudioListener.pause = paused;
        }
    }

    // A soft ceiling on the audio listener: what would pass 0.7 of full scale is bent under 1 instead of clipping (a
    // spray of fire or a blast peaks at 1 to 1.6 before it). Up to r55 it lifted the mix threefold as well, on a
    // reading taken at this PC's 11% master volume and taken for the default (the listener's volume comes before
    // its filters): at the default volume that pinned every fight to the ceiling.
    public class NOMasterBus : MonoBehaviour
    {
        const float Knee = 0.7f;

        public static float Shape(float x)
        {
            float a = x < 0f ? -x : x;
            return a <= Knee ? x : (x < 0f ? -1f : 1f) * (Knee + (1f - Knee) * (float)System.Math.Tanh((a - Knee) / (1f - Knee)));
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Shape(data[i]);
        }
    }

    // Tiny synthesizer for sounds the project does not ship with.
    public static class NOSynth
    {
        const int Rate = 44100;

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise() => Random.value * 2f - 1f;

        // Walkie-talkie "chi-ji-jik": band-passed (telephone band), overdriven, bit-crushed static
        // chopped into three bursts, so it reads as a radio key-up rather than plain noise.
        public static AudioClip RadioStatic(float length = 0.3f)
        {
            // biquad band-pass, f0 ~ 1.8 kHz, Q ~ 1.6
            float f0 = 1800f, q = 1.6f;
            float w0 = 2f * Mathf.PI * f0 / Rate, alpha = Mathf.Sin(w0) / (2f * q), cos = Mathf.Cos(w0);
            float b0 = alpha, b2 = -alpha, a0 = 1f + alpha, a1 = -2f * cos, a2 = 1f - alpha;
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f, held = 0f;
            int holdCounter = 0;
            return Make("radio", length, t =>
            {
                float x = Noise();
                float y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                // overdrive
                float d = (float)System.Math.Tanh(y * 9f);
                // sample-and-hold bit crush (~7 kHz, 5-bit)
                if (holdCounter-- <= 0)
                {
                    holdCounter = 6;
                    held = Mathf.Round(d * 16f) / 16f;
                }
                // three chopped bursts: chi - ji - jik
                float ms = t * 1000f;
                float gate = ms < 55f ? 1f : ms < 75f ? 0.12f : ms < 140f ? 0.85f : ms < 158f ? 0.1f : 1f;
                float env = Mathf.Clamp01(t * 400f) * Mathf.Clamp01((length - t) * 25f);
                // subtle crackle pops
                float pop = Random.value < 0.004f ? Noise() * 1.5f : 0f;
                return (held * gate + pop) * env * 0.55f;
            });
        }

        // end-of-transmission "roger" beep + tiny squelch tail
        public static AudioClip Squelch()
        {
            return Make("roger", 0.16f, t =>
            {
                float beep = t < 0.07f ? Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 1250f)) * 0.18f * Mathf.Clamp01(t * 300f) : 0f;
                float tail = t >= 0.08f ? Noise() * 0.25f * Mathf.Clamp01((0.16f - t) * 30f) : 0f;
                return beep + tail;
            });
        }

        static AudioClip steam, grind, zap;
        static readonly System.Collections.Generic.Dictionary<float, AudioClip> hums = new System.Collections.Generic.Dictionary<float, AudioClip>();

        // pressurised steam release
        public static AudioClip SteamHiss()
        {
            if (steam != null) return steam;
            float lp = 0f;
            steam = Make("steam", 2.4f, t =>
            {
                float n = Noise();
                lp += (n - lp) * 0.7f;
                float hiss = n - lp * 0.6f;
                float env = Mathf.Clamp01(t * 20f) * Mathf.Exp(-t * 1.2f);
                return hiss * env * 0.5f;
            });
            return steam;
        }

        // heavy metal door grinding along its track
        public static AudioClip Grind()
        {
            if (grind != null) return grind;
            float lp = 0f;
            grind = Make("grind", 2.6f, t =>
            {
                lp += (Noise() - lp) * 0.05f;
                float rumble = Mathf.Sin(t * 2f * Mathf.PI * (48f + Mathf.Sin(t * 7f) * 6f)) * 0.5f;
                float scrape = Mathf.Sin(t * 2f * Mathf.PI * 310f + Mathf.Sin(t * 53f) * 4f) * 0.12f * (0.5f + 0.5f * Mathf.Sin(t * 13f));
                float chatter = (Mathf.Repeat(t * 11f, 1f) < 0.12f ? 1f : 0.35f);
                float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((2.6f - t) * 3f);
                return (rumble * chatter + lp * 1.4f + scrape) * env * 0.6f;
            });
            return grind;
        }

        public static AudioClip HumLoop(float freq, float gain = 0.5f)
        {
            if (hums.TryGetValue(freq, out var c)) return c;
            c = Make("hum" + freq, 4f, t =>
                (Mathf.Sin(t * 2f * Mathf.PI * freq) * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * freq * 2f) * 0.25f + Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * freq * 3f)) * 0.05f) * gain);
            hums[freq] = c;
            return c;
        }

        // electrical short / sputter
        public static AudioClip Zap()
        {
            if (zap != null) return zap;
            zap = Make("zap", 0.45f, t =>
            {
                float gate = Mathf.Repeat(t * 37f, 1f) < 0.4f ? 1f : 0f;
                return (Noise() * 0.6f + Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 180f)) * 0.3f) * gate * Mathf.Exp(-t * 6f) * 0.6f;
            });
            return zap;
        }

        // bright synth arpeggio (C-E-G-C) for level-ups, and a rarity chord for chest reveals
        static AudioClip levelArp;
        public static AudioClip LevelUpArp() => levelArp != null ? levelArp : (levelArp = Make("lvl", 0.62f, t =>
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            int i = Mathf.Min(3, (int)(t / 0.09f));
            float lt = t - i * 0.09f;
            float f = notes[i];
            float tone = Mathf.Sin(t * 2f * Mathf.PI * f) * 0.5f + Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * f * 0.5f)) * 0.12f + Mathf.Sin(t * 2f * Mathf.PI * f * 2f) * 0.15f;
            float env = Mathf.Exp(-lt * (i == 3 ? 5f : 18f));
            return tone * env * 0.55f;
        }));

        static readonly AudioClip[] rarityChords = new AudioClip[5];
        public static AudioClip RarityChord(Rarity r)
        {
            int k = (int)r;
            if (rarityChords[k] != null) return rarityChords[k];
            float root = 392f * Mathf.Pow(1.12246f, k);   // climbs a step per tier
            float len = 0.5f + k * 0.18f;
            return rarityChords[k] = Make("rar" + k, len, t =>
            {
                float s = Mathf.Sin(t * 2f * Mathf.PI * root) + Mathf.Sin(t * 2f * Mathf.PI * root * 1.26f) * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * root * 1.5f) * 0.7f;
                if (k >= 3) s += Mathf.Sin(t * 2f * Mathf.PI * root * 2f) * 0.5f * (0.5f + 0.5f * Mathf.Sin(t * 40f));
                return s * Mathf.Exp(-t * (4.5f - k * 0.6f)) * 0.22f;
            });
        }

        static AudioClip critTing;
        public static AudioClip CritTing() => critTing != null ? critTing : (critTing = Make("crit", 0.2f, t =>
            (Mathf.Sin(t * 2f * Mathf.PI * 2637f) * 0.45f + Mathf.Sin(t * 2f * Mathf.PI * 3951f) * 0.3f + Mathf.Sin(t * 2f * Mathf.PI * 1318f) * 0.25f) * Mathf.Exp(-t * 22f) * 0.7f));

        static AudioClip shatter;

        // breakable props: a crunchy noise hit plus a few glassy clinks
        public static AudioClip Shatter()
        {
            if (shatter != null) return shatter;
            float lp = 0f;
            var rnd = new System.Random(7);
            float[] clinkT = { 0.02f, 0.07f, 0.13f, 0.2f }, clinkF = { 3100f, 4200f, 2600f, 5200f };
            shatter = Make("shatter", 0.6f, t =>
            {
                float n = Noise();
                lp += (n - lp) * 0.35f;
                float crunch = (n - lp) * Mathf.Exp(-t * 18f) * 0.7f + lp * Mathf.Exp(-t * 30f) * 0.6f;
                float clink = 0f;
                for (int i = 0; i < clinkT.Length; i++)
                    if (t > clinkT[i]) clink += Mathf.Sin((t - clinkT[i]) * 2f * Mathf.PI * clinkF[i]) * Mathf.Exp(-(t - clinkT[i]) * 40f) * 0.25f;
                return crunch + clink;
            });
            return shatter;
        }

        static AudioClip heartbeat;

        // "lub-dub": two low sine thumps, then silence
        public static AudioClip Heartbeat() => heartbeat != null ? heartbeat : (heartbeat = Make("heart", 0.9f, t =>
        {
            float a = t < 0.16f ? Mathf.Sin(t * 2f * Mathf.PI * 52f) * Mathf.Exp(-t * 26f) : 0f;
            float t2 = t - 0.24f;
            float b = t2 > 0f && t2 < 0.16f ? Mathf.Sin(t2 * 2f * Mathf.PI * 44f) * Mathf.Exp(-t2 * 30f) * 0.75f : 0f;
            return (a + b) * 0.95f;
        }));

        public static AudioClip Tick() => Make("tick", 0.06f, t => Mathf.Sin(t * 2f * Mathf.PI * 2400f) * Mathf.Exp(-t * 70f) * 0.6f);

        static AudioClip pop;

        // a kill: the body bursts - a snap, a falling blip and a puff of noise
        public static AudioClip Pop() => pop != null ? pop : (pop = Make("pop", 0.17f, t =>
        {
            float snap = Noise() * Mathf.Exp(-t * 300f) * 0.7f;
            float blip = Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(640f, 140f, Mathf.Clamp01(t * 9f))) * Mathf.Exp(-t * 24f);
            float puff = Noise() * Mathf.Exp(-t * 50f) * 0.45f;
            return (snap + blip * 0.8f + puff) * 0.75f;
        }));

        public static AudioClip KillDing() => Make("kill", 0.25f, t =>
            (Mathf.Sin(t * 2f * Mathf.PI * 1320f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 1980f) * 0.3f) * Mathf.Exp(-t * 14f) * 0.6f);

        public static AudioClip Explosion()
        {
            float lp = 0f;
            return Make("boom", 1.6f, t =>
            {
                lp += (Noise() - lp) * Mathf.Lerp(0.5f, 0.02f, Mathf.Clamp01(t * 2f));
                float sub = Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(70f, 30f, t)) * Mathf.Exp(-t * 4f);
                return (lp * 1.6f + sub) * Mathf.Exp(-t * 2.6f) * 0.9f;
            });
        }

        public static AudioClip Growl(float length = 0.9f, float pitch = 1f)
        {
            float lp = 0f;
            return Make("growl", length, t =>
            {
                lp += (Noise() - lp) * 0.08f;
                float f = 90f * pitch + Mathf.Sin(t * 23f) * 20f;
                float voice = Mathf.Sin(t * 2f * Mathf.PI * f) * (0.6f + lp);
                float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((length - t) * 4f);
                return voice * env * 0.45f + lp * env * 0.6f;
            });
        }

        public static AudioClip Thud(float vol = 0.7f) => Make("thud", 0.35f, t =>
            (Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(160f, 50f, t * 3f)) + Noise() * 0.3f * Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 12f) * vol);

        public static AudioClip Alarm() => Make("alarm", 1.2f, t =>
            Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * (t % 0.4f < 0.2f ? 660f : 520f))) * 0.18f * Mathf.Clamp01((1.2f - t) * 5f));

        public static AudioClip Step()
        {
            float lp = 0f;
            return Make("step", 0.12f, t =>
            {
                lp += (Noise() - lp) * 0.25f;
                return (lp * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 90f) * 0.5f) * Mathf.Exp(-t * 45f);
            });
        }

        public static AudioClip Drone() => Make("drone", 8f, t =>
            (Mathf.Sin(t * 2f * Mathf.PI * 55f) * 0.3f + Mathf.Sin(t * 2f * Mathf.PI * 82.5f) * 0.2f) * (0.7f + 0.3f * Mathf.Sin(t * 0.785f)) * 0.5f);
    }
}
