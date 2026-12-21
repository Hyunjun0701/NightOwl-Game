using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Runtime mood pass: night lighting, fog, re-toned surface materials, dust, steam, gate alarms.
    public class NOAmbience : MonoBehaviour
    {
        public static NOAmbience Instance { get; private set; }

        readonly List<Light> gateLights = new List<Light>();
        readonly List<Renderer> gateBeacons = new List<Renderer>();
        bool[] alarmGates = new bool[4];
        readonly List<ParticleSystem> gateSteam = new List<ParticleSystem>();

        public static bool ArenaV2 { get; private set; }

        void Awake()
        {
            Instance = this;
            ArenaV2 = GameObject.Find("NightOwl Arena V2") != null || GameObject.Find("NightOwl City") != null;
            if (ArenaV2)
            {
                ApplyLightingV2();
                return;
            }
            ApplyLighting();
            RetoneMaterials();
        }

        void ApplyLightingV2()
        {
            if (!NOArena.IsMegacity) RenderSettings.skybox = null;   // the megacity keeps its night-sky material
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.14f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.1f, 0.07f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.03f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.07f, 0.05f, 0.12f);
            RenderSettings.fogDensity = NOArena.IsMegacity ? 0.0036f : NOArena.IsCity ? 0.0052f : 0.0075f;
            if (NOArena.IsCity && !NOArena.IsMegacity)
            {
                // dark streets: the signs' spill lights (NightOwlArenaBuilder.NeonSpill) carry the colour, not the ambient
                float amb = NOLook.Get("ambient", 1f);
                RenderSettings.ambientSkyColor = new Color(0.083f, 0.074f, 0.144f) * amb;
                RenderSettings.ambientEquatorColor = new Color(0.051f, 0.035f, 0.074f) * amb;
                RenderSettings.ambientGroundColor = new Color(0.021f, 0.016f, 0.027f) * amb;
                RenderSettings.reflectionIntensity = NOLook.Get("refl", 1f);
            }
            if (NOArena.IsMegacity)
            {
                // smoky dusk: neutral-cool sky, warm soot haze — lets the signs carry the colour
                RenderSettings.ambientSkyColor = new Color(0.17f, 0.17f, 0.23f);
                RenderSettings.ambientEquatorColor = new Color(0.12f, 0.1f, 0.11f);
                RenderSettings.ambientGroundColor = new Color(0.05f, 0.04f, 0.04f);
                RenderSettings.fogColor = new Color(0.1f, 0.07f, 0.095f);   // matches the sky's horizon glow
                RenderSettings.reflectionIntensity = 0.55f;
            }
            NOSettings.ApplyQuality();
            // perf experiments: -pixel-lights N
            var args = System.Environment.GetCommandLineArgs();
            int pl = System.Array.IndexOf(args, "-pixel-lights");
            if (pl >= 0 && pl + 1 < args.Length && int.TryParse(args[pl + 1], out int n)) QualitySettings.pixelLightCount = n;
        }

        void Start()
        {
            // characters carry their own light like cel animation: on the dark street (r28 on) bodies lit only by the
            // ambient sank into the background and a pack 20 m out was just its red markers
            Shader.SetGlobalFloat("_NOCharLit", NOLook.Get("charlit", 2.5f));
            // and a hotter edge: the rim is what separates a body from the neon behind it
            Shader.SetGlobalFloat("_NORim", NOLook.Get("rim", 1.2f));
            BuildDust();
            BuildGateAlarms();
            BuildSteamVents();
            BuildStreetSteam();
            BuildNeonHaze();
            if (!ArenaV2) BuildHoloSigns();
            if (!NOGame.HasArg("-no-rain")) BuildRain();
            BuildTraffic();
            NOAudio.Instance.PlayAmbience(NOConfig.Instance.ambienceLoop, 0.3f);
        }

        void ApplyLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.12f, 0.2f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.06f, 0.1f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.02f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.045f, 0.07f);
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.reflectionIntensity = 0.6f;

            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (l.type == LightType.Directional)
                {
                    l.intensity = 0.28f;
                    l.color = new Color(0.55f, 0.65f, 1f);
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.85f;
                }
                else if (l.type == LightType.Point || l.type == LightType.Spot)
                {
                    l.intensity *= 1.6f;
                    l.range *= 1.15f;
                }
            }
        }

        void RetoneMaterials()
        {
            var map = new Dictionary<Material, Material>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null || m.shader.name != "Standard") continue;
                    if (!map.TryGetValue(m, out var tone))
                    {
                        tone = Retone(m);
                        map[m] = tone;
                    }
                    if (tone != m)
                    {
                        mats[i] = tone;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Material Retone(Material m)
        {
            bool emissive = m.IsKeywordEnabled("_EMISSION") && m.GetColor("_EmissionColor").maxColorComponent > 0.05f;
            Color c = m.color;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            float sat = c.maxColorComponent - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            var clone = new Material(m) { name = m.name + " (Night)" };
            if (emissive)
            {
                clone.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * 2.2f);
                return clone;
            }
            if (sat > 0.35f && lum > 0.25f)
            {
                // saturated blockout accents (cyan/magenta/red strips) become neon
                clone.EnableKeyword("_EMISSION");
                clone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                clone.SetColor("_EmissionColor", c * 2.4f);
                clone.color = c * 0.4f;
                return clone;
            }
            // neutral metal surfaces: darker, wetter
            clone.color = new Color(c.r * 0.42f, c.g * 0.44f, c.b * 0.5f, c.a);
            if (clone.HasProperty("_Glossiness")) clone.SetFloat("_Glossiness", Mathf.Max(m.GetFloat("_Glossiness"), 0.62f));
            if (clone.HasProperty("_Metallic")) clone.SetFloat("_Metallic", Mathf.Max(m.GetFloat("_Metallic"), 0.55f));
            return clone;
        }

        void BuildDust()
        {
            var go = new GameObject("Ambient Dust");
            go.transform.position = new Vector3(0f, 22f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 14f;
            main.startSpeed = 0.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startColor = new Color(0.6f, 0.8f, 1f, 0.5f);
            main.maxParticles = 1500;
            main.gravityModifier = 0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 90f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(80f, 2f, 80f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = NOMaterials.AdditiveInstance(new Color(0.5f, 0.7f, 1f, 0.35f));
            mat.mainTexture = NOFx.SoftDot;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Simulate(10f);
            ps.Play();
        }

        void BuildGateAlarms()
        {
            var arena = NOGame.Instance.Arena;
            for (int g = 0; g < 4; g++)
            {
                Vector3 p = arena.GatePosition((Gate)g);
                Vector3 inward = -new Vector3(p.x, 0f, p.z).normalized;
                var lgo = new GameObject("Gate Alarm Light " + g);
                lgo.transform.position = ArenaV2 ? p + Vector3.up * 10f + inward * 2f : p + Vector3.up * 5f + inward * 2f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 70f;
                l.range = 30f;
                l.color = NOMaterials.Red;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                gateLights.Add(l);

                var beacon = NOMaterials.Part(PrimitiveType.Cube, null, NOArena.IsCity ? p + Vector3.up * 14.3f - inward * 2.4f : ArenaV2 ? p + Vector3.up * 13.9f - inward * 2.4f : p + Vector3.up * 7.5f + inward * 0.5f, new Vector3(8f, 0.35f, 0.35f), NOMaterials.Emissive(NOMaterials.Red, 1f), new Vector3(0f, g % 2 == 0 ? 0f : 90f, 0f));
                beacon.name = "Gate Alarm Beacon " + g;
                var br = beacon.GetComponent<Renderer>();
                br.sharedMaterial = new Material(NOMaterials.Emissive(NOMaterials.Red, 1f));
                gateBeacons.Add(br);
            }
        }

        void BuildSteamVents()
        {
            var arena = NOGame.Instance.Arena;
            var smokeMat = NOMaterials.SmokeInstance(new Color(0.5f, 0.5f, 0.55f, 0.5f));
            for (int g = 0; g < 4; g++)
            {
                Vector3 p = arena.GatePosition((Gate)g);
                Vector3 inward = -new Vector3(p.x, 0f, p.z).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, inward);
                for (int s = -1; s <= 1; s += 2)
                    gateSteam.Add(SteamColumn("Gate Steam", p + side * 6f * s + inward * 1.5f + Vector3.up * 0.2f, smokeMat,
                        new Color(0.55f, 0.6f, 0.7f, 0.18f), 1.2f, 2.6f, 6f, 3.5f));
            }
        }

        // rising steam plume (cone up, fades in then out, grows as it climbs)
        static ParticleSystem SteamColumn(string name, Vector3 pos, Material mat, Color color, float minSize, float maxSize, float rate, float life)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.4f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.5f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Simulate(life + 0.5f);
            ps.Play();
            return ps;
        }

        // the signs' light hanging in the wet air: one soft additive glow per neon spill light, all in one particle draw
        void BuildNeonHaze()
        {
            // by path: every light inside the group carries the group's name too
            var spill = GameObject.Find("/NightOwl City/Lighting/Neon Spill");
            if (spill == null) return;
            var lights = spill.GetComponentsInChildren<Light>();
            Debug.Log($"[NightOwl] neon spill lights: {lights.Length}");
            float si = NOLook.Get("spill", 1f), sr = NOLook.Get("range", 1f);
            foreach (var l in lights)
            {
                l.intensity *= si;
                l.range *= sr;
            }
            // darker base albedo on the cube-model city (facade kit, stalls, props) so the neon carries the colour
            float alb = NOLook.Get("albedo", 1f);
            if (alb != 1f)
            {
                var seen = new HashSet<Material>();
                foreach (var cr in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    foreach (var m in cr.sharedMaterials)
                        if (m != null && m.name.StartsWith("BB ") && !m.name.Contains("_glow") && seen.Add(m)) m.color *= alb;
            }
            if (si <= 0f) spill.SetActive(false);
            else
            {
                spillLights = lights;
                spillPos = new Vector3[lights.Length];
                spillBase = new float[lights.Length];
                spillScore = new float[lights.Length];
                spillSorted = new float[lights.Length];
                for (int i = 0; i < lights.Length; i++)
                {
                    spillPos[i] = lights[i].transform.position;
                    spillBase[i] = lights[i].intensity;
                }
            }
            float hz = NOLook.Get("haze", 1f);
            if (si <= 0f || hz <= 0f || NOGame.HasArg("-no-haze")) return;
            var go = new GameObject("Neon Haze");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = lights.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = NOMaterials.AdditiveInstance(new Color(0.5f, 0.5f, 0.5f, 0.5f));
            mat.mainTexture = NOFx.SoftDot;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var parts = new ParticleSystem.Particle[lights.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                Color c = l.color;
                c.a = Mathf.Clamp01((0.05f + 0.035f * l.intensity) * hz);
                parts[i] = new ParticleSystem.Particle
                {
                    position = l.transform.position,
                    startSize = l.range * 0.85f,
                    startColor = c,
                    startLifetime = 1e6f,
                    remainingLifetime = 1e6f,
                };
            }
            ps.SetParticles(parts, parts.Length);
        }

        // Neon spill budget. Every lit spill light is one more deferred draw: with all 2000 on, a long street view
        // went from ~1000 to ~2400 set-pass calls and the frame from 9 to 16 ms. Only the nearest ones stay on
        // (how many follows the quality preset); the rest keep their sign glow and haze, which is all that reads
        // of them at that distance.
        static readonly int[] SpillBudget = { 80, 180, 320, 640 };
        Light[] spillLights;
        Vector3[] spillPos;
        float[] spillBase, spillScore, spillSorted;
        float spillTimer;

        void CullSpill(Camera cam)
        {
            if (spillLights == null || cam == null) return;
            spillTimer -= NOTime.Delta;
            if (spillTimer > 0f) return;
            spillTimer = 0.1f;
            Vector3 cp = cam.transform.position, cf = cam.transform.forward;
            int n = spillLights.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 to = spillPos[i] - cp;
                // lights behind the camera cost nothing (frustum-culled); the near ones stay on for when the view swings round
                spillScore[i] = to.magnitude * (Vector3.Dot(to, cf) < -8f ? 3f : 1f);
            }
            System.Array.Copy(spillScore, spillSorted, n);
            System.Array.Sort(spillSorted);
            int budget = (int)NOLook.Get("lights", SpillBudget[Mathf.Clamp(NOSettings.Quality, 0, 3)]);
            float cut = spillSorted[Mathf.Clamp(budget, 0, n - 1)];
            for (int i = 0; i < n; i++)
            {
                // the last fifth of the range fades out, so walking never pops a light
                float k = Mathf.Clamp01((cut - spillScore[i]) / (cut * 0.2f));
                bool on = k > 0.01f;
                var l = spillLights[i];
                if (l.enabled != on) l.enabled = on;
                if (on) l.intensity = spillBase[i] * k;
            }
        }

        // manhole steam along the four avenues: the smoky street level of the key art, dropped onto whatever
        // street surface is below each spot (roofs, awnings and bridges are skipped)
        void BuildStreetSteam()
        {
            if (!NOArena.IsCity) return;
            var mat = NOMaterials.SmokeInstance(new Color(0.62f, 0.56f, 0.66f, 0.5f));
            float[] along = { 18f, 34f, 52f, 74f, 98f, 126f, 158f };
            int placed = 0;
            for (int g = 0; g < 4; g++)
                for (int i = 0; i < along.Length; i++)
                {
                    Vector3 p = Quaternion.Euler(0f, g * 90f, 0f) * new Vector3((i % 2 == 0 ? 1f : -1f) * 4.5f, 0f, along[i]);
                    if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 1.2f || hit.normal.y < 0.9f) continue;
                    SteamColumn("Street Steam", hit.point + Vector3.up * 0.05f, mat, new Color(0.7f, 0.62f, 0.72f, 0.16f), 0.8f, 1.8f, 4f, 3f);
                    placed++;
                }
            Debug.Log($"[NightOwl] street steam vents: {placed}");
        }

        void BuildHoloSigns()
        {
            var art = NOConfig.Instance.titleKeyArt;
            var signs = new[]
            {
                (new Vector3(-40.5f, 20f, 18f), 90f, NOMaterials.Magenta, "나이트 아울"),
                (new Vector3(40.5f, 21f, -16f), -90f, NOMaterials.Cyan, "NIGHT OWL"),
                (new Vector3(16f, 22f, 40.5f), 0f, NOMaterials.Cyan, "STEAM ARC"),
                (new Vector3(-18f, 19f, -40.5f), 180f, NOMaterials.Magenta, "SECTOR 7"),
            };
            foreach (var (pos, yaw, color, text) in signs)
            {
                var root = new GameObject("Holo Sign " + text).transform;
                root.position = pos;
                root.rotation = Quaternion.Euler(0f, yaw, 0f);
                var frame = NOMaterials.Part(PrimitiveType.Quad, root, Vector3.zero, new Vector3(12f, 5f, 1f), NOMaterials.Additive(new Color(color.r * 0.15f, color.g * 0.15f, color.b * 0.15f, 0.6f)), new Vector3(0f, 180f, 0f));
                frame.layer = NOLayers.IgnoreRaycast;
                var edgeMat = NOMaterials.Emissive(color, 4f);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 2.55f, 0.05f), new Vector3(12.2f, 0.12f, 0.1f), edgeMat);
                NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -2.55f, 0.05f), new Vector3(12.2f, 0.12f, 0.1f), edgeMat);
                var tgo = new GameObject("Text");
                tgo.transform.SetParent(root, false);
                tgo.transform.localPosition = new Vector3(0f, 0f, -0.05f);
                tgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var tmp = tgo.AddComponent<TMPro.TextMeshPro>();
                tmp.font = NOUI.Font;
                tmp.text = text;
                tmp.fontSize = 28f;
                tmp.alignment = TMPro.TextAlignmentOptions.Center;
                tmp.color = color * 1.6f;
                tmp.rectTransform.sizeDelta = new Vector2(12f, 5f);
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 8f;
                tmp.fontSizeMax = 40f;
                var l = new GameObject("Sign Light").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = new Vector3(0f, 0f, -3f);
                l.color = color;
                l.range = 16f;
                l.intensity = 1.6f;
                l.shadows = LightShadows.None;
            }
        }

        ParticleSystem rain;

        // stage weather: heavier (acid) or lighter rain; the acid stage also tints the drops green
        public void SetRainMultiplier(float k)
        {
            if (rain == null) return;
            var em = rain.emission;
            em.rateOverTime = 1800f * k;
            var main = rain.main;
            main.maxParticles = Mathf.RoundToInt(4000 * Mathf.Max(1f, k));
            if (NOStages.Selected == 1) main.startColor = new Color(0.6f, 1f, 0.5f, 0.38f);
        }

        void BuildRain()
        {
            var go = new GameObject("Rain");
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop();
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.4f;
            main.startSpeed = 26f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            main.startColor = new Color(0.6f, 0.75f, 1f, 0.35f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = rain.emission;
            em.rateOverTime = 1800f;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1f, 40f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var vel = rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.5f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.5f);
            var col = rain.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.Low;
            col.lifetimeLoss = 1f;
            col.collidesWith = NOArena.FloorMask;
            // splash sub-emitter
            var splashGo = new GameObject("Rain Splash");
            splashGo.transform.SetParent(go.transform, false);
            var splash = splashGo.AddComponent<ParticleSystem>();
            splash.Stop();
            var sm = splash.main;
            sm.startLifetime = 0.25f;
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            sm.startColor = new Color(0.6f, 0.75f, 1f, 0.5f);
            sm.gravityModifier = 1f;
            sm.maxParticles = 1500;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = splash.emission;
            sem.rateOverTime = 0f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
            var sshape = splash.shape;
            sshape.shapeType = ParticleSystemShapeType.Hemisphere;
            sshape.radius = 0.05f;
            var sr = splashGo.GetComponent<ParticleSystemRenderer>();
            var smat = NOMaterials.AdditiveInstance(new Color(0.55f, 0.7f, 1f, 0.4f));
            smat.mainTexture = NOFx.SoftDot;
            sr.sharedMaterial = smat;
            var subs = rain.subEmitters;
            subs.enabled = true;
            subs.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.35f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1f;
            var mat = NOMaterials.AdditiveInstance(new Color(0.55f, 0.7f, 1f, 0.3f));
            mat.mainTexture = NOFx.SoftDot;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rain.Play();
        }

        readonly List<(Transform t, float radius, float height, float speed, float phase)> traffic = new List<(Transform, float, float, float, float)>();

        static readonly string[] Crafts = { "craft_speederA", "craft_speederB", "craft_racer", "craft_speederC", "craft_cargoA", "craft_speederD", "craft_cargoB" };

        // Kenney CC0 hover craft in a dark paint with a neon trim
        static Transform CraftHull(Transform car, int i, float length, Material body)
        {
            var accent = NOMaterials.Emissive(i % 2 == 0 ? NOMaterials.Cyan : NOMaterials.Magenta, 0.7f);
            return NOModels.Spawn(Crafts[i % Crafts.Length], car, length, Vector3.zero, Quaternion.identity, false, NOModels.KenneyPaint(body, accent));
        }

        void BuildTraffic()
        {
            var body = NOMaterials.Lit(new Color(0.05f, 0.05f, 0.07f), 0.8f, 0.7f);
            for (int i = 0; i < 26; i++)
            {
                var car = new GameObject("Sky Car " + i).transform;
                if (CraftHull(car, i, 3.8f, body) == null)
                    NOMaterials.Part(PrimitiveType.Cube, car, Vector3.zero, new Vector3(1.6f, 0.6f, 3.6f), body);
                bool warm = Random.value < 0.5f;
                var lampMat = NOMaterials.Emissive(warm ? new Color(1f, 0.7f, 0.4f) : new Color(1f, 0.1f, 0.2f), 8f);
                NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, 0f, 1.85f), new Vector3(1.4f, 0.15f, 0.1f), NOMaterials.Emissive(new Color(0.8f, 0.9f, 1f), 8f));
                NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, 0f, -1.85f), new Vector3(1.4f, 0.15f, 0.1f), lampMat);
                NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, -0.32f, 0f), new Vector3(1.2f, 0.04f, 3f), NOMaterials.Emissive(Random.value < 0.5f ? NOMaterials.Cyan : NOMaterials.Magenta, 4f));
                var trail = car.gameObject.AddComponent<TrailRenderer>();
                trail.time = 0.6f;
                trail.startWidth = 0.5f;
                trail.endWidth = 0f;
                trail.sharedMaterial = NOMaterials.AdditiveInstance(warm ? new Color(1f, 0.5f, 0.3f, 0.5f) : new Color(1f, 0.1f, 0.2f, 0.5f));
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var rr in car.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                traffic.Add((car, NOArena.IsMegacity ? Random.Range(290f, 420f) : NOArena.IsCity ? Random.Range(130f, 230f) : Random.Range(70f, 170f), NOArena.IsMegacity ? Random.Range(80f, 170f) : NOArena.IsCity ? Random.Range(60f, 130f) : Random.Range(45f, 110f), Random.Range(0.08f, 0.2f) * (Random.value < 0.5f ? -1f : 1f), Random.value * Mathf.PI * 2f));
            }
            if (NOArena.IsMegacity) BuildSkyLanes(body);
        }

        // flying traffic streaming along sky lanes right above the streets (visible from the ground):
        // straight corridors on the boulevard / avenue axes at a few altitude bands, both directions
        readonly List<(Transform tr, Vector3 origin, Vector3 dir, float span, float speed, float offset)> laneCars = new List<(Transform, Vector3, Vector3, float, float, float)>();

        void BuildSkyLanes(Material body)
        {
            float[] lines = { -150f, -64f, 0f, 64f, 150f };
            int n = 0;
            foreach (float line in lines)
                foreach (bool alongX in new[] { true, false })
                    for (int k = 0; k < 4; k++)
                    {
                        float alt = 26f + (n * 37 % 5) * 10f + Random.Range(-2f, 2f);
                        float lane = (k % 2 == 0 ? -1f : 1f) * 3f;
                        Vector3 dir = alongX ? Vector3.right : Vector3.forward;
                        if (k % 2 == 1) dir = -dir;
                        Vector3 origin = alongX ? new Vector3(0f, alt, line + lane) : new Vector3(line + lane, alt, 0f);
                        var car = new GameObject("Lane Car " + n).transform;
                        if (CraftHull(car, n, 4.2f, body) == null)
                        {
                            NOMaterials.Part(PrimitiveType.Cube, car, Vector3.zero, new Vector3(1.8f, 0.7f, 4f), body);
                            NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, 0.45f, -0.3f), new Vector3(1.4f, 0.4f, 2f), body);
                        }
                        NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, 0f, 2.02f), new Vector3(1.5f, 0.18f, 0.08f), NOMaterials.Emissive(new Color(0.85f, 0.92f, 1f), 7f));
                        NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, 0f, -2.02f), new Vector3(1.5f, 0.18f, 0.08f), NOMaterials.Emissive(new Color(1f, 0.1f, 0.15f), 7f));
                        NOMaterials.Part(PrimitiveType.Cube, car, new Vector3(0f, -0.38f, 0f), new Vector3(1.3f, 0.04f, 3.4f), NOMaterials.Emissive(Random.value < 0.5f ? NOMaterials.Cyan : NOMaterials.Magenta, 4f));
                        var trail = car.gameObject.AddComponent<TrailRenderer>();
                        trail.time = 0.5f;
                        trail.startWidth = 0.45f;
                        trail.endWidth = 0f;
                        trail.sharedMaterial = NOMaterials.AdditiveInstance(new Color(1f, 0.15f, 0.2f, 0.45f));
                        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        foreach (var rr in car.GetComponentsInChildren<Renderer>()) { rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.gameObject.layer = NOLayers.IgnoreRaycast; }
                        laneCars.Add((car, origin, dir, 520f, Random.Range(22f, 38f), Random.value * 520f));
                        n++;
                    }
        }

        void LateUpdate()
        {
            var cam = NOGame.Instance != null && NOGame.Instance.Player != null ? NOGame.Instance.Player.Cam : null;
            Camera active = Camera.main != null ? Camera.main : cam;
            if (rain != null && active != null) rain.transform.position = active.transform.position + Vector3.up * 16f;
            CullSpill(active);
            float t = Time.time;
            foreach (var (tr, radius, height, speed, phase) in traffic)
            {
                float a = phase + t * speed;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, height + Mathf.Sin(t * 0.3f + phase) * 3f, Mathf.Sin(a) * radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(speed);
                tr.position = p;
                tr.rotation = Quaternion.LookRotation(tangent);
            }
            foreach (var (tr, origin, dir, span, speed, offset) in laneCars)
            {
                float d = Mathf.Repeat(offset + t * speed, span) - span * 0.5f;
                Vector3 np = origin + dir * d + Vector3.up * Mathf.Sin(t * 0.7f + offset) * 0.6f;
                bool wrapped = (tr.position - np).sqrMagnitude > 2500f;
                tr.position = np;
                tr.rotation = Quaternion.LookRotation(dir);
                if (wrapped) tr.GetComponent<TrailRenderer>()?.Clear();   // no streak across the map
            }
        }

        public void SetGateAlarm(bool[] gates)
        {
            if (NOArena.IsMegacity) gates = new bool[4];
            alarmGates = (bool[])gates.Clone();
            for (int g = 0; g < gateSteam.Count; g++)
            {
                var em = gateSteam[g].emission;
                em.rateOverTime = alarmGates[g / 2] ? 18f : 6f;
            }
        }

        void Update()
        {
            float t = Time.time;
            var game = NOGame.Instance;
            bool preview = game.State == GameState.Ready;
            for (int g = 0; g < gateLights.Count; g++)
            {
                bool on = alarmGates[g] || (preview && game.ActiveGates[g]);
                float pulse = on ? (alarmGates[g] ? 0.5f + 0.5f * Mathf.Sin(t * 7f + g) : 0.3f + 0.2f * Mathf.Sin(t * 2f)) : 0f;
                gateLights[g].intensity = pulse * 7f;
                gateLights[g].color = alarmGates[g] ? NOMaterials.Red : NOMaterials.Amber;
                var c = (alarmGates[g] ? NOMaterials.Red : preview && game.ActiveGates[g] ? NOMaterials.Amber : new Color(0.2f, 0.05f, 0.05f)) * (0.6f + pulse * 5f);
                gateBeacons[g].sharedMaterial.SetColor("_EmissionColor", c);
            }
        }
    }
}
