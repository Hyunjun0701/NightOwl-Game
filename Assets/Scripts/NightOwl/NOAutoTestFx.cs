using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace NightOwl
{
    // -autotest-fx: hit feel and effects, frame by frame, for the operative in play (-autotest-class picks it). Down in
    // the plaza a cast of infected is put in front of the player for each scene (a hit that does not kill, a kill, a
    // spray into a pack, a blast, the skills, the effects on their own) and the game's own view is kept as stills
    // while the clock steps 1/60 s a frame; the effects of the whole run are rendered to a sound file beside them.
    // Tools/fx_sheet.py lays the frames out. Each scene is also measured: the frames the world stood still (hit stop),
    // how far in all the first target was shoved back along the shot, and the most the camera moved in one frame.
    public partial class NOAutoTest
    {
        const int FxFps = 60;
        bool fx, fxRolling;
        int fxFrame;
        string fxDir;
        StreamWriter fxLog;
        RenderTexture fxFull, fxSmall;
        Vector3 fxHome, fxForward, fxAim;
        readonly List<NOEnemy> fxCast = new List<NOEnemy>();

        IEnumerator Fx()
        {
            fx = fxRolling = true;
            fxDir = Path.Combine(outDir, "fx");
            Directory.CreateDirectory(fxDir);
            fxLog = new StreamWriter(Path.Combine(fxDir, "fx.txt"), false) { AutoFlush = true };
            // the effects alone at the default sliders, so the hits can be heard and measured; none of this is saved
            NOSettings.MusicVolume = 0f;
            NOSettings.SfxVolume = 1f;
            AudioListener.volume = 0.8f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureFramerate = FxFps;
            var sound = StartCoroutine(FxSound());
            var game = NOGame.Instance;
            yield return FxWait(1f);
            game.StartGame();
            while (game.State != GameState.Ready) yield return null;
            NOInput.Bot = bot;
            var p = game.Player;
            p.SetThirdPerson(true);
            p.Stats.xpMult = 0f;   // no level-up in the middle of a scene: its ring shoves the cast about
            // the widest, longest level stretch of street near the core: the cast stands on the player's own ground.
            // -autotest-fx-at x,y,z,yaw puts the stage somewhere else by hand.
            Vector3 centre = NOArena.IsCity ? game.Arena.CorePosition + new Vector3(0f, -3.2f, 0f) : game.Arena.playerStart;
            fxHome = game.Arena.playerStart;
            fxForward = Vector3.forward;
            float best = 0f;
            var why = new int[5];
            string[] byHand = Arg("-autotest-fx-at", "").Split(',');
            if (byHand.Length == 4)
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                fxHome = new Vector3(float.Parse(byHand[0], inv), float.Parse(byHand[1], inv), float.Parse(byHand[2], inv));
                fxForward = Quaternion.Euler(0f, float.Parse(byHand[3], inv), 0f) * Vector3.forward;
                if (NavMesh.SamplePosition(fxHome, out var put, 4f, NavMesh.AllAreas)) fxHome = put.position;
            }
            else
                for (int ring = 0; ring <= 10; ring++)
                    for (int at = 0; at < (ring == 0 ? 1 : 12); at++)
                    {
                        if (!NavMesh.SamplePosition(centre + Quaternion.Euler(0f, at * 30f, 0f) * Vector3.forward * (ring * 6f), out var spot, 3f, NavMesh.AllAreas)) continue;
                        for (int a = 0; a < 360; a += 30)
                        {
                            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                            float run = FxRun(spot.position, d, why);
                            if (run > best) { best = run; fxHome = spot.position; fxForward = d; }
                        }
                    }
            fxLog.WriteLine($"# class={game.SelectedClass} stage={fxHome.x:F1},{fxHome.y:F1},{fxHome.z:F1},{Mathf.Atan2(fxForward.x, fxForward.z) * Mathf.Rad2Deg:F0} score={best:F0}"
                + $" turned down: behind={why[0]} short={why[1]} slope={why[2]} narrow={why[3]} camera={why[4]}");
            // the stage name and the first radio line are gone by then
            yield return FxWait(7f);
            fxFull = new RenderTexture(Screen.width, Screen.height, 0);
            fxSmall = new RenderTexture(1280, 720, 0);
            var w = p.Weapons;
            bool blade = w.Melee;
            float reach = blade ? 3f : 7f;

            // the weapon on its own, at nothing: what a blow that lands adds is heard against this
            yield return FxScene("miss", 0.5f, 1, true, 0f, null, () => bot.fire = true);
            yield return FxScene("hit", 0.5f, 1, true, reach, () => { for (int i = 0; i < (blade ? 3 : 1); i++) FxSpawn(EnemyKind.Husk, reach + 3f, (i - (blade ? 1 : 0)) * 1.1f, 40f); }, () => bot.fire = true);
            yield return FxScene("hit_big", 0.5f, 1, true, reach + 1f, () => FxSpawn(EnemyKind.Bruiser, reach + 4f, 0f, 8f), () => bot.fire = true);
            yield return FxScene("kill", 0.6f, 1, true, reach, () => { for (int i = 0; i < (blade ? 4 : 1); i++) FxSpawn(EnemyKind.Husk, reach + 3f, (i - (blade ? 1.5f : 0f)) * 1f); }, () => bot.fire = true);
            yield return FxScene("spray", 1.5f, 3, false, reach + 1f, () => FxPack(14, reach + 4f), () => bot.fire = true);
            yield return FxScene("blast", 1f, 2, false, 9f, () => FxPack(10, 12f), null, () =>
            {
                NODamage.Source = "수류탄";
                NOCombat.Explode(FxCentre() + Vector3.up * 0.4f, 6.5f, 190f, true);
            });
            yield return FxScene("skill", 1.2f, 2, false, reach + 1f, () => FxPack(12, reach + 4f), null, () => bot.ability = true);
            yield return FxScene("weapon_skill", 1.2f, 2, false, reach + 1f, () => FxPack(12, reach + 4f), null, () => bot.altFire = true);
            // the effects on their own, side by side down the street
            yield return FxScene("effects", 1f, 2, false, 0f, null, null, () =>
            {
                Vector3 right = Vector3.Cross(Vector3.up, fxForward);
                var f = NOFx.Instance;
                f.Shockwave(fxHome + fxForward * 10f - right * 5f, 5f, new Color(1f, 0.25f, 0.4f));
                f.LevelUpRing(fxHome + fxForward * 7f + right * 4f);
                f.Explosion(fxHome + fxForward * 13f + right * 1f + Vector3.up * 0.4f, 6f);
                f.GroundPulse(fxHome + fxForward * 6f - right * 2f, NOMaterials.Cyan, 4f);
                f.Lightning(fxHome + fxForward * 9f + right * 6f + Vector3.up * 9f, fxHome + fxForward * 9f + right * 6f, NOMaterials.Amber);
            });
            // and one at a time in the middle of the street: side by side some of them land behind a shop front
            Vector3 mid = fxHome + fxForward * 8f;
            yield return FxScene("fx_shockwave", 0.6f, 2, false, 0f, null, null, () => NOFx.Instance.Shockwave(mid, 5f, new Color(1f, 0.25f, 0.4f)));
            yield return FxScene("fx_levelup", 0.6f, 2, false, 0f, null, null, () => NOFx.Instance.LevelUpRing(mid));
            yield return FxScene("fx_blast", 0.6f, 2, false, 0f, null, null, () => NOFx.Instance.Explosion(mid + Vector3.up * 0.4f, 6f));
            yield return FxScene("fx_lightning", 0.6f, 2, false, 0f, null, null, () => NOFx.Instance.Lightning(mid + Vector3.up * 9f, mid, NOMaterials.Amber));

            fxRolling = false;
            yield return sound;
            fxLog.Close();
            Log("fx sheet done");
            Finish();
        }

        IEnumerator FxWait(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds * FxFps); i > 0; i--) { NOGame.Instance.DebugHoldReady(); yield return null; }
        }

        // How good a stage `home` facing `dir` is (0 = none): ground behind for the camera, at least 14 m of clear,
        // level street ahead, 2.5 m of it to either side for a pack, and nothing for the camera boom to hit. Longer
        // and wider scores higher; `why` counts what turned the others down.
        static float FxRun(Vector3 home, Vector3 dir, int[] why)
        {
            if (NavMesh.Raycast(home, home - dir * 5f, out _, NavMesh.AllAreas)) { why[0]++; return 0f; }
            float ahead = NavMesh.Raycast(home, home + dir * 24f, out var edge, NavMesh.AllAreas) ? edge.distance : 24f;
            if (ahead < 14f) { why[1]++; return 0f; }
            for (float d = 4f; d <= 14f; d += 5f)
                if (!NavMesh.SamplePosition(home + dir * d, out var s, 1.5f, NavMesh.AllAreas) || Mathf.Abs(s.position.y - home.y) > 0.4f) { why[2]++; return 0f; }
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (!NavMesh.SamplePosition(home + dir * 8f, out var mid, 1.5f, NavMesh.AllAreas)) { why[2]++; return 0f; }
            float left = NavMesh.Raycast(mid.position, mid.position - right * 6f, out var l, NavMesh.AllAreas) ? l.distance : 6f;
            float room = Mathf.Min(left, NavMesh.Raycast(mid.position, mid.position + right * 6f, out var r, NavMesh.AllAreas) ? r.distance : 6f);
            if (room < 2.5f) { why[3]++; return 0f; }
            if (Physics.SphereCast(home + Vector3.up * 1.7f, 0.3f, -dir, out _, 5.5f, NOArena.FloorMask, QueryTriggerInteraction.Ignore)) { why[4]++; return 0f; }
            return ahead + room * 2f;
        }

        // the run's sound, rendered in the same 1/60 s steps as its frames
        IEnumerator FxSound()
        {
            var mode = AudioSettings.speakerMode;
            int channels = mode == AudioSpeakerMode.Mono ? 1 : mode == AudioSpeakerMode.Quad ? 4 : mode == AudioSpeakerMode.Surround ? 5
                : mode == AudioSpeakerMode.Mode5point1 ? 6 : mode == AudioSpeakerMode.Mode7point1 ? 8 : 2;
            File.WriteAllText(Path.Combine(fxDir, "info.txt"), $"fps={FxFps}\nrate={AudioSettings.outputSampleRate}\nchannels={channels}\n");
            AudioRenderer.Start();
            using (var audio = File.Create(Path.Combine(fxDir, "audio.f32")))
            {
                while (fxRolling)
                {
                    yield return new WaitForEndOfFrame();
                    var pcm = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * channels, Allocator.Temp);
                    AudioRenderer.Render(pcm);
                    byte[] bytes = pcm.Reinterpret<byte>(sizeof(float)).ToArray();
                    pcm.Dispose();
                    audio.Write(bytes, 0, bytes.Length);
                    fxFrame++;
                }
            }
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
        }

        NOEnemy FxSpawn(EnemyKind kind, float ahead, float side, float health = 1f)
        {
            Vector3 at = fxHome + fxForward * ahead + Vector3.Cross(Vector3.up, fxForward) * side;
            if (NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) at = hit.position;
            var e = NOGame.Instance.SpawnAt(kind, at, health, EnemyAffix.None);
            fxCast.Add(e);
            return e;
        }

        // a pack of fodder, the same one every run
        void FxPack(int count, float ahead)
        {
            EnemyKind[] kinds = { EnemyKind.Husk, EnemyKind.Husk, EnemyKind.Hound, EnemyKind.Husk, EnemyKind.Spider };
            for (int i = 0; i < count; i++) FxSpawn(kinds[i % kinds.Length], ahead + (i % 3) * 1.4f, (i - (count - 1) * 0.5f) * 0.8f);
        }

        NOEnemy FxTarget()
        {
            foreach (var e in fxCast) if (e != null && !e.IsDead && e.isActiveAndEnabled) return e;
            return null;
        }

        Vector3 FxCentre()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var e in fxCast) if (e != null && !e.IsDead) { sum += e.transform.position; n++; }
            return n > 0 ? sum / n : fxHome + fxForward * 9f;
        }

        // the controls for the next frame: standing still with the sights held on the first of the cast, `hold` on top
        void FxDrive(System.Action hold)
        {
            var p = NOGame.Instance.Player;
            NOGame.Instance.DebugHoldReady();
            bot.move = Vector2.zero;
            bot.fire = bot.aim = bot.sprint = false;
            var t = FxTarget();
            Transform cam = p.Cam.transform;
            // with the cast gone the sights stay where they were
            if (t != null) fxAim = t.AimPoint;
            Vector3 look = fxAim - cam.position;
            Vector3 flat = new Vector3(look.x, 0f, look.z);
            float yawErr = Vector3.SignedAngle(new Vector3(cam.forward.x, 0f, cam.forward.z), flat, Vector3.up);
            float pitchNow = cam.eulerAngles.x > 180f ? cam.eulerAngles.x - 360f : cam.eulerAngles.x;
            float pitchErr = -Mathf.Atan2(look.y, flat.magnitude) * Mathf.Rad2Deg - pitchNow;
            bot.look = new Vector2(Mathf.Clamp(yawErr * 0.35f, -8f, 8f), Mathf.Clamp(-pitchErr * 0.35f, -6f, 6f)) / Mathf.Max(0.01f, NOSettings.Sensitivity);
            hold?.Invoke();
        }

        // One scene: the street is cleared, `cast` puts the infected down and they close to `reach` metres (three
        // seconds at most), then `once` and `seconds` of `hold`, every `every`-th frame kept.
        IEnumerator FxScene(string label, float seconds, int every, bool tight, float reach, System.Action cast, System.Action hold = null, System.Action once = null)
        {
            var game = NOGame.Instance;
            var p = game.Player;
            foreach (var e in game.Alive.ToArray()) if (e != null && !e.IsDead) e.Kill(false);
            fxCast.Clear();
            p.Teleport(fxHome, fxForward);
            p.Weapons.AddAmmoPack();
            p.Weapons.InstantReload();
            fxAim = fxHome + fxForward * 9f + Vector3.up * 1.2f;
            for (int i = 0; i < 30; i++) { FxDrive(null); yield return null; }
            cast?.Invoke();
            for (int i = 0; i < 3 * FxFps; i++)
            {
                FxDrive(null);
                yield return null;
                var lead = FxTarget();
                if (i > 45 && (lead == null || Vector3.Distance(lead.transform.position, p.transform.position) <= reach)) break;
            }
            string dir = Path.Combine(fxDir, label);
            Directory.CreateDirectory(dir);
            var first = FxTarget();
            Transform cam = p.Cam.transform;
            Vector3 shot = new Vector3(cam.forward.x, 0f, cam.forward.z).normalized, was = first != null ? first.transform.position : Vector3.zero, camAt = cam.position;
            Quaternion camRot = cam.rotation;
            float pushed = 0f, moved = 0f, turned = 0f;
            int still = 0, kills = game.kills, frames = Mathf.RoundToInt(seconds * FxFps), start = fxFrame;
            for (int i = 0; i < frames; i++)
            {
                FxDrive(hold);
                if (i == 0) once?.Invoke();   // after the controls are laid down: `once` may press one of them
                yield return new WaitForEndOfFrame();
                if (Time.timeScale < 0.5f) still++;
                if (i > 0) { moved = Mathf.Max(moved, (cam.position - camAt).magnitude); turned = Mathf.Max(turned, Quaternion.Angle(cam.rotation, camRot)); }
                camAt = cam.position;
                camRot = cam.rotation;
                // every step back counts: a target walking in is shoved back many times without ever passing its start
                if (first != null && !first.IsDead) { pushed += Mathf.Max(0f, Vector3.Dot(first.transform.position - was, shot)); was = first.transform.position; }
                if (i % every != 0) continue;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(fxFull);
                // the backbuffer copy arrives upside down where UVs start at the top (D3D)
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(fxFull, fxSmall, new Vector2(1f, -1f), new Vector2(0f, 1f));
                else Graphics.Blit(fxFull, fxSmall);
                var req = AsyncGPUReadback.Request(fxSmall, 0, TextureFormat.RGBA32);
                req.WaitForCompletion();
                File.WriteAllBytes(Path.Combine(dir, $"f_{i / every:D2}.jpg"),
                    ImageConversion.EncodeArrayToJPG(req.GetData<byte>().ToArray(), UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, 1280, 720, 0, 92));
            }
            string facts = $"stop={still}f\tpush={pushed:F2}m\tcam={moved * 100f:F1}cm {turned:F2}deg\tkills={game.kills - kills}";
            fxLog.WriteLine($"{label}\t{(tight ? "tight" : "wide")}\tevery={every}\tframe={start}\t{facts}");
            Log($"fx {label} {facts.Replace('\t', ' ')}");
        }
    }
}
