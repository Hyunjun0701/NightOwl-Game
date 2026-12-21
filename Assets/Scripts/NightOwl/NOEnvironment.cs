using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Living-world layer: animated blast doors with heavy door/steam/klaxon audio,
    // spatial ambience loops (rain, machinery, wind, city hum, neon buzz, distant sirens),
    // ground mist, rain splashes and sparking neon.
    public class NOEnvironment : MonoBehaviour
    {
        public static NOEnvironment Instance { get; private set; }

        class Door
        {
            public Transform t;
            public Vector3 closed, open;
            public int gate;
        }

        readonly List<Door> doors = new List<Door>();
        readonly float[] doorState = new float[4];
        readonly float[] doorTarget = new float[4];
        readonly AudioSource[] klaxons = new AudioSource[4];
        readonly ParticleSystem[] doorSteam = new ParticleSystem[4];
        readonly Renderer[] pillars = new Renderer[4];
        readonly Light[] pillarLights = new Light[4];
        float nextSiren = 20f, nextSpark = 3f;
        readonly List<Transform> signs = new List<Transform>();
        ParticleSystem sparks;

        void Awake() => Instance = this;

        readonly List<Transform> gears = new List<Transform>();
        readonly List<(Transform t, Vector3 home, float phase)> trolleys = new List<(Transform, Vector3, float)>();
        int stacks;
        readonly Vector3[] doorPoints = new Vector3[4];
        readonly bool[] hasDoorPoint = new bool[4];

        // the inner blast doors (their sounds/steam) - the spawn breach may be far outside in the megacity
        Vector3 DoorPoint(int g) => hasDoorPoint[g] ? doorPoints[g] : NOGame.Instance.Arena.GatePosition((Gate)g);

        void StackSteam(Vector3 pos)
        {
            var go = new GameObject("Stack Steam");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = 6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startColor = new Color(0.6f, 0.6f, 0.66f, 0.2f);
            main.maxParticles = 50;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 1.4f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.4f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = NOMaterials.SmokeInstance(new Color(0.55f, 0.55f, 0.6f, 0.45f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Simulate(6f);
            ps.Play();
        }

        class NeonFlicker
        {
            public TMPro.TextMeshPro text;
            public Color baseColor;
            public float next, off;
            public bool broken;
        }

        class Drone
        {
            public Transform t, rotorRoot, cone;
            public Transform pool;
            public Renderer blinkR, blinkG;
            public float radius, height, speed, phase;
            public Transform[] rotors;
        }

        readonly List<NeonFlicker> neonTexts = new List<NeonFlicker>();
        readonly List<(Renderer r, float phase)> beacons = new List<(Renderer, float)>();
        readonly List<Transform> fans = new List<Transform>();
        readonly List<Drone> drones = new List<Drone>();
        float beaconTick;
        Material coneMat, coneMat2;
        Transform train;
        Vector3 trainStart;
        AudioSource trainSrc;

        static Material MakePoolMat()
        {
            var m = NOMaterials.AdditiveInstance(new Color(0.6f, 0.85f, 1f, 0.28f));
            m.mainTexture = NOFx.SoftDot;
            return m;
        }

        void StallSteam(Vector3 pos)
        {
            var go = new GameObject("Stall Steam");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = 2.2f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startColor = new Color(0.8f, 0.8f, 0.85f, 0.25f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 7f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.4f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = NOMaterials.SmokeInstance(new Color(0.6f, 0.6f, 0.62f, 0.5f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        static Mesh ConeMesh(float length, float angle)
        {
            const int seg = 20;
            float radius = length * Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad);
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, length));
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            var tris = new List<int>();
            for (int i = 1; i <= seg; i++) { tris.Add(0); tris.Add(i); tris.Add(i + 1); }
            var m = new Mesh { name = "Spot Cone" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        void BuildDrones()
        {
            coneMat = NOMaterials.AdditiveInstance(new Color(0.5f, 0.8f, 1f, 0.035f));
            coneMat.mainTexture = NOFx.SoftDot;
            // three nested cones instead of one: a single flat-alpha cone came out of the palette pass as a hard-edged
            // orange wedge across the sky; nesting gives a bright core that fades toward the rim
            var cones = new[] { ConeMesh(26f, 22f), ConeMesh(26f, 14f), ConeMesh(26f, 7f) };
            var body = NOMaterials.Lit(new Color(0.07f, 0.08f, 0.1f), 0.8f, 0.6f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                var d = new Drone { radius = NOArena.IsCity ? 22f + i * 16f : 14f + i * 7f, height = NOArena.IsCity ? 24f + i * 3f : 19f + i * 3.5f, speed = (i % 2 == 0 ? 1f : -1f) * (0.12f + i * 0.03f), phase = i * 2.1f };
                d.t = new GameObject("Search Drone " + i).transform;
                // the Quaternius gun-drone model as the police search drone (boxes only if the model is missing)
                bool model = NOModels.Spawn("RobotDrone", d.t, 2.2f, Vector3.zero, Quaternion.identity) != null;
                if (!model)
                {
                    NOMaterials.Part(PrimitiveType.Cube, d.t, Vector3.zero, new Vector3(1.1f, 0.3f, 1.5f), body);
                    NOMaterials.Part(PrimitiveType.Cube, d.t, new Vector3(0f, 0.2f, -0.2f), new Vector3(0.6f, 0.15f, 0.7f), brass);
                }
                NOMaterials.Part(PrimitiveType.Cube, d.t, new Vector3(0f, -0.12f, 0.75f), new Vector3(0.9f, 0.08f, 0.04f), NOMaterials.Emissive(NOMaterials.Cyan, 4f));
                d.rotors = new Transform[4];
                for (int k = 0; k < 4; k++)
                {
                    Vector3 arm = new Vector3(k < 2 ? -0.95f : 0.95f, 0.1f, k % 2 == 0 ? -0.8f : 0.8f);
                    var rotor = new GameObject("Rotor").transform;
                    rotor.SetParent(d.t, false);
                    rotor.localPosition = arm + Vector3.up * 0.08f;
                    d.rotors[k] = rotor;
                    if (model) continue;
                    NOMaterials.Part(PrimitiveType.Cube, d.t, arm * 0.5f, new Vector3(0.9f, 0.08f, 0.12f), body, new Vector3(0f, Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg + 90f, 0f));
                    NOMaterials.Part(PrimitiveType.Cube, rotor, Vector3.zero, new Vector3(0.9f, 0.02f, 0.1f), NOMaterials.Lit(new Color(0.3f, 0.3f, 0.35f), 0.6f, 0.5f));
                }
                d.blinkR = NOMaterials.Part(PrimitiveType.Cube, d.t, new Vector3(-0.6f, 0f, -0.7f), Vector3.one * 0.12f, NOMaterials.Emissive(NOMaterials.Red, 8f)).GetComponent<Renderer>();
                d.blinkG = NOMaterials.Part(PrimitiveType.Cube, d.t, new Vector3(0.6f, 0f, -0.7f), Vector3.one * 0.12f, NOMaterials.Emissive(new Color(0.2f, 1f, 0.4f), 8f)).GetComponent<Renderer>();
                var spotGo = new GameObject("Drone Spot");
                spotGo.transform.SetParent(d.t, false);
                spotGo.transform.localPosition = new Vector3(0f, -0.25f, 0.5f);
                // no real light (too expensive with thousands of props): a fake light pool on the floor instead
                var pool = NOMaterials.Part(PrimitiveType.Quad, null, Vector3.zero, Vector3.one * 7f, coneMat2 ??= MakePoolMat(), new Vector3(90f, 0f, 0f));
                pool.name = "Drone Light Pool";
                pool.layer = NOLayers.IgnoreRaycast;
                pool.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.pool = pool.transform;
                foreach (var mesh in cones)
                {
                    var coneGo = new GameObject("Spot Cone");
                    coneGo.transform.SetParent(spotGo.transform, false);
                    coneGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    coneGo.AddComponent<MeshRenderer>().sharedMaterial = coneMat;
                    if (d.cone == null) d.cone = coneGo.transform;
                }
                foreach (var rr in d.t.GetComponentsInChildren<Renderer>()) { rr.gameObject.layer = NOLayers.IgnoreRaycast; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                drones.Add(d);
            }
        }

        void UpdateDetails(float dt)
        {
            float time = Time.time;
            var game = NOGame.Instance;
            bool alarm = game.State == GameState.Wave;
            var cam = Camera.main != null ? Camera.main.transform : null;
            // drones sweep the arena; red searchlights during a breach
            foreach (var d in drones)
            {
                float a = d.phase + time * d.speed;
                Vector3 pos = new Vector3(Mathf.Cos(a) * d.radius, d.height + Mathf.Sin(time * 0.7f + d.phase) * 1.2f, Mathf.Sin(a) * d.radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(d.speed);
                d.t.position = pos;
                d.t.rotation = Quaternion.Slerp(d.t.rotation, Quaternion.LookRotation(tangent) * Quaternion.Euler(8f, 0f, -Mathf.Sign(d.speed) * 10f), dt * 3f);
                Vector3 target = new Vector3(pos.x * 0.4f + Mathf.Sin(time * 0.6f + d.phase) * 10f, 0f, pos.z * 0.4f + Mathf.Cos(time * 0.45f + d.phase * 2f) * 10f);
                if (alarm && game.Alive.Count > 0)
                {
                    var e = game.Alive[(int)(d.phase * 7f) % game.Alive.Count];
                    if (e != null) target = Vector3.Lerp(target, e.transform.position, 0.8f);
                }
                var spotT = d.cone.parent;
                spotT.rotation = Quaternion.Slerp(spotT.rotation, Quaternion.LookRotation(target - spotT.position), dt * 1.5f);
                // the pool is a flat quad: on a wall or the reactor glass it stood off the surface as a hard bright wedge,
                // and on an awning or car roof near eye level it sliced through the view as huge grey planes
                if (Physics.Raycast(spotT.position, spotT.forward, out var ph, 60f, NOArena.FloorMask, QueryTriggerInteraction.Ignore)
                    && ph.normal.y > 0.6f && !(cam != null && ph.point.y > cam.position.y - 1.2f && (ph.point - cam.position).sqrMagnitude < 144f))
                {
                    d.pool.gameObject.SetActive(true);
                    d.pool.position = ph.point + ph.normal * 0.05f;
                    d.pool.rotation = Quaternion.LookRotation(-ph.normal);
                    d.pool.localScale = Vector3.one * Mathf.Clamp(ph.distance * 0.42f, 3f, 12f);
                }
                else d.pool.gameObject.SetActive(false);
                foreach (var r in d.rotors) r.Rotate(0f, 1800f * dt, 0f, Space.Self);
                bool blink = Mathf.Repeat(time * 1.3f + d.phase, 1f) < 0.12f;
                d.blinkR.enabled = blink;
                d.blinkG.enabled = !blink && Mathf.Repeat(time * 1.3f + d.phase + 0.5f, 1f) < 0.12f;
            }
            if (train != null)
            {
                // monorail glides across the south district every ~40 s
                float cyc = Mathf.Repeat(time + 8f, 40f);
                float ext = NOArena.MapHalf + 40f;
                float x = Mathf.Lerp(-ext, ext, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cyc / 26f)));
                train.position = new Vector3(x, trainStart.y, trainStart.z);
                if (trainSrc != null) trainSrc.volume = cyc < 26f ? 0.35f : 0f;
            }
            if (coneMat == null) goto Signs;
            // per layer: the core where all three cones overlap ends up a little brighter than the old single cone
            coneMat.SetColor("_TintColor", alarm ? new Color(1f, 0.3f, 0.25f, 0.018f) : new Color(0.5f, 0.8f, 1f, 0.012f));
            if (coneMat2 != null) coneMat2.SetColor("_TintColor", alarm ? new Color(1f, 0.3f, 0.25f, 0.35f) : new Color(0.6f, 0.85f, 1f, 0.28f));
        Signs:

            // neon signs sputter
            foreach (var n in neonTexts)
            {
                if (n.text == null) continue;
                n.next -= dt;
                if (n.off > 0f)
                {
                    n.off -= dt;
                    if (n.off <= 0f) n.text.color = n.baseColor;
                }
                else if (n.next <= 0f)
                {
                    n.off = Random.Range(0.04f, 0.14f);
                    n.next = n.broken ? Random.Range(0.1f, 0.9f) : Random.Range(4f, 16f);
                    n.text.color = new Color(n.baseColor.r * 0.15f, n.baseColor.g * 0.15f, n.baseColor.b * 0.15f, n.baseColor.a);
                }
            }

            // aviation beacons blink; fans spin
            beaconTick -= dt;
            if (beaconTick <= 0f)
            {
                beaconTick = 0.1f;
                foreach (var (r, ph) in beacons) if (r != null) r.enabled = Mathf.Repeat(time * 0.8f + ph, 1f) < 0.35f;
            }
            foreach (var f in fans) if (f != null) f.Rotate(0f, 240f * dt, 0f, Space.Self);
            // megacity machinery: wall gears turn, gantry trolleys shuttle containers along their beams
            for (int i = 0; i < gears.Count; i++) if (gears[i] != null) gears[i].Rotate(0f, 0f, (i % 2 == 0 ? 14f : -18f) * dt, Space.Self);
            foreach (var (tr, home, ph) in trolleys)
                if (tr != null) tr.position = home + tr.right * Mathf.Sin(time * 0.12f + ph) * 17f;
        }

        void Start()
        {
            FindDoors();
            BuildAudio();
            BuildMist();
            BuildSparks();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t.name.StartsWith("Blade Sign")) signs.Add(t);
                if (t.name == "Beacon" || t.name == "Antenna Beacon")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) beacons.Add((r, Random.value * 6f));
                }
                if (t.name.StartsWith("Prop_Fan")) fans.Add(t);
                if (t.name == "Gear Rotor") gears.Add(t);
                if (t.name == "Crane Trolley") trolleys.Add((t, t.position, Random.value * 10f));
                if (t.name == "Smokestack Top" && stacks < 16) { stacks++; StackSteam(t.position); }
                if (t.name.StartsWith("Stall ") && (t.name.Contains("ラーメン") || t.name.Contains("焼き鳥") || t.name.Contains("たこ焼き") || t.name.Contains("餃子") || t.name.Contains("おでん") || t.name.Contains("떡볶이")))
                    StallSteam(t.TransformPoint(new Vector3(0f, 1.35f, 0.1f)));
            }
            foreach (var tmp in FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Exclude))
            {
                if (tmp.name != "Sign Text" && !tmp.name.StartsWith("Label")) continue;
                if (NOGame.HasArg("-no-flicker")) continue;
                // wayfinding signs (NIGHT OWL // HQ, the SECTOR 7 gates, district gantries) only blink now and then:
                // a "broken" one sat at 15% brightness a fifth of the time and the HQ sign read as half dead
                bool wayfinding = tmp.text.Contains("//") || tmp.text.Contains("SECTOR");
                neonTexts.Add(new NeonFlicker { text = tmp, baseColor = tmp.color, next = Random.Range(1f, 12f), broken = !wayfinding && Random.value < 0.15f });
            }
            if (!NOGame.HasArg("-no-drones")) BuildDrones();
            var trainGo = GameObject.Find("Monorail Train");
            if (trainGo != null)
            {
                train = trainGo.transform;
                trainStart = train.position;
                trainSrc = train.gameObject.AddComponent<AudioSource>();
                trainSrc.clip = NOSynth.HumLoop(48f, 0.6f);
                trainSrc.loop = true;
                trainSrc.spatialBlend = 1f;
                trainSrc.rolloffMode = AudioRolloffMode.Linear;
                trainSrc.minDistance = 8f;
                trainSrc.maxDistance = 70f;
                trainSrc.volume = 0.35f;
                trainSrc.pitch = 0.6f;
                trainSrc.dopplerLevel = 0.6f;
                trainSrc.Play();
            }
        }

        // ------------------------------------------------------------------ doors

        void FindDoors()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (!t.name.StartsWith("Blast Door") || t.parent == null || !t.parent.name.StartsWith("Gate ")) continue;
                int gate = "NESW".IndexOf(t.parent.name[5]);
                if (gate < 0) continue;
                Vector3 lateral = t.right * (t.name.EndsWith("L") ? -1f : 1f);
                doors.Add(new Door { t = t, closed = t.position, open = t.position + lateral * (NOArena.IsMegacity ? 9.2f : 6.3f), gate = gate });
            }
            var sum = new Vector3[4];
            var cnt = new int[4];
            foreach (var d in doors) { sum[d.gate] += d.closed; cnt[d.gate]++; }
            for (int g = 0; g < 4; g++) if (cnt[g] > 0) { doorPoints[g] = sum[g] / cnt[g] - Vector3.up * 5.4f; hasDoorPoint[g] = true; }
            var arena = NOGame.Instance.Arena;
            var steamMat = NOMaterials.SmokeInstance(new Color(0.6f, 0.62f, 0.7f, 0.55f));
            for (int g = 0; g < 4; g++)
            {
                Vector3 p = arena.GatePosition((Gate)g);
                Vector3 inward = -new Vector3(p.x, 0f, p.z).normalized;
                var go = new GameObject("Door Steam Burst " + g);
                go.transform.position = DoorPoint(g) + Vector3.up * 1f + inward * 0.5f;
                go.transform.rotation = Quaternion.LookRotation(inward + Vector3.up * 0.3f);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop();
                var main = ps.main;
                main.loop = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
                main.startColor = new Color(0.6f, 0.62f, 0.7f, 0.35f);
                main.maxParticles = 300;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = -0.05f;
                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 60), new ParticleSystem.Burst(0.25f, 40) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(12f, 8f, 0.5f);
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = steamMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                doorSteam[g] = ps;

                // tall red breach pillar: readable from anywhere in the arena
                var pillar = NOMaterials.Part(PrimitiveType.Cylinder, null, p + (-inward) * 1.2f + Vector3.up * 30f, new Vector3(1.4f, 30f, 1.4f), NOMaterials.AdditiveInstance(new Color(1f, 0.1f, 0.05f, 0.3f)));
                pillar.name = "Breach Pillar " + g;
                pillar.layer = NOLayers.IgnoreRaycast;
                pillars[g] = pillar.GetComponent<Renderer>();
                pillars[g].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pillars[g].enabled = false;
                var core = NOMaterials.Part(PrimitiveType.Cylinder, pillar.transform, Vector3.zero, new Vector3(0.3f, 1f, 0.3f), NOMaterials.Emissive(new Color(1f, 0.15f, 0.1f), 6f));
                core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var pl = new GameObject("Breach Pillar Light").AddComponent<Light>();
                pl.transform.position = p + Vector3.up * 3f;
                pl.color = new Color(1f, 0.12f, 0.08f);
                pl.range = 18f;
                pl.intensity = 0f;
                pl.shadows = LightShadows.None;
                pillarLights[g] = pl;

                var k = new GameObject("Gate Klaxon " + g).AddComponent<AudioSource>();
                k.transform.position = DoorPoint(g) + Vector3.up * 8f;
                k.clip = NOConfig.Instance.klaxon;
                k.loop = true;
                k.spatialBlend = 1f;
                k.rolloffMode = AudioRolloffMode.Linear;
                k.minDistance = 6f;
                k.maxDistance = 70f;
                k.volume = 0f;
                k.dopplerLevel = 0f;
                klaxons[g] = k;
            }
        }

        public void OpenGates(bool[] gates)
        {
            if (NOArena.IsMegacity) return;
            var cfg = NOConfig.Instance;
            var arena = NOGame.Instance.Arena;
            for (int g = 0; g < 4; g++)
            {
                if (!gates[g]) continue;
                doorTarget[g] = 1f;
                Vector3 p = DoorPoint(g) + Vector3.up * 5f;
                StartCoroutine(DoorOpenSequence(g, p));
            }
        }

        IEnumerator DoorOpenSequence(int g, Vector3 p)
        {
            var cfg = NOConfig.Instance;
            var audio = NOAudio.Instance;
            // klaxon warm-up, then the heavy unlock clunk + hiss + grinding slide
            if (klaxons[g] != null && klaxons[g].clip != null)
            {
                klaxons[g].volume = 0.4f;
                klaxons[g].Play();
            }
            audio.PlayAt(cfg.doorSlam, p, 1f, 0.45f, 1f, 90f);
            audio.PlayAt(cfg.grenadeExplode, p, 0.35f, 0.55f, 1f, 90f);
            yield return new WaitForSeconds(0.35f);
            audio.PlayAt(NOSynth.SteamHiss(), p + Vector3.down * 3f, 0.8f, 1f, 1f, 70f);
            audio.PlayAt(cfg.doorOpen, p, 1f, 0.38f, 1f, 90f);
            audio.PlayAt(NOSynth.Grind(), p, 0.7f, 1f, 1f, 80f);
            if (doorSteam[g] != null) doorSteam[g].Play();
            // the horde behind the door howls as it opens
            for (int i = 0; i < 6; i++)
            {
                var growl = NOConfig.Pick(cfg.enemyGrowls);
                audio.PlayAt(growl, p + Random.insideUnitSphere * 5f + (new Vector3(p.x, 0f, p.z).normalized * 6f), 0.9f, Random.Range(0.5f, 0.8f), 1f, 90f);
            }
            if (cfg.titanRoars != null && cfg.titanRoars.Length > 0) audio.PlayAt(NOConfig.Pick(cfg.titanRoars), p, 0.5f, 0.6f, 1f, 90f);
            NOFx.Instance.FlashLight(p, new Color(1f, 0.15f, 0.08f), 4f, 18f, 0.8f);   // a 30 m flash flooded the plaza red
            yield return new WaitForSeconds(2.2f);
            // fade the klaxon out - it only marks the breach, it doesn't nag for the whole wave
            float v = klaxons[g] != null ? klaxons[g].volume : 0f;
            for (float f = 0f; f < 0.6f && klaxons[g] != null; f += Time.deltaTime)
            {
                klaxons[g].volume = Mathf.Lerp(v, 0f, f / 0.6f);
                yield return null;
            }
            if (klaxons[g] != null) klaxons[g].Stop();
        }

        public void CloseGates()
        {
            var arena = NOGame.Instance.Arena;
            for (int g = 0; g < 4; g++)
            {
                if (doorTarget[g] < 0.5f) continue;
                doorTarget[g] = 0f;
                Vector3 p = DoorPoint(g) + Vector3.up * 5f;
                NOAudio.Instance.PlayAt(NOSynth.Grind(), p, 0.6f, 0.9f, 1f, 80f);
                StartCoroutine(SlamLater(p));
                if (klaxons[g] != null) klaxons[g].Stop();
            }
        }

        IEnumerator SlamLater(Vector3 p)
        {
            yield return new WaitForSeconds(2.4f);
            NOAudio.Instance.PlayAt(NOConfig.Instance.doorSlam, p, 1f, 0.4f, 1f, 90f);
            NOAudio.Instance.PlayAt(NOConfig.Instance.grenadeExplode, p, 0.3f, 0.6f, 1f, 80f);
        }

        // ------------------------------------------------------------------ ambience audio

        AudioSource Loop(string name, AudioClip clip, Vector3 pos, float volume, float spatial, float maxDist, float pitch = 1f)
        {
            if (clip == null) return null;
            var s = new GameObject("Ambience " + name).AddComponent<AudioSource>();
            s.transform.position = pos;
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.pitch = pitch;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 4f;
            s.maxDistance = maxDist;
            s.dopplerLevel = 0f;
            s.time = Random.Range(0f, clip.length * 0.9f);
            s.Play();
            return s;
        }

        void BuildAudio()
        {
            var cfg = NOConfig.Instance;
            var core = NOGame.Instance.Arena.CorePosition;
            // (no rain or wind bed: both were synthesized hiss, and under a fight they read as static over the whole game)
            // (the reactor is where the fight is: at 0.28 out to 30 m its drone was the loudest thing left under it)
            Loop("Reactor Machinery", cfg.machineLoop, core, 0.1f, 1f, 16f, 0.8f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int g = 0; g < 4; g++) doorState[g] = Mathf.MoveTowards(doorState[g], doorTarget[g], dt / (doorTarget[g] > doorState[g] ? 2.6f : 2.2f));
            foreach (var d in doors)
            {
                float k = Mathf.SmoothStep(0f, 1f, doorState[d.gate]);
                // small shudder while moving
                bool moving = Mathf.Abs(doorState[d.gate] - doorTarget[d.gate]) > 0.001f;
                Vector3 shake = moving ? Random.insideUnitSphere * 0.03f : Vector3.zero;
                d.t.position = Vector3.Lerp(d.closed, d.open, k) + shake;
            }
            var game = NOGame.Instance;
            UpdateDetails(dt);
            for (int g = 0; g < 4; g++)
            {
                if (pillars[g] == null) continue;
                bool on = !NOArena.IsMegacity && game.ActiveGates[g] && (game.State == GameState.Wave || game.State == GameState.Ready);
                pillars[g].enabled = on;
                pillars[g].transform.GetChild(0).gameObject.SetActive(on);
                float pulse = game.State == GameState.Wave ? 0.22f + 0.12f * Mathf.Sin(Time.time * 4f + g) : 0.12f;
                if (on) pillars[g].sharedMaterial.SetColor("_TintColor", game.State == GameState.Wave ? new Color(1f, 0.1f, 0.05f, pulse) : new Color(1f, 0.55f, 0.1f, pulse));
                pillarLights[g].intensity = on ? (game.State == GameState.Wave ? 2.5f + Mathf.Sin(Time.time * 4f) : 1f) : 0f;
                pillarLights[g].color = game.State == GameState.Wave ? new Color(1f, 0.12f, 0.08f) : new Color(1f, 0.55f, 0.12f);
            }



            // a random neon sign sputters sparks
            nextSpark -= dt;
            if (nextSpark <= 0f && signs.Count > 0 && sparks != null)
            {
                nextSpark = Random.Range(1.5f, 4f);
                var s = signs[Random.Range(0, signs.Count)];
                var ep = new ParticleSystem.EmitParams();
                for (int i = 0; i < 14; i++)
                {
                    ep.position = s.position + Vector3.down * Random.Range(0f, 2f) + Random.insideUnitSphere * 0.4f;
                    ep.velocity = Random.insideUnitSphere * 2.5f + Vector3.down * 1.5f;
                    ep.startLifetime = Random.Range(0.6f, 1.4f);
                    ep.startSize = Random.Range(0.04f, 0.09f);
                    ep.startColor = new Color(1f, 0.8f, 0.4f);
                    sparks.Emit(ep, 1);
                }
                NOAudio.Instance.PlayAt(NOSynth.Zap(), s.position, 0.35f, Random.Range(0.8f, 1.3f), 1f, 25f);
            }
        }

        // ------------------------------------------------------------------ visuals

        void BuildMist()
        {
            var go = new GameObject("Ground Mist");
            go.transform.position = new Vector3(0f, 0.6f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 18f;
            main.startSpeed = 0.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startColor = new Color(0.45f, 0.5f, 0.65f, 0.06f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.rateOverTime = 8f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(76f, 0.5f, 76f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = NOMaterials.SmokeInstance(new Color(0.5f, 0.5f, 0.55f, 0.5f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingFudge = 10f;
            ps.Simulate(18f);
            ps.Play();
        }

        void BuildSparks()
        {
            var go = new GameObject("Sign Sparks");
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop();
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var em = sparks.emission;
            em.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = NOMaterials.AdditiveInstance(new Color(1f, 0.8f, 0.4f, 1f));
            mat.mainTexture = NOFx.SoftDot;
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            sparks.Play();
        }
    }
}
