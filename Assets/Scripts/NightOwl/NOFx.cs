using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NightOwl
{
    // Pooled, code-generated visual effects: tracers, muzzle flashes, impacts, explosions, lightning, damage numbers.
    public class NOFx : MonoBehaviour
    {
        public static NOFx Instance { get; private set; }

        public static Texture2D SoftDot { get; private set; }
        public static Texture2D Streak { get; private set; }

        static Texture2D discTex;
        // ground glow: a crisp bright rim fading into a faint inner wash (alpha-driven for the additive particle shader)
        public static Texture2D DiscTex
        {
            get
            {
                if (discTex != null) return discTex;
                const int n = 128;
                discTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Ground Disc", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float rim = Mathf.Exp(-Mathf.Pow((r - 0.93f) / 0.035f, 2f));
                        float wash = r < 0.96f ? 0.16f + 0.3f * r * r : 0f;
                        float edge = Mathf.Clamp01((1f - r) / 0.02f);
                        float a = Mathf.Clamp01((rim + wash) * edge);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                discTex.SetPixels32(px);
                discTex.Apply(true, true);
                return discTex;
            }
        }

        ParticleSystem sparks, ichor, smoke, fire, embers, glowDots, chunks;
        readonly Queue<LineRenderer> lines = new Queue<LineRenderer>();
        readonly Queue<Transform> flashes = new Queue<Transform>();
        readonly Queue<TextMeshProUGUI> numbers = new Queue<TextMeshProUGUI>();
        readonly Queue<Light> lights = new Queue<Light>();
        Material lineMat, flashMat, dotMat;
        Transform poolRoot;

        void Awake()
        {
            Instance = this;
            poolRoot = new GameObject("FX Pool").transform;
            SoftDot = MakeDot(64);
            Streak = MakeStreak();
            lineMat = NOMaterials.AdditiveInstance(Color.white);
            lineMat.mainTexture = Streak;
            flashMat = NOMaterials.AdditiveInstance(Color.white);
            flashMat.mainTexture = MakeStar(128);
            dotMat = NOMaterials.AdditiveInstance(Color.white);
            dotMat.mainTexture = SoftDot;

            sparks = MakeSystem("Sparks", dotMat, 0.35f, 0.05f, 1f, true);
            ichor = MakeSystem("Ichor", NOMaterials.SmokeInstance(new Color(0.5f, 0.5f, 0.5f, 0.5f)), 0.8f, 0.12f, 1f, false, true);
            smoke = MakeSystem("Smoke", NOMaterials.SmokeInstance(new Color(0.5f, 0.5f, 0.5f, 0.5f)), 2.5f, 1.5f, -0.05f, false, true);
            fire = MakeSystem("Fire", dotMat, 0.6f, 1.2f, -0.2f, false);
            embers = MakeSystem("Embers", dotMat, 1.6f, 0.08f, 0.4f, true);
            glowDots = MakeSystem("Glow", dotMat, 0.9f, 0.1f, -0.1f, false);
            // what a body bursts into: flat-coloured cubes that tumble, fall and shrink away
            var chunkMat = NOMaterials.SmokeInstance(new Color(0.5f, 0.5f, 0.5f, 0.5f));
            chunkMat.mainTexture = Texture2D.whiteTexture;
            chunks = MakeSystem("Chunks", chunkMat, 0.6f, 0.16f, 1.7f, false);
            var chunkDraw = chunks.GetComponent<ParticleSystemRenderer>();
            chunkDraw.renderMode = ParticleSystemRenderMode.Mesh;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunkDraw.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
            var chunkMain = chunks.main;
            chunkMain.startRotation3D = true;
            var chunkSize = chunks.sizeOverLifetime;
            chunkSize.enabled = true;
            chunkSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 0f)));
            var chunkSpin = chunks.rotationOverLifetime;
            chunkSpin.enabled = true;
            chunkSpin.separateAxes = true;
            chunkSpin.x = chunkSpin.y = chunkSpin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            var col = smoke.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.55f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = smoke.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));
            var fcol = fire.colorOverLifetime;
            fcol.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fcol.color = fg;
            var fsz = fire.sizeOverLifetime;
            fsz.enabled = true;
            fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            foreach (var ps in new[] { sparks, embers, glowDots })
            {
                var c = ps.colorOverLifetime;
                c.enabled = true;
                c.color = fg;
            }
            var ic = ichor.colorOverLifetime;
            ic.enabled = true;
            ic.color = fg;
        }

        ParticleSystem MakeSystem(string name, Material mat, float life, float size, float gravity, bool stretch, bool alphaBlend = false)
        {
            var go = new GameObject("FX " + name);
            go.transform.SetParent(poolRoot, false);
            go.layer = NOLayers.IgnoreRaycast;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = life;
            main.startSize = size;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // screen-space cap: sparks drifting past the lens must not balloon into screen-filling blobs
            r.maxParticleSize = stretch ? 0.025f : 0.2f;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f;
                r.lengthScale = 1.5f;
            }
            ps.Play();
            return ps;
        }

        static Texture2D MakeDot(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeStar(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Clamp01(1f - d * 2.2f);
                float rays = Mathf.Clamp01(1f - Mathf.Abs(dx) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(dy)) + Mathf.Clamp01(1f - Mathf.Abs(dy) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                float a = Mathf.Clamp01(core + rays * 0.8f) * Mathf.Clamp01(1f - d);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeStreak()
        {
            var t = new Texture2D(64, 8, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 64; x++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / 8f * 2f - 1f);
                float u = x / 63f;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, v * v * Mathf.Lerp(0.2f, 1f, u)));
            }
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------ public API

        ParticleSystem casings;

        public void Casing(Vector3 pos, Vector3 vel, bool shell)
        {
            if (casings == null)
            {
                var go = new GameObject("FX Casings");
                go.transform.SetParent(poolRoot, false);
                casings = go.AddComponent<ParticleSystem>();
                casings.Stop();
                var main = casings.main;
                main.loop = false;
                main.playOnAwake = false;
                main.gravityModifier = 1.4f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 300;
                main.startRotation3D = true;
                var em = casings.emission;
                em.enabled = false;
                var shape = casings.shape;
                shape.enabled = false;
                var col = casings.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.bounce = 0.35f;
                col.dampen = 0.4f;
                col.quality = ParticleSystemCollisionQuality.Low;
                col.collidesWith = NOArena.FloorMask;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh;
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                r.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
                Destroy(cube);
                r.sharedMaterial = NOMaterials.Lit(new Color(0.85f, 0.6f, 0.25f), 0.95f, 0.8f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                casings.Play();
            }
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startLifetime = 2.5f,
                startSize3D = shell ? new Vector3(0.035f, 0.035f, 0.08f) : new Vector3(0.018f, 0.018f, 0.05f),
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f),
                angularVelocity3D = Random.insideUnitSphere * 900f,
                startColor = shell ? new Color(0.9f, 0.2f, 0.15f) : Color.white,
            };
            casings.Emit(ep, 1);
        }

        public void Tracer(Vector3 from, Vector3 to, Color color, float width, float life)
        {
            var lr = GetLine();
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width * 0.6f;
            // never thinner than ~1 px of the 360p target at the far end, or long shots drew no line at all
            lr.endWidth = Mathf.Max(width, Vector3.Distance(from, to) * 0.005f);
            StartCoroutine(FadeLine(lr, color * 2f, life));
        }

        public void Lightning(Vector3 from, Vector3 to, Color color)
        {
            var lr = GetLine();
            int n = 10;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < n - 1) p += Random.insideUnitSphere * 0.45f;
                lr.SetPosition(i, p);
            }
            lr.startWidth = 0.12f;
            lr.endWidth = 0.06f;
            StartCoroutine(FadeLine(lr, color * 3f, 0.14f));
            // wide soft halo around the same bolt + a short forked branch: reads as electricity, not a wire
            var glow = GetLine();
            glow.positionCount = n;
            for (int i = 0; i < n; i++) glow.SetPosition(i, lr.GetPosition(i));
            glow.startWidth = 0.55f;
            glow.endWidth = 0.3f;
            StartCoroutine(FadeLine(glow, color * 0.9f, 0.18f));
            var fork = GetLine();
            int at = Random.Range(2, n - 3);
            Vector3 f0 = lr.GetPosition(at);
            Vector3 fDir = ((to - from).normalized + Random.insideUnitSphere * 1.2f).normalized * Mathf.Min(2.2f, Vector3.Distance(from, to) * 0.35f);
            fork.positionCount = 4;
            for (int i = 0; i < 4; i++) fork.SetPosition(i, f0 + fDir * (i / 3f) + (i > 0 ? Random.insideUnitSphere * 0.25f : Vector3.zero));
            fork.startWidth = 0.07f;
            fork.endWidth = 0.01f;
            StartCoroutine(FadeLine(fork, color * 2.2f, 0.1f));
            Burst(to, color, 8);
            FlashLight(to, color, 3f, 5f, 0.08f);
            if (!Shapes()) return;
            float far = RangeScale(to);
            NOVfx.Star(to, 0.5f * far, 1.4f * far, Hot(color, 3f), 0.09f);
            NOVfx.Halo(to, 0.15f * far, 0.9f * far, Hot(color, 2f), 0.18f).Band(0.35f, 0.92f);
        }

        LineRenderer GetLine()
        {
            LineRenderer lr = lines.Count > 0 ? lines.Dequeue() : null;
            if (lr == null)
            {
                var go = new GameObject("Line");
                go.transform.SetParent(poolRoot, false);
                lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = lineMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                lr.textureMode = LineTextureMode.Stretch;
            }
            lr.gameObject.SetActive(true);
            return lr;
        }

        IEnumerator FadeLine(LineRenderer lr, Color color, float life)
        {
            float t = 0f;
            while (t < life)
            {
                float a = 1f - t / life;
                var c = new Color(color.r, color.g, color.b, a);
                lr.startColor = c;
                lr.endColor = c;
                t += Time.deltaTime;
                yield return null;
            }
            lr.gameObject.SetActive(false);
            lines.Enqueue(lr);
        }

        public void MuzzleFlash(Transform muzzle, Color color, float scale)
        {
            Transform f = flashes.Count > 0 ? flashes.Dequeue() : null;
            if (f == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(go.GetComponent<Collider>());
                go.layer = NOLayers.IgnoreRaycast;
                go.name = "Flash";
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = flashMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var go2 = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(go2.GetComponent<Collider>());
                go2.layer = NOLayers.IgnoreRaycast;
                go2.transform.SetParent(go.transform, false);
                go2.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                go2.transform.localScale = new Vector3(2.2f, 1f, 1f);
                go2.GetComponent<Renderer>().sharedMaterial = flashMat;
                f = go.transform;
            }
            f.gameObject.SetActive(true);
            f.SetParent(muzzle, false);
            f.localPosition = Vector3.forward * 0.02f * scale;
            f.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            f.localScale = Vector3.one * 0.18f * scale * Random.Range(0.8f, 1.2f) / Mathf.Max(0.0001f, muzzle.lossyScale.x);
            if (muzzle.lossyScale.x > 0.5f) f.localScale = Vector3.one * 0.6f * scale;
            foreach (var r in f.GetComponentsInChildren<Renderer>()) r.material.SetColor("_TintColor", color * 0.9f);
            StartCoroutine(HideFlash(f));
            // a star of light on the muzzle for three frames, sized by how far the camera is: the shot reads from
            // behind the body in third person and does not fill the view in first
            var cam = Camera.main;
            float size = Mathf.Clamp((cam != null ? Vector3.Distance(cam.transform.position, muzzle.position) : 4f) * 0.15f, 0.1f, 0.9f) * scale;
            NOVfx.Star(muzzle.position, size * 0.7f, size * 1.5f, Hot(color, 2.6f), 0.05f).On(muzzle);
        }

        static Color Hot(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        float shapeWindow;
        int shapeCount;

        // effect shapes are rationed: a pellet spread, a piercing round or a chain lands a dozen hits in one frame
        bool Shapes(int perBurst = 4)
        {
            if (Time.time - shapeWindow > 0.035f) { shapeWindow = Time.time; shapeCount = 0; }
            return ++shapeCount <= perBurst;
        }

        // upright shapes round the camera stay dim: a first-person player stands inside their own rings
        static float NearDim(Vector3 pos)
        {
            var cam = Camera.main;
            return cam != null ? Mathf.Lerp(0.25f, 1f, Mathf.Clamp01((Vector3.Distance(cam.transform.position, pos) - 1.5f) / 3f)) : 1f;
        }

        IEnumerator HideFlash(Transform f)
        {
            yield return new WaitForSeconds(0.055f);
            if (f == null) yield break;
            f.gameObject.SetActive(false);
            f.SetParent(poolRoot, false);
            flashes.Enqueue(f);
        }

        // How big a mark at `pos` is, in metres: `share` of the height of the view, so a hit reads the same 4 m and
        // 25 m out. (At its real size it was a twinkle: a body 10 m off is 27 pixels tall at 360p.)
        static float MarkSize(Vector3 pos, float share)
        {
            var cam = Camera.main;
            if (cam == null) return 1f;
            return Mathf.Clamp(Vector3.Distance(cam.transform.position, pos) * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * share, 0.6f, 12f);
        }

        // sizes are read against the 360p pixel target: anything under ~0.06 m vanishes a few metres out. `weight`
        // is how heavy the blow was (1 a round, 1.3 a blade), `sweep` the way it went across the view in degrees
        // (a blade's cut; any way when left out).
        public void Impact(Vector3 pos, Vector3 normal, bool flesh, float weight = 1f, float sweep = float.NaN)
        {
            float far = RangeScale(pos);
            if (flesh)
            {
                // the hit goes out the far side of the body (`normal` points back at whoever dealt it): streaks and
                // a fan of spikes along the blow, and its mark over the wound
                Vector3 along = -normal;
                Emit(sparks, pos, along, 9, 13f, new Color(1f, 0.85f, 0.5f), 0.07f * far, 0.12f * far, 0.22f);
                Emit(ichor, pos, along, 5, 3.5f, new Color(0.8f, 0.07f, 0.12f, 1f), 0.1f, 0.2f, 0.5f);
                if (!Shapes()) return;
                NOVfx.Mark(pos + Random.insideUnitSphere * 0.15f, MarkSize(pos, 0.23f) * weight * Random.Range(0.9f, 1.1f), Color.white, 0.12f + 0.04f * weight,
                    false, float.IsNaN(sweep) ? Random.Range(0f, 360f) : sweep + Random.Range(-10f, 10f));
                NOVfx.Spikes(pos, along, 0.5f * far, 1.3f * far, Hot(new Color(1f, 0.42f, 0.2f), 2.4f), 0.14f);
            }
            else
            {
                Emit(sparks, pos, normal, 9, 7f, new Color(1f, 0.75f, 0.35f), 0.06f, 0.11f, 0.35f);
                Emit(smoke, pos, normal, 1, 0.6f, new Color(0.35f, 0.37f, 0.4f, 1f), 0.45f, 0.8f, 0.8f);
                if (Shapes()) NOVfx.Star(pos + normal * 0.05f, 0.25f * far, 0.55f * far, Hot(new Color(1f, 0.7f, 0.3f), 2.4f), 0.07f);
            }
        }

        // feedback sparks grow with distance (1 px is ~0.0043 m per metre at 360p) so hits and kills still show 20 m out
        static float RangeScale(Vector3 pos)
        {
            var cam = Camera.main;
            return cam != null ? Mathf.Clamp(Vector3.Distance(cam.transform.position, pos) / 8f, 1f, 3f) : 1f;
        }

        // a kill: the body bursts into chunks of its own colour thrown up and along the blow, with a mark half as big
        // again as a hit's, strokes of its own colour and circles opening out, and a blot left on the ground under it
        public void KillPop(Vector3 pos, Vector3 dir, float scale, Color color)
        {
            float far = RangeScale(pos);
            var ep = new ParticleSystem.EmitParams();
            dir.y = 0f;
            for (int i = Mathf.RoundToInt(10 * scale); i > 0; i--)
            {
                float shade = Random.Range(0.5f, 1f);
                ep.position = pos + Random.insideUnitSphere * 0.25f * scale;
                ep.velocity = Random.insideUnitSphere * 3.2f + dir.normalized * Random.Range(1.5f, 4.5f) + Vector3.up * Random.Range(2.5f, 6f);
                ep.startColor = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                ep.startSize = Random.Range(0.14f, 0.3f) * Mathf.Sqrt(scale) * Mathf.Sqrt(far);
                ep.startLifetime = Random.Range(0.45f, 0.75f);
                ep.rotation3D = Random.insideUnitSphere * 360f;
                chunks.Emit(ep, 1);
            }
            Emit(sparks, pos, dir + Vector3.up * 0.6f, Mathf.RoundToInt(8 * scale), 11f, Color.Lerp(color, Color.white, 0.5f), 0.07f * far, 0.13f * far, 0.25f);
            // only the first few kills in a fifth of a second get the shapes: a horde dying by the dozen stacked
            // them into a haze over the street
            if (Time.time - flareWindow > 0.2f) { flareWindow = Time.time; flareCount = 0; }
            if (++flareCount > 6) return;
            NOVfx.Mark(pos, MarkSize(pos, 0.36f) * Mathf.Sqrt(scale), color, 0.32f, true, Random.Range(0f, 360f));
            if (Physics.Raycast(pos + Vector3.up * 0.3f, Vector3.down, out var floor, 4f, NOArena.FloorMask, QueryTriggerInteraction.Ignore))
                NOVfx.Blot(floor.point + floor.normal * 0.05f, floor.normal, 1.2f * Mathf.Sqrt(scale), color, 14f);
        }

        float flareWindow;
        int flareCount;

        // a blade's cut: a crescent in the plane of `rot`, bowed toward its forward, its leading end on rot's right
        public void SlashArc(Vector3 pos, Quaternion rot, float radius, Color color)
        {
            NOVfx.Cut(pos, rot, radius * 0.72f, radius, Hot(color, 2.6f), 0.17f).Core(new Color(3.4f, 3.1f, 2.5f)).Ink();
            NOVfx.Cut(pos, rot, radius * 0.8f, radius * 1.1f, Hot(color, 1.6f), 0.26f).Erode(0.3f, 1f).Solid(0.25f);
        }

        // the blade of light a katana throws: a crescent as wide as the wave that rides with it for `seconds` and is
        // eaten away as it runs out of reach
        public void SlashWave(Transform wave, float width, float seconds)
        {
            NOVfx.Cut(wave.position, wave.rotation, width, width * 1.1f, Hot(new Color(1f, 0.25f, 0.35f), 2.6f), seconds + 0.05f)
                .Core(new Color(3.2f, 2.6f, 2.6f)).Erode(0f, 0.7f).Ease(1f).On(wave).Ink();
        }

        // boss telegraph: a danger ring at full size plus a filling disc that reaches the edge when the hit lands
        public void Telegraph(Vector3 pos, float radius, float duration, Color color)
        {
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastFx(0, pos, radius, duration, color);
            StartCoroutine(TelegraphRoutine(pos, radius, duration, color));
        }

        IEnumerator TelegraphRoutine(Vector3 pos, float radius, float duration, Color color)
        {
            var edge = NOMaterials.Ring(null, pos + Vector3.up * 0.12f, radius, 0.16f, NOMaterials.AdditiveInstance(new Color(color.r, color.g, color.b, 0.9f)), 48, 0.75f);
            var fillMat = NOMaterials.AdditiveInstance(new Color(color.r, color.g, color.b, 0.35f));
            fillMat.mainTexture = DiscTex;
            var fill = NOMaterials.GroundDisc(null, pos + Vector3.up * 0.08f, 0.01f, fillMat);
            foreach (var r in edge.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = NOLayers.IgnoreRaycast; }
            var fr = fill.GetComponent<Renderer>();
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fill.layer = NOLayers.IgnoreRaycast;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                fill.transform.localScale = new Vector3(radius * k, 1f, radius * k);
                float blink = 0.6f + 0.4f * Mathf.Sin(t * (10f + k * 25f));
                if (fillMat.HasProperty("_TintColor")) fillMat.SetColor("_TintColor", new Color(color.r, color.g, color.b, 0.25f + 0.25f * blink * k));
                yield return null;
            }
            Destroy(fill);
            DestroyRing(edge);
            Destroy(fillMat);
        }

        // one-shot rings own their material instance: free it with the ring
        static void DestroyRing(Transform ring)
        {
            var r = ring.GetComponentInChildren<Renderer>();
            if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
            Destroy(ring.gameObject);
        }

        // fast expanding impact ring (boss slam)
        public void Shockwave(Vector3 pos, float radius, Color color)
        {
            if (Net.NONetSession.IsHost) Net.NONetSession.Instance?.BroadcastFx(1, pos, radius, 0f, color);
            // flat on the ground: a thick band that opens to a hairline, a second one behind it, and a crown of
            // spikes thrown up along it (the crown stays low and dim round a first-person camera)
            Vector3 at = pos + Vector3.up * 0.12f;
            float near = NearDim(pos);
            NOVfx.Ring(at, Vector3.up, radius * 0.15f, radius, Hot(color, 2.4f), 0.42f).Band(0.35f, 0.95f).Ink();
            NOVfx.Ring(at, Vector3.up, radius * 0.1f, radius * 0.72f, Hot(color, 1.2f), 0.5f).Band(0.7f, 0.97f).After(0.06f);
            NOVfx.Crown(at, radius * 0.25f, radius * 0.8f, Mathf.Clamp(radius * 0.22f, 0.5f, 2.2f) * near, Hot(color, 2f * near), 0.34f);
            Emit(embers, pos + Vector3.up * 0.2f, Vector3.up, 40, 9f, color, 0.04f, 0.1f, 0.7f);
            // sized to the ring: a fixed 8 / 16 m flash from a small golden-husk pop lit whole building faces gold
            FlashLight(pos + Vector3.up * 1.5f, color, 4f, Mathf.Clamp(radius * 2f, 8f, 16f), 0.3f);
        }

        // level-up pop: rings racing out over the ground and a column of light round the body
        public void LevelUpRing(Vector3 pos)
        {
            Color c = new Color(0.45f, 1f, 0.85f);
            Vector3 at = pos + Vector3.up * 0.1f;
            float near = NearDim(pos);
            NOVfx.Ring(at, Vector3.up, 0.5f, 8f, Hot(c, 2.2f), 0.5f).Band(0.4f, 0.96f).Ink();
            NOVfx.Ring(at, Vector3.up, 0.3f, 5f, Hot(c, 1.3f), 0.55f).Band(0.75f, 0.97f).After(0.08f);
            NOVfx.Pillar(at, 0.9f, 1.5f, 1f, 6f * near, Hot(c, 1.8f * near), 0.55f);
            NOVfx.Crown(at, 0.6f, 1.8f, 1.6f * near, Hot(c, 2f * near), 0.35f);
            Emit(embers, pos + Vector3.up * 0.2f, Vector3.up, 26, 6f, c, 0.03f, 0.07f, 0.8f);
            FlashLight(pos + Vector3.up * 1.5f, c, 5f, 12f, 0.35f);
        }

        // pulse centred on the player (shockwave passive): one thin ring in the skill colour
        public void GroundPulse(Vector3 pos, Color color, float radius)
        {
            NOVfx.Ring(pos + Vector3.up * 0.15f, Vector3.up, 0.8f, radius, Hot(color, 1.6f), 0.42f).Band(0.7f, 0.97f);
            Emit(embers, pos + Vector3.up * 0.2f, Vector3.up, 14, 5f, color, 0.03f, 0.07f, 0.6f);
        }

        public void Burst(Vector3 pos, Color color, int count)
        {
            Emit(embers, pos, Vector3.up, count, 4f, color, 0.04f, 0.1f, 0.8f);
            // a big burst (a skill going off, a pickup of note) also flashes
            if (count < 14 || !Shapes()) return;
            float far = RangeScale(pos);
            NOVfx.Star(pos, 0.5f * far, 1.3f * far, Hot(color, 2.6f), 0.1f);
            NOVfx.Halo(pos, 0.15f * far, 0.9f * far, Hot(color, 1.8f), 0.2f).Band(0.35f, 0.93f);
        }

        // cheap blast for auto skills: no light, a third of the particles
        public void SmallBlast(Vector3 pos, float radius)
        {
            float s = radius / 6f;
            float k = BlastDamp(pos, radius);
            Emit(fire, pos, Vector3.up, Mathf.RoundToInt(6 * s * k), 3f * s, new Color(1f, 0.55f, 0.15f, k), 0.9f * s * (0.5f + 0.5f * k), 1.8f * s * (0.5f + 0.5f * k), 0.35f);
            Emit(smoke, pos, Vector3.up, Mathf.RoundToInt(4 * s * k), 2f * s, new Color(0.12f, 0.12f, 0.14f, 1f), 1.2f * s, 2.2f * s, 1.4f);
            Emit(embers, pos, Vector3.up, Mathf.RoundToInt(10 * s * k), 10f * s, new Color(1f, 0.6f, 0.2f), 0.04f, 0.1f, 0.8f);
            if (k < 0.3f) return;
            NOVfx.Star(pos, radius * 0.4f, radius * 1.1f, Hot(new Color(1f, 0.85f, 0.45f), 2.6f * k), 0.08f);
            NOVfx.Ring(pos, Vector3.up, radius * 0.15f, radius * 0.9f, Hot(new Color(1f, 0.5f, 0.12f), 2f * k), 0.3f).Band(0.4f, 0.95f);
        }

        float boomWindow;
        int boomCount;

        // readability: blasts right in the player's face and chain-reaction spam get dimmer and smaller. No minimum
        // particle counts: in the final wave kill-explosions chained hundreds of times and the forced puffs at the
        // player's feet stacked into an orange haze over the whole view.
        float BlastDamp(Vector3 pos, float radius)
        {
            if (Time.time - boomWindow > 0.25f) { boomWindow = Time.time; boomCount = 0; }
            boomCount++;
            var cam = Camera.main;
            float d = cam != null ? Vector3.Distance(cam.transform.position, pos) : 99f;
            float near = Mathf.Clamp01((d - 1.5f) / (radius + 6f));
            return Mathf.Lerp(0.1f, 1f, near) * (boomCount > 8 ? 0.25f : boomCount > 3 ? 0.45f : 1f);
        }

        public void Explosion(Vector3 pos, float radius)
        {
            float s = radius / 6f;
            float k = BlastDamp(pos, radius);
            // the shapes carry the blast (a flash, a striped dome, rings over the ground, a crown); the particle fire
            // under them is thinner than it was, or it would hide them in one orange cloud
            Emit(fire, pos, Vector3.up, Mathf.RoundToInt(10 * s * k), 4f * s, new Color(1f, 0.5f, 0.12f, 0.55f * k), 1.1f * s * (0.5f + 0.5f * k), 2f * s * (0.5f + 0.5f * k), 0.35f);
            Emit(smoke, pos, Vector3.up, Mathf.RoundToInt(10 * s * k), 2.5f * s, new Color(0.12f, 0.12f, 0.14f, 1f), 1.5f * s, 3f * s, 2.2f);
            Emit(embers, pos, Vector3.up, Mathf.RoundToInt(40 * s * k), 14f * s, new Color(1f, 0.6f, 0.2f), 0.05f, 0.12f, 1.4f);
            Emit(sparks, pos, Vector3.up, Mathf.RoundToInt(22 * s * k), 18f * s, new Color(1f, 0.9f, 0.6f), 0.08f, 0.14f, 0.35f);
            if (k > 0.25f)
            {
                Color hot = new Color(1f, 0.5f, 0.12f), pale = new Color(1f, 0.85f, 0.45f);
                Vector3 ground = Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out var floor, 3.5f, NOArena.FloorMask, QueryTriggerInteraction.Ignore) ? floor.point + Vector3.up * 0.08f : pos;
                float near = NearDim(pos);
                NOVfx.Glow(pos, radius * 0.6f, radius * 1.2f, Hot(pale, 2.5f * k), 0.08f);
                NOVfx.Star(pos, radius * 0.9f, radius * 2.2f, Hot(pale, 3f * k), 0.09f);
                NOVfx.Dome(ground, radius * 0.25f, radius * 0.62f * near, Hot(hot, 2.4f * k), 0.36f).Solid(0.9f);
                NOVfx.Ring(ground, Vector3.up, radius * 0.2f, radius * 1.15f, Hot(pale, 2.2f * k), 0.42f).Band(0.3f, 0.95f).Ink();
                NOVfx.Ring(ground, Vector3.up, radius * 0.1f, radius * 0.8f, Hot(hot, 1.4f * k), 0.5f).Band(0.7f, 0.97f).After(0.07f);
                NOVfx.Crown(ground, radius * 0.2f, radius * 0.6f, radius * 0.45f * near, Hot(hot, 2.2f * k), 0.32f);
            }
            // vertex-lit flash: at 8 / radius x3 one grenade lit whole tower faces and the sky orange for a moment
            if (k > 0.6f) FlashLight(pos + Vector3.up, new Color(1f, 0.55f, 0.2f), 4.5f * k, radius * 2f, 0.25f);
        }

        void Emit(ParticleSystem ps, Vector3 pos, Vector3 normal, int count, float speed, Color color, float minSize, float maxSize, float life)
        {
            var ep = new ParticleSystem.EmitParams();
            normal = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                ep.position = pos + Random.insideUnitSphere * 0.05f;
                ep.velocity = (normal + Random.insideUnitSphere * 0.9f).normalized * speed * Random.Range(0.4f, 1f);
                ep.startColor = color;
                ep.startSize = Random.Range(minSize, maxSize);
                ep.startLifetime = life * Random.Range(0.6f, 1.2f);
                ep.rotation = Random.Range(0f, 360f);
                ps.Emit(ep, 1);
            }
        }

        // forward rendering: every dynamic point light is an extra pass on everything it touches,
        // so skill spam must not turn into dozens of lights. Three at most, and each one already burning dims
        // the next: in the final wave five overlapping flashes kept the whole street lit orange.
        const int MaxFlashLights = 3;
        int activeFlash;

        public void FlashLight(Vector3 pos, Color color, float intensity, float range, float life)
        {
            if (activeFlash >= MaxFlashLights) return;
            intensity /= 1f + activeFlash;
            // a flash right on top of the player bleaches every body around them white: fade it with camera distance
            var camM = Camera.main;
            if (camM != null)
            {
                float d = Vector3.Distance(camM.transform.position, pos);
                if (d < 2.5f) return;
                float near = range * 0.6f;
                if (d < near) intensity *= Mathf.Lerp(0.2f, 1f, (d - 2.5f) / Mathf.Max(0.1f, near - 2.5f));
            }
            activeFlash++;
            Light l = lights.Count > 0 ? lights.Dequeue() : null;
            if (l == null)
            {
                var go = new GameObject("Flash Light");
                go.transform.SetParent(poolRoot, false);
                l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                // per-pixel despite the extra pass: vertex lighting spread a 6 m flash over the few, far-apart vertices
                // of whole tower faces and the reactor glass, so every blast bleached them orange-white. Short-lived,
                // capped at MaxFlashLights, and the horde shaders skip forward-add, so the cost stays bounded.
                l.renderMode = LightRenderMode.ForcePixel;
            }
            l.gameObject.SetActive(true);
            l.transform.position = pos;
            l.color = color;
            l.range = range;
            StartCoroutine(FadeLight(l, intensity, life));
        }

        IEnumerator FadeLight(Light l, float intensity, float life)
        {
            float t = 0f;
            while (t < life)
            {
                l.intensity = intensity * (1f - t / life);
                t += Time.deltaTime;
                yield return null;
            }
            l.gameObject.SetActive(false);
            lights.Enqueue(l);
            activeFlash--;
        }

        static float lastCritSfx;

        int liveNumbers;

        public void DamageNumber(Vector3 pos, float amount, bool crit)
        {
            if (!NOSettings.DamageNumbers) return;
            // readability cap: in a full horde only crits (and then only big crits) keep popping numbers
            bool huge0 = crit && amount >= 250f;
            if (liveNumbers >= 40 && !huge0) return;
            if (liveNumbers >= 24 && !crit) return;
            var ui = NOUI.Instance;
            if (ui == null) return;
            liveNumbers++;
            // screen-space labels: a number drawn in the world goes through the pixel filter and comes out two pixels tall
            if (numberRoot == null)
            {
                numberRoot = NOUIKit.Stretch(ui.Root, "Damage Numbers");
                numberRoot.SetAsFirstSibling();   // under the HUD
            }
            TextMeshProUGUI tmp = numbers.Count > 0 ? numbers.Dequeue() : null;
            if (tmp == null) tmp = NOUI.Inked(NOUIKit.Text(numberRoot, "Damage Number", "", 40, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 70)));
            tmp.gameObject.SetActive(true);
            bool huge = crit && amount >= 250f;
            tmp.text = crit ? Mathf.RoundToInt(amount) + "!" : Mathf.RoundToInt(amount).ToString();
            tmp.fontSize = huge ? 64f : crit ? 46f : 30f;
            tmp.color = huge ? new Color(1f, 0.2f, 0.5f) : crit ? new Color(1f, 0.9f, 0.12f) : Color.white;
            if (crit && NOTime.Now - lastCritSfx > 0.07f)
            {
                lastCritSfx = NOTime.Now;
                NOAudio.Instance?.PlayUIPitched(NOSynth.CritTing(), huge ? 0.45f : 0.28f, huge ? 0.8f : Random.Range(0.95f, 1.15f));
            }
            // above the wound: on it the number covered the flash and the sparks of the hit it reports
            StartCoroutine(FloatNumber(tmp, pos + Vector3.up * 0.9f + Random.insideUnitSphere * 0.3f));
        }

        RectTransform numberRoot;

        IEnumerator FloatNumber(TextMeshProUGUI tmp, Vector3 world)
        {
            const float Life = 0.75f;
            float t = 0f;
            Vector2 drift = new Vector2(Random.Range(-40f, 40f), 90f);
            Color c = tmp.color;
            var cam = NOGame.Instance.Player.Cam;
            var rt = tmp.rectTransform;
            while (t < Life)
            {
                t += Time.deltaTime;
                // viewport, not pixels: the pixel filter renders the camera at a fraction of the screen
                Vector3 sp = cam.WorldToViewportPoint(world);
                bool front = sp.z > 0.3f;
                if (front)
                {
                    float k = t / Life;
                    Vector2 size = numberRoot.rect.size;
                    rt.anchoredPosition = new Vector2(sp.x * size.x, sp.y * size.y) + drift * (1f - (1f - k) * (1f - k));
                    // far hits shrink a little; every number punches in oversized and settles
                    rt.localScale = Vector3.one * (Mathf.Clamp(16f / Mathf.Max(1f, sp.z), 0.6f, 1.2f) * (t < 0.09f ? 1f + (0.09f - t) * 8f : 1f));
                }
                tmp.color = new Color(c.r, c.g, c.b, !front ? 0f : t < 0.5f ? 1f : 1f - (t - 0.5f) / (Life - 0.5f));
                yield return null;
            }
            tmp.gameObject.SetActive(false);
            numbers.Enqueue(tmp);
            liveNumbers--;
        }
    }
}
