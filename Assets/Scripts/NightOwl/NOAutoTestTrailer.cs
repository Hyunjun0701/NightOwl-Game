using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace NightOwl
{
    // -autotest-trailer: footage for the gameplay video; Tools/make_trailer.py cuts it and lays the music over it.
    // Rendered offline: Time.captureFramerate steps the clock 1/60 s per frame however long a frame takes, so a busy PC
    // drops nothing, and AudioRenderer renders the sound in the same steps. Every frame goes straight into ffmpeg (PATH).
    //   -autotest-trailer-fight: the fight only (the other operatives): no title, operative select or first-person part
    public partial class NOAutoTest
    {
        const int TrailerFps = 60;
        bool trailer, trailerRolling;
        int trailerFrame;   // frames written so far: the video's clock
        int trailerWave;    // the frame the wave began at
        StreamWriter trailerMarks;

        // the edit finds its scenes by these
        void TrailerMark(string label)
        {
            trailerMarks.WriteLine($"{label}\t{trailerFrame}");
            Log($"trailer mark {label} frame={trailerFrame}");
        }

        IEnumerator TrailerWait(float seconds)
        {
            int until = trailerFrame + Mathf.RoundToInt(seconds * TrailerFps);
            while (trailerFrame < until) yield return null;
        }

        IEnumerator Trailer()
        {
            trailer = trailerRolling = true;
            bool fightOnly = NOGame.HasArg("-autotest-trailer-fight");
            string dir = Path.Combine(outDir, "trailer");
            Directory.CreateDirectory(dir);
            trailerMarks = new StreamWriter(Path.Combine(dir, "marks.txt"), false) { AutoFlush = true };
            // one music track is laid over the cuts in the edit; none of this is saved
            NOSettings.MusicVolume = 0f;
            NOSettings.SfxVolume = 1f;
            AudioListener.volume = 0.8f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureFramerate = TrailerFps;
            var rec = StartCoroutine(TrailerRecord(dir));
            var game = NOGame.Instance;
            yield return TrailerWait(1f);
            if (fightOnly) game.StartGame();
            else
            {
                TrailerMark("title");
                yield return TrailerWait(7f);
                NOUI.Instance.ShowClassSelect();
                TrailerMark("select");
                yield return TrailerWait(5f);
                NOUI.Instance.DebugPickClass(game.SelectedClass);
            }
            // a city run starts on the HQ roof; the fight the video is about happens down in the plaza, at the core's foot
            trailerCentre = trailerStart = game.Arena.playerStart;
            if (NOArena.IsCity)
            {
                trailerCentre = game.Arena.CorePosition + new Vector3(0f, -3.2f, 0f);
                trailerStart = trailerCentre + new Vector3(0f, 0f, -8.5f);
                if (NavMesh.SamplePosition(trailerStart, out var ground, 6f, NavMesh.AllAreas)) trailerStart = ground.position;
                game.Player.Teleport(trailerStart, Vector3.forward);
            }
            TrailerMark("intro");
            while (game.State != GameState.Ready) yield return null;
            NOInput.Bot = bot;
            TrailerMark("ready");
            while (game.State != GameState.Wave) yield return null;
            TrailerMark("wave");
            trailerWave = trailerFrame;
            if (fightOnly) yield return TrailerWait(45f);
            else
            {
                yield return TrailerWait(50f);
                game.Player.SetThirdPerson(false);
                TrailerMark("first");
                yield return TrailerWait(10f);
                game.Player.SetThirdPerson(true);
                TrailerMark("third");
                yield return TrailerWait(12f);
            }
            trailerRolling = false;
            yield return rec;
            trailerMarks.Close();
            Log($"trailer frames={trailerFrame} seconds={trailerFrame / (float)TrailerFps:F1}");
            Finish();
        }

        IEnumerator TrailerRecord(string dir)
        {
            int w = Screen.width, h = Screen.height;
            var rt = new RenderTexture(w, h, 0);
            var frame = new byte[w * h * 4];
            var mode = AudioSettings.speakerMode;
            int channels = mode == AudioSpeakerMode.Mono ? 1 : mode == AudioSpeakerMode.Quad ? 4 : mode == AudioSpeakerMode.Surround ? 5
                : mode == AudioSpeakerMode.Mode5point1 ? 6 : mode == AudioSpeakerMode.Mode7point1 ? 8 : 2;
            File.WriteAllText(Path.Combine(dir, "info.txt"), $"fps={TrailerFps}\nwidth={w}\nheight={h}\nrate={AudioSettings.outputSampleRate}\nchannels={channels}\n");
            // a readback hands the rows over bottom first, raw video wants the top first; where UVs start at the top (D3D)
            // the backbuffer copy is upside down already and the two cancel
            string flip = SystemInfo.graphicsUVStartsAtTop ? "" : "-vf vflip ";
            var enc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ffmpeg",
                $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {w}x{h} -r {TrailerFps} -i - {flip}-c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{Path.Combine(dir, "video.mp4")}\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
            var video = enc.StandardInput.BaseStream;
            AudioRenderer.Start();
            using (var audio = File.Create(Path.Combine(dir, "audio.f32")))
            {
                while (trailerRolling)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                    var req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                    req.WaitForCompletion();
                    req.GetData<byte>().CopyTo(frame);
                    video.Write(frame, 0, frame.Length);
                    var pcm = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * channels, Allocator.Temp);
                    AudioRenderer.Render(pcm);
                    byte[] bytes = pcm.Reinterpret<byte>(sizeof(float)).ToArray();
                    pcm.Dispose();
                    audio.Write(bytes, 0, bytes.Length);
                    trailerFrame++;
                }
            }
            AudioRenderer.Stop();
            video.Close();
            enc.WaitForExit();
            rt.Release();
            Time.captureFramerate = 0;
        }

        // the solo level-up beat: the world stops while the cards are up
        IEnumerator TrailerLevelUp()
        {
            Time.timeScale = 0f;
            TrailerMark("levelup");
            yield return TrailerWait(2.8f);
            Time.timeScale = 1f;
        }

        Vector3[] trailerPath;
        int trailerCorner, trailerRepath, trailerRetarget, trailerTour;
        float trailerSide = 1f;
        Vector3 trailerStuckAt, trailerCentre, trailerStart;
        NavMeshPath trailerNav;
        static readonly float[] TrailerTurns = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };

        // plays for the camera: keeps moving, kites the horde and turns onto targets like a hand on a mouse
        void TrailerDrive(NOGame game)
        {
            var p = game.Player;
            bot.move = Vector2.zero;
            bot.look = Vector2.zero;
            bot.fire = bot.aim = bot.sprint = false;
            if (NOInput.Bot == null || p.IsDead || Time.timeScale <= 0f) return;
            bool melee = p.Weapons.Melee;
            // god mode, but the bar creeps back instead of snapping to full
            if (god && p.Health < p.MaxHealth * 0.6f) p.Heal(2f);
            if (god && !melee && p.Weapons.Current.reserve < 40) p.Weapons.AddAmmoPack();
            if (p.Weapons.Current.mag == 0) bot.reload = true;

            Transform cam = p.Cam.transform;
            Vector3 pos = p.transform.position;
            if (target != null && (target.IsDead || !target.isActiveAndEnabled)) target = null;
            if (target == null || --trailerRetarget <= 0)
            {
                target = TrailerTarget(game, cam, 60f);
                trailerRetarget = 40;
            }
            Vector3 move = TrailerRoute(game, pos, melee);
            if (move != Vector3.zero)
            {
                bot.move = new Vector2(Vector3.Dot(move, p.transform.right), Vector3.Dot(move, p.transform.forward));
                bot.sprint = target == null;
            }

            Vector3 look = target != null ? target.AimPoint + Vector3.up * 0.1f - cam.position : move;
            if (look == Vector3.zero) return;
            Vector3 flat = new Vector3(look.x, 0f, look.z);
            float yawErr = Vector3.SignedAngle(new Vector3(cam.forward.x, 0f, cam.forward.z), flat, Vector3.up);
            float pitchNow = cam.eulerAngles.x > 180f ? cam.eulerAngles.x - 360f : cam.eulerAngles.x;
            // never tipped steeply at something by the feet: the shot keeps the street and the signs in it
            float pitchErr = (target != null ? Mathf.Clamp(-Mathf.Atan2(look.y, flat.magnitude) * Mathf.Rad2Deg, -14f, 28f) : 5f) - pitchNow;
            // ease onto it, never snap; slower still when only looking where the feet go
            float ease = target != null ? 0.16f : 0.05f;
            bot.look = new Vector2(Mathf.Clamp(yawErr * ease, -5f, 5f), Mathf.Clamp(-pitchErr * ease, -3f, 3f)) / Mathf.Max(0.01f, NOSettings.Sensitivity);
            if (target == null || game.State != GameState.Wave) return;

            float dist = look.magnitude;
            bot.fire = melee ? dist < 3.4f && Mathf.Abs(yawErr) < 30f : Mathf.Abs(yawErr) < 3f && Mathf.Abs(pitchErr) < 3f;
            // the kit, the way a player uses it: a slide every few seconds, the skills whenever they are up
            bool sights = melee ? dist < 11f && Mathf.Abs(yawErr) < 8f : bot.fire;
            int t = trailerFrame - trailerWave;
            if (t % 270 == 150 && bot.move.sqrMagnitude > 0.2f) bot.roll = true;
            var ab = p.GetComponent<NOClassAbility>();
            if (t > 300 && sights && ab != null && ab.Ready) bot.ability = true;
            if (t > 150 && sights && p.Weapons.SkillCooldownLeft <= 0f) bot.altFire = true;
        }

        // near and already in front wins, so the camera does not whip round between kills; a gun leaves what is at its
        // feet to the next one out (the camera will not tip down that far)
        NOEnemy TrailerTarget(NOGame game, Transform cam, float reach)
        {
            bool melee = game.Player.Weapons.Melee;
            Vector3 eye = cam.position;
            Vector3 fwd = new Vector3(cam.forward.x, 0f, cam.forward.z);
            NOEnemy best = null;
            float bestScore = float.MaxValue;
            foreach (var e in game.Alive)
            {
                if (e == null || e.IsDead) continue;
                Vector3 to = e.AimPoint - eye;
                float d = to.magnitude;
                if (d > reach || (melee && Mathf.Abs(e.transform.position.y - trailerStart.y) > 2.5f)) continue;   // a blade cannot reach the decks
                float score = d + Vector3.Angle(fwd, new Vector3(to.x, 0f, to.z)) * 0.3f - (e == target ? 8f : 0f) + (melee ? 0f : Mathf.Max(0f, 6f - d) * 6f);
                if (score >= bestScore) continue;
                if (Physics.Linecast(eye, e.AimPoint, NOArena.FloorMask & ~NOLayers.EnemyMask & ~(1 << NOLayers.Turret), QueryTriggerInteraction.Ignore)) continue;
                bestScore = score;
                best = e;
            }
            return best;
        }

        // which way to walk, along the navmesh: a blade closes in, a gun backs away from the thick of the horde, and with
        // nothing to fight yet it is a lap of the plaza
        Vector3 TrailerRoute(NOGame game, Vector3 pos, bool melee)
        {
            if (trailerFrame % 90 == 0)
            {
                // not getting anywhere: a wall or a parked car in the way
                if (trailerPath != null && (pos - trailerStuckAt).sqrMagnitude < 0.6f) { trailerSide = -trailerSide; trailerPath = null; bot.jump = true; }
                trailerStuckAt = pos;
            }
            bool arrived = trailerPath == null || trailerCorner >= trailerPath.Length;
            if (arrived || (target != null && --trailerRepath <= 0))
            {
                Vector3 crowd = Vector3.zero;
                foreach (var e in game.Alive)
                {
                    if (e == null || e.IsDead) continue;
                    Vector3 d = e.transform.position - pos;
                    d.y = 0f;
                    if (d.sqrMagnitude < 14f * 14f) crowd += d;
                }
                Vector3 want;
                if (melee && target != null) want = target.transform.position;
                else if (crowd.sqrMagnitude > 0.01f) want = pos + TrailerOpenWay(pos, -crowd.normalized) * 12f;
                else if (target != null) want = Vector3.Lerp(pos, target.transform.position, 0.5f);
                else want = TrailerLap();
                // nowhere to go that way (the target is up on a deck): keep moving round the plaza instead of standing
                trailerPath = TrailerPathTo(pos, want) ?? TrailerPathTo(pos, TrailerLap());
                trailerCorner = 1;
                trailerRepath = melee ? 30 : 120;
            }
            for (; trailerPath != null && trailerCorner < trailerPath.Length; trailerCorner++)
            {
                Vector3 to = trailerPath[trailerCorner] - pos;
                to.y = 0f;
                if (to.magnitude >= 1f) return to.normalized;
            }
            return Vector3.zero;
        }

        Vector3 TrailerLap() => trailerCentre + Quaternion.Euler(0f, 60f * trailerTour++, 0f) * Vector3.back * 13f;

        // street level only: the stairs and roofs put walls and signs between the camera and the fight
        Vector3[] TrailerPathTo(Vector3 pos, Vector3 want)
        {
            trailerNav ??= new NavMeshPath();
            return NavMesh.SamplePosition(pos, out var a, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(want, out var b, 8f, NavMesh.AllAreas)
                && Mathf.Abs(b.position.y - trailerStart.y) < 2.5f
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, trailerNav) && trailerNav.corners.Length > 1 ? trailerNav.corners : null;
        }

        // the retreat with the longest clear run of ground: backing into a wall squeezes the camera against it.
        // Straight back is worth a few metres, and so is the way home once the plaza is far behind.
        Vector3 TrailerOpenWay(Vector3 pos, Vector3 away)
        {
            if (!NavMesh.SamplePosition(pos, out var from, 4f, NavMesh.AllAreas)) return away;
            Vector3 home = trailerCentre - pos;
            home.y = 0f;
            float pull = Mathf.Clamp((home.magnitude - 22f) * 0.4f, 0f, 10f);
            Vector3 best = away;
            float bestRun = float.MinValue;
            foreach (float turn in TrailerTurns)
            {
                Vector3 dir = Quaternion.Euler(0f, turn * trailerSide, 0f) * away;
                float run = NavMesh.Raycast(from.position, from.position + dir * 14f, out var edge, NavMesh.AllAreas) ? edge.distance : 14f;
                run += Vector3.Dot(dir, home.normalized) * pull - Mathf.Abs(turn) * 0.04f;
                if (run > bestRun) { bestRun = run; best = dir; }
            }
            return best;
        }
    }
}
