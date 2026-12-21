using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Cached runtime materials cloned from templates that the setup step stores in NOConfig,
    // so the needed Standard shader variants (emission, fade) survive player builds.
    public static class NOMaterials
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        static Material Template(Material t, string fallbackShader)
        {
            if (t != null) return t;
            var shader = Shader.Find(fallbackShader);
            return new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
        }

        public static Material Lit(Color color, float metallic = 0.6f, float smoothness = 0.55f)
        {
            string key = $"lit{color}{metallic}{smoothness}";
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Template(NOConfig.Instance.litTemplate, "Standard"));
            m.color = color;
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smoothness);
            m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            Cache[key] = m;
            return m;
        }

        public static Material Emissive(Color color, float intensity)
        {
            string key = $"emi{color}{intensity}";
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Template(NOConfig.Instance.emissiveTemplate, "Standard"));
            m.color = color * 0.3f;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.enableInstancing = true;
            Cache[key] = m;
            return m;
        }

        public static Material Additive(Color color)
        {
            string key = $"add{color}";
            if (Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Template(NOConfig.Instance.additiveTemplate, "Legacy Shaders/Particles/Additive"));
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            m.color = color;
            Cache[key] = m;
            return m;
        }

        // Unique instance (caller animates alpha)
        public static Material FadeInstance(Color color)
        {
            var m = new Material(Template(NOConfig.Instance.fadeTemplate, "Standard"));
            m.color = color;
            return m;
        }

        public static Material SmokeInstance(Color color)
        {
            var m = new Material(Template(NOConfig.Instance.particleAlphaTemplate, "Legacy Shaders/Particles/Alpha Blended"));
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            m.mainTexture = NOFx.SoftDot;
            return m;
        }

        public static Material AdditiveInstance(Color color)
        {
            var m = new Material(Template(NOConfig.Instance.additiveTemplate, "Legacy Shaders/Particles/Additive"));
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            return m;
        }

        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            return go;
        }

        public static Transform Ring(Transform parent, Vector3 localPos, float radius, float thickness, Material mat, int segments = 16, float fill = 0.6f)
        {
            // one curved mesh (dashed arcs, or a solid band when fill ~1) instead of a ring of cubes
            var root = new GameObject("Ring").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            var go = new GameObject("Ring Mesh");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = RingMesh(radius, thickness, segments, fill);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return root;
        }

        static readonly Dictionary<string, Mesh> ringMeshes = new Dictionary<string, Mesh>();

        // dashed ring of curved, bevel-less box arcs (top, outer, inner faces) - smooth at any radius
        public static Mesh RingMesh(float radius, float thickness, int segments, float fill)
        {
            string key = $"{radius:F3}|{thickness:F3}|{segments}|{fill:F2}";
            if (ringMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            if (fill > 0.97f) { fill = 1f; }
            int steps = Mathf.Max(2, Mathf.CeilToInt(64f / segments * fill));
            float rIn = radius - thickness * 0.5f, rOut = radius + thickness * 0.5f, h = thickness * 0.5f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            void Strip(System.Func<float, Vector3> a, System.Func<float, Vector3> b, System.Func<float, Vector3> nrm, float a0, float a1)
            {
                int start = v.Count;
                for (int s = 0; s <= steps; s++)
                {
                    float ang = Mathf.Lerp(a0, a1, s / (float)steps);
                    v.Add(a(ang)); v.Add(b(ang));
                    n.Add(nrm(ang)); n.Add(nrm(ang));
                    uv.Add(new Vector2(s / (float)steps, 0f)); uv.Add(new Vector2(s / (float)steps, 1f));
                }
                for (int s = 0; s < steps; s++)
                {
                    int i0 = start + s * 2;
                    tri.Add(i0); tri.Add(i0 + 1); tri.Add(i0 + 2);
                    tri.Add(i0 + 1); tri.Add(i0 + 3); tri.Add(i0 + 2);
                }
            }
            Vector3 P(float r, float ang, float y) => new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
            float span = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float mid = (i + 0.5f) * span, half = span * fill * 0.5f;
                float a0 = mid - half, a1 = mid + half;
                Strip(ang => P(rOut, ang, h), ang => P(rIn, ang, h), ang => Vector3.up, a0, a1);                       // top
                Strip(ang => P(rOut, ang, -h), ang => P(rOut, ang, h), ang => P(1f, ang, 0f), a0, a1);                 // outer wall
                Strip(ang => P(rIn, ang, h), ang => P(rIn, ang, -h), ang => -P(1f, ang, 0f), a0, a1);                  // inner wall
                Strip(ang => P(rIn, ang, -h), ang => P(rOut, ang, -h), ang => Vector3.down, a0, a1);                   // bottom
            }
            // winding: make every face point along its normal
            for (int t = 0; t < tri.Count; t += 3)
            {
                Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n[tri[t]]) < 0f) { int k = tri[t + 1]; tri[t + 1] = tri[t + 2]; tri[t + 2] = k; }
            }
            mesh = new Mesh { name = "Ring " + key };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            ringMeshes[key] = mesh;
            return mesh;
        }

        static readonly Dictionary<string, Mesh> latheMeshes = new Dictionary<string, Mesh>();

        // solid of revolution from a (radius, height) profile, bottom to top; each profile segment is a hard-edged band
        public static Mesh Lathe(string key, Vector2[] profile, int segments = 28)
        {
            if (latheMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int p = 0; p < profile.Length - 1; p++)
            {
                Vector2 a = profile[p], b = profile[p + 1];
                Vector2 d = b - a;
                if (d.sqrMagnitude < 1e-8f) continue;
                Vector2 pn = new Vector2(d.y, -d.x).normalized;   // outward for a profile that climbs on the right
                int start = v.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float ang = s / (float)segments * Mathf.PI * 2f;
                    float c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    v.Add(new Vector3(a.x * c, a.y, a.x * sn)); v.Add(new Vector3(b.x * c, b.y, b.x * sn));
                    var nn = new Vector3(pn.x * c, pn.y, pn.x * sn);
                    n.Add(nn); n.Add(nn);
                    uv.Add(new Vector2(s / (float)segments, a.y)); uv.Add(new Vector2(s / (float)segments, b.y));
                }
                for (int s = 0; s < segments; s++)
                {
                    int i0 = start + s * 2;
                    tri.Add(i0); tri.Add(i0 + 1); tri.Add(i0 + 2);
                    tri.Add(i0 + 1); tri.Add(i0 + 3); tri.Add(i0 + 2);
                }
            }
            for (int t = 0; t < tri.Count; t += 3)
            {
                Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n[tri[t]]) < 0f) { int k = tri[t + 1]; tri[t + 1] = tri[t + 2]; tri[t + 2] = k; }
            }
            mesh = new Mesh { name = "Lathe " + key };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            latheMeshes[key] = mesh;
            return mesh;
        }

        static Mesh pillow;

        // soft rounded block (superellipsoid), unit sized - gloves, sleeves, anything that must not read as a cube
        public static Mesh Pillow
        {
            get
            {
                if (pillow != null) return pillow;
                const int lon = 14, lat = 8;
                float Sp(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                for (int i = 0; i <= lat; i++)
                {
                    float u = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)lat);
                    for (int j = 0; j <= lon; j++)
                    {
                        float w = Mathf.Lerp(-Mathf.PI, Mathf.PI, j / (float)lon);
                        float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                        v.Add(new Vector3(Sp(cu, 0.45f) * Sp(Mathf.Cos(w), 0.35f), Sp(su, 0.45f), Sp(cu, 0.45f) * Sp(Mathf.Sin(w), 0.35f)) * 0.5f);
                        uv.Add(new Vector2(j / (float)lon, i / (float)lat));
                    }
                }
                for (int i = 0; i < lat; i++)
                    for (int j = 0; j < lon; j++)
                    {
                        int a = i * (lon + 1) + j, b = a + lon + 1;
                        tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
                pillow = new Mesh { name = "Pillow" };
                pillow.SetVertices(v); pillow.SetUVs(0, uv); pillow.SetTriangles(tri, 0);
                pillow.RecalculateNormals();
                int mid = (lat / 2) * (lon + 1);
                if (Vector3.Dot(pillow.normals[mid], v[mid]) < 0f) { tri.Reverse(); pillow.SetTriangles(tri, 0); pillow.RecalculateNormals(); }
                pillow.RecalculateBounds();
                return pillow;
            }
        }

        public static GameObject RoundPart(Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = Part(PrimitiveType.Cube, parent, pos, scale, mat, euler);
            go.GetComponent<MeshFilter>().sharedMesh = Pillow;
            return go;
        }

        public static GameObject MeshPart(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static readonly Dictionary<Color, Material> groundGlow = new Dictionary<Color, Material>();
        static Mesh discMesh;

        // soft additive pool of light on the ground (aura fields, burning ground, telegraph fills): bright rim, faint centre
        public static Material GroundGlow(Color color)
        {
            if (groundGlow.TryGetValue(color, out var m) && m != null) return m;
            m = new Material(Template(NOConfig.Instance.additiveTemplate, "Legacy Shaders/Particles/Additive")) { name = "Ground Glow" };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            m.mainTexture = NOFx.DiscTex;
            groundGlow[color] = m;
            return m;
        }

        public static GameObject GroundDisc(Transform parent, Vector3 localPos, float radius, Material mat)
        {
            if (discMesh == null)
            {
                discMesh = new Mesh { name = "Ground Disc" };
                discMesh.SetVertices(new List<Vector3> { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) });
                discMesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
                discMesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
                discMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                discMesh.RecalculateBounds();
            }
            var go = new GameObject("Ground Disc");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(radius, 1f, radius);
            go.AddComponent<MeshFilter>().sharedMesh = discMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.layer = NOLayers.IgnoreRaycast;
            return go;
        }

        public static readonly Color Gunmetal = new Color(0.09f, 0.1f, 0.12f);
        public static readonly Color DarkSteel = new Color(0.16f, 0.17f, 0.19f);
        public static readonly Color Brass = new Color(0.72f, 0.48f, 0.2f);
        public static readonly Color Copper = new Color(0.6f, 0.3f, 0.16f);
        public static readonly Color Cyan = new Color(0.1f, 0.9f, 1f);
        public static readonly Color Magenta = new Color(1f, 0.15f, 0.75f);
        public static readonly Color Amber = new Color(1f, 0.6f, 0.12f);
        public static readonly Color Red = new Color(1f, 0.1f, 0.08f);
    }

    public static class NOViewmodels
    {
        // Instantiates an imported gun model, retints it and fits it to `length` metres along +Z.
        // Kit guns (Quaternius sci-fi set) carry "Muzzle"/"Sight" markers and Black/Grey/White/Main materials:
        // they are turned muzzle-forward, get ceramic/gunmetal panels and a neon accent in the class colour.
        public static GameObject FromModel(Transform parent, GameObject model, float length, Color accent, Color accent2, out Transform muzzle, out float sightHeight)
        {
            muzzle = null;
            sightHeight = 0.08f;
            if (model == null) return null;
            var root = new GameObject(model.name + " Viewmodel").transform;
            root.SetParent(parent, false);
            var inst = Object.Instantiate(model, root);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            Transform muzzleMark = null, sightMark = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Muzzle") muzzleMark = t;
                else if (t.name == "Sight") sightMark = t;
            }
            bool kit = muzzleMark != null;
            var tmpl = NOConfig.Instance.weaponRetint;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (kit) mats[i] = KitGunMaterial(mats[i] != null ? mats[i].name : "", accent);
                    else if (tmpl != null)
                    {
                        var m = new Material(tmpl);
                        if (mats[i] != null && mats[i].mainTexture != null) m.mainTexture = mats[i].mainTexture;
                        m.SetColor("_Accent", accent);
                        m.SetColor("_Accent2", accent2);
                        mats[i] = m;
                    }
                }
                r.sharedMaterials = mats;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var b = LocalBounds(root, inst);
            if (kit)
            {
                // whatever axes the FBX exporter produced: muzzle marker -> +Z, sight marker -> +Y
                Vector3 f = Snap(root.InverseTransformPoint(muzzleMark.position) - b.center);
                Vector3 u = sightMark != null ? Snap(root.InverseTransformPoint(sightMark.position) - b.center) : Vector3.up;
                if (Mathf.Abs(Vector3.Dot(f, u)) > 0.5f) u = Mathf.Abs(f.y) > 0.5f ? Vector3.forward : Vector3.up;
                inst.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f, u));
                b = LocalBounds(root, inst);
            }
            float scale = length / Mathf.Max(0.001f, b.size.z);
            inst.transform.localScale = Vector3.one * scale;
            // grip roughly one third from the back, centred horizontally, top of receiver at y=0
            inst.transform.localPosition = new Vector3(-b.center.x * scale, -b.max.y * scale + b.size.y * scale * 0.35f, -(b.min.z * scale) - length * 0.38f);
            sightHeight = b.size.y * scale * 0.35f;
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, sightHeight - b.size.y * scale * 0.3f, length * 0.62f + 0.01f);
            if (kit)
            {
                muzzle.localPosition = root.InverseTransformPoint(muzzleMark.position) + Vector3.forward * 0.01f;
                if (sightMark != null) sightHeight = root.InverseTransformPoint(sightMark.position).y + 0.012f;
            }
            NoShadows(root.gameObject);
            return root.gameObject;
        }

        static Vector3 Snap(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
            if (a.y >= a.z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        public static Bounds LocalBounds(Transform root, GameObject inst)
        {
            var b = new Bounds();
            bool first = true;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var lp = m.MultiplyPoint3x4(corner);
                    if (first) { b = new Bounds(lp, Vector3.zero); first = false; }
                    else b.Encapsulate(lp);
                }
            }
            return b;
        }

        static readonly System.Collections.Generic.Dictionary<string, Material> kitMats = new System.Collections.Generic.Dictionary<string, Material>();

        // Quaternius sci-fi palette -> NightOwl key art: white = blued gunmetal body, grey = worn brass fittings,
        // black = near-black grips/barrel, orange = class neon (a pale grey body read as an untextured placeholder)
        static Material KitGunMaterial(string name, Color accent)
        {
            string key = name + "|" + ColorUtility.ToHtmlStringRGB(accent);
            if (kitMats.TryGetValue(key, out var m)) return m;
            if (name.StartsWith("Main")) m = new Material(NOMaterials.Emissive(accent, 1.8f)) { name = "KitMain" };
            else if (name.StartsWith("White")) m = NOMaterials.Lit(new Color(0.2f, 0.21f, 0.27f), 0.6f, 0.68f);
            else if (name.StartsWith("Grey")) m = NOMaterials.Lit(new Color(0.66f, 0.45f, 0.2f), 0.9f, 0.62f);
            else m = NOMaterials.Lit(new Color(0.04f, 0.04f, 0.05f), 0.7f, 0.45f);
            kitMats[key] = m;
            return m;
        }

        // The magazine mesh of a kit gun (animated during reloads); null for mag-less guns.
        public static Transform FindMagazine(GameObject viewmodel)
        {
            foreach (var t in viewmodel.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Magazine")) return t;
            return null;
        }

        // Gloved hands that hold the gun: right hand on the grip, left hand under the handguard.
        // Forearms are stretched every frame toward fixed shoulder points (NOWeaponController.UpdateArms).
        public static Transform GunHand(Transform gun, int side, Vector3 localPos, out Transform forearm)
        {
            var hand = new GameObject(side < 0 ? "Left Hand" : "Right Hand").transform;
            hand.SetParent(gun, false);
            hand.localPosition = localPos;
            var glove = NOMaterials.Lit(new Color(0.12f, 0.13f, 0.16f), 0.55f, 0.5f);
            var knuckle = NOMaterials.Lit(new Color(0.3f, 0.31f, 0.35f), 0.85f, 0.6f);
            var neon = NOMaterials.Emissive(side < 0 ? NOMaterials.Magenta : NOMaterials.Cyan, 3.5f);
            var sleeve = NOMaterials.Lit(new Color(0.16f, 0.17f, 0.22f), 0.2f, 0.4f);
            if (side > 0)
            {
                // fist wrapped around the pistol grip
                NOMaterials.RoundPart(hand, new Vector3(0.006f, 0f, 0f), new Vector3(0.05f, 0.075f, 0.06f), glove);
                NOMaterials.RoundPart(hand, new Vector3(-0.022f, 0.004f, 0.024f), new Vector3(0.018f, 0.07f, 0.022f), knuckle);
                NOMaterials.Part(PrimitiveType.Cube, hand, new Vector3(0.03f, -0.005f, -0.005f), new Vector3(0.008f, 0.05f, 0.03f), neon);
            }
            else
            {
                // palm cupping the handguard from below
                NOMaterials.RoundPart(hand, new Vector3(0f, 0f, 0f), new Vector3(0.062f, 0.034f, 0.085f), glove);
                NOMaterials.RoundPart(hand, new Vector3(0.03f, 0.022f, 0.01f), new Vector3(0.014f, 0.04f, 0.07f), knuckle);
                NOMaterials.Part(PrimitiveType.Cube, hand, new Vector3(-0.034f, 0.01f, 0f), new Vector3(0.008f, 0.03f, 0.05f), neon);
            }
            // forearm: pivot at the wrist, unit-length box along +Z scaled to the shoulder distance
            forearm = new GameObject("Forearm").transform;
            forearm.SetParent(gun, false);
            NOMaterials.RoundPart(forearm, new Vector3(0f, 0f, 0.5f), new Vector3(0.095f, 0.085f, 1f), sleeve);
            NOMaterials.RoundPart(forearm, new Vector3(0f, 0f, 0.05f), new Vector3(0.1f, 0.095f, 0.07f), knuckle);
            NoShadows(hand.gameObject);
            NoShadows(forearm.gameObject);
            return hand;
        }

        static void NoShadows(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = NOLayers.IgnoreRaycast;
        }

        // chunky voxel cyber-arms for the bare-hands stance
        public static GameObject BuildHands(Transform parent, out Transform left, out Transform right)
        {
            var root = new GameObject("Hands").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(-0.17f, -0.05f, 0.14f);
            root.localScale = Vector3.one * 0.8f;
            left = Arm(root, -1);
            right = Arm(root, 1);
            NoShadows(root.gameObject);
            return root.gameObject;
        }

        static Transform Arm(Transform root, int side)
        {
            var fist = new GameObject(side < 0 ? "Left Fist" : "Right Fist").transform;
            fist.SetParent(root, false);
            var sleeve = NOMaterials.Lit(new Color(0.08f, 0.09f, 0.12f), 0.3f, 0.4f);
            var glove = NOMaterials.Lit(new Color(0.18f, 0.19f, 0.22f), 0.7f, 0.6f);
            var plate = NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.6f);
            var knuckle = NOMaterials.Lit(new Color(0.42f, 0.43f, 0.48f), 0.7f, 0.6f);
            // dimmer accent: the old x4 knuckle bar faced the camera and bloomed into a glowing slab on each fist
            var neon = NOMaterials.Emissive(side < 0 ? NOMaterials.Magenta : NOMaterials.Cyan, 2.2f);
            NOMaterials.RoundPart(fist, new Vector3(0f, -0.035f, -0.2f), new Vector3(0.085f, 0.085f, 0.3f), sleeve, new Vector3(-8f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, fist, new Vector3(0f, -0.022f, -0.08f), new Vector3(0.094f, 0.066f, 0.022f), plate);
            NOMaterials.Part(PrimitiveType.Cube, fist, new Vector3(0.046f * side, -0.03f, -0.22f), new Vector3(0.006f, 0.02f, 0.2f), neon, new Vector3(-8f, 0f, 0f));
            NOMaterials.RoundPart(fist, Vector3.zero, new Vector3(0.1f, 0.09f, 0.1f), glove);
            // four knuckles and curled fingers with dark gaps, so the fist still reads as a hand at the 360p pixel target
            for (int k = 0; k < 4; k++)
            {
                float x = -0.0375f + k * 0.025f;
                NOMaterials.RoundPart(fist, new Vector3(x, 0.032f, 0.046f), new Vector3(0.021f, 0.034f, 0.034f), knuckle);
                NOMaterials.RoundPart(fist, new Vector3(x, -0.014f, 0.058f), new Vector3(0.021f, 0.036f, 0.026f), glove);
            }
            NOMaterials.Part(PrimitiveType.Cube, fist, new Vector3(0.022f * side, 0.046f, -0.02f), new Vector3(0.022f, 0.006f, 0.022f), neon);
            NOMaterials.RoundPart(fist, new Vector3(-0.048f * side, -0.01f, 0.02f), new Vector3(0.025f, 0.05f, 0.06f), glove);
            return fist;
        }

        public static GameObject BuildKatana(Transform parent, out Transform tip)
        {
            var root = new GameObject("Katana Viewmodel").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0.03f, 0.03f, 0.02f);
            root.localScale = Vector3.one * 0.62f;
            // matte lacquer (no metal: the reflection probe tinted polished parts green)
            var wrap = NOMaterials.Lit(new Color(0.03f, 0.02f, 0.025f), 0f, 0.2f);
            var brass = NOMaterials.Lit(new Color(0.35f, 0.04f, 0.06f), 0.1f, 0.45f);
            var steel = NOMaterials.Lit(new Color(0.72f, 0.76f, 0.82f), 0.95f, 0.9f);
            var edge = NOMaterials.Emissive(new Color(1f, 0.15f, 0.2f), 4f);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0f), new Vector3(0.03f, 0.032f, 0.22f), wrap);
            for (int i = 0; i < 4; i++) NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.08f + i * 0.05f), new Vector3(0.034f, 0.036f, 0.012f), brass);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.12f), new Vector3(0.08f, 0.014f, 0.06f), brass);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.004f, 0.52f), new Vector3(0.009f, 0.036f, 0.76f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.016f, 0.52f), new Vector3(0.011f, 0.006f, 0.74f), edge);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.0f, 0.92f), new Vector3(0.009f, 0.02f, 0.06f), steel, new Vector3(-25f, 0f, 0f));
            tip = new GameObject("Tip").transform;
            tip.SetParent(root, false);
            tip.localPosition = new Vector3(0f, 0f, 0.95f);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = NOLayers.IgnoreRaycast;
            }
            return root.gameObject;
        }

        public static GameObject BuildRifle(Transform parent, out Transform muzzle)
        {
            var root = new GameObject("VX-9 Rifle").transform;
            root.SetParent(parent, false);
            var metal = NOMaterials.Lit(NOMaterials.Gunmetal, 0.7f, 0.6f);
            var steel = NOMaterials.Lit(NOMaterials.DarkSteel, 0.8f, 0.7f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.9f, 0.65f);
            var cyan = NOMaterials.Emissive(NOMaterials.Cyan, 4f);
            var glass = NOMaterials.Emissive(new Color(0.2f, 1f, 0.9f), 1.6f);

            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, 0f), new Vector3(0.062f, 0.085f, 0.3f), metal);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.048f, 0.02f), new Vector3(0.05f, 0.012f, 0.26f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.005f, 0.23f), new Vector3(0.056f, 0.06f, 0.18f), steel);
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.005f, 0.37f), new Vector3(0.022f, 0.08f, 0.022f), metal, new Vector3(90f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.005f, 0.44f), new Vector3(0.032f, 0.018f, 0.032f), brass, new Vector3(90f, 0f, 0f));
            // side coil pipe (steam-punk accent)
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0.036f, 0.02f, 0.18f), new Vector3(0.014f, 0.12f, 0.014f), brass, new Vector3(90f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.005f, 0.16f + i * 0.045f), new Vector3(0.066f, 0.006f, 0.066f), brass, new Vector3(90f, 0f, 0f));
            // neon strips
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.0315f, -0.012f, 0.0f), new Vector3(0.003f, 0.008f, 0.22f), cyan);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(-0.0315f, -0.012f, 0.0f), new Vector3(0.003f, 0.008f, 0.22f), cyan);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.029f, 0.02f, 0.23f), new Vector3(0.003f, 0.006f, 0.14f), cyan);
            // stock
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.012f, -0.2f), new Vector3(0.045f, 0.07f, 0.14f), metal);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.025f, -0.275f), new Vector3(0.05f, 0.1f, 0.03f), steel);
            // grip & mag
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.075f, -0.07f), new Vector3(0.036f, 0.09f, 0.042f), metal, new Vector3(-18f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.085f, 0.07f), new Vector3(0.038f, 0.11f, 0.058f), steel, new Vector3(12f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.07f, 0.07f), new Vector3(0.04f, 0.006f, 0.05f), cyan, new Vector3(12f, 0f, 0f));
            // holo sight
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.066f, 0.0f), new Vector3(0.04f, 0.024f, 0.07f), steel);
            NOMaterials.Part(PrimitiveType.Quad, root, new Vector3(0f, 0.09f, 0.02f), new Vector3(0.034f, 0.026f, 1f), NOMaterials.Additive(new Color(0.05f, 0.25f, 0.25f, 0.4f)));
            NOMaterials.Part(PrimitiveType.Sphere, root, new Vector3(0f, 0.09f, 0.021f), new Vector3(0.0018f, 0.0018f, 0.0005f), NOMaterials.Emissive(new Color(1f, 0.1f, 0.1f), 12f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.019f, 0.09f, 0.02f), new Vector3(0.004f, 0.03f, 0.006f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(-0.019f, 0.09f, 0.02f), new Vector3(0.004f, 0.03f, 0.006f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.101f, 0.02f), new Vector3(0.04f, 0.004f, 0.012f), steel);

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 0.005f, 0.47f);
            NoShadows(root.gameObject);
            return root.gameObject;
        }

        public static GameObject BuildShotgun(Transform parent, out Transform muzzle)
        {
            var root = new GameObject("BRASS-12").transform;
            root.SetParent(parent, false);
            var metal = NOMaterials.Lit(NOMaterials.Gunmetal, 0.7f, 0.55f);
            var brass = NOMaterials.Lit(NOMaterials.Brass, 0.95f, 0.7f);
            var copper = NOMaterials.Lit(NOMaterials.Copper, 0.9f, 0.5f);
            var amber = NOMaterials.Emissive(NOMaterials.Amber, 4f);

            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.02f), new Vector3(0.075f, 0.095f, 0.24f), metal);
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0.018f, 0.018f, 0.25f), new Vector3(0.034f, 0.16f, 0.034f), brass, new Vector3(90f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(-0.018f, 0.018f, 0.25f), new Vector3(0.034f, 0.16f, 0.034f), brass, new Vector3(90f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.022f, 0.2f), new Vector3(0.05f, 0.1f, 0.05f), copper, new Vector3(90f, 0f, 0f));
            for (int i = 0; i < 4; i++)
                NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.022f, 0.13f + i * 0.04f), new Vector3(0.056f, 0.008f, 0.056f), metal, new Vector3(90f, 0f, 0f));
            // pressure gauge
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0.042f, 0.03f, -0.02f), new Vector3(0.05f, 0.008f, 0.05f), brass, new Vector3(0f, 0f, 90f));
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0.047f, 0.03f, -0.02f), new Vector3(0.038f, 0.002f, 0.038f), amber, new Vector3(0f, 0f, 90f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.02f, -0.19f), new Vector3(0.05f, 0.075f, 0.13f), copper);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.08f, -0.08f), new Vector3(0.038f, 0.09f, 0.045f), metal, new Vector3(-18f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.05f, 0.1f), new Vector3(0.006f, 0.01f, 0.2f), amber);

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 0.018f, 0.42f);
            NoShadows(root.gameObject);
            return root.gameObject;
        }

        public static GameObject BuildRailgun(Transform parent, out Transform muzzle)
        {
            var root = new GameObject("Arc Lance").transform;
            root.SetParent(parent, false);
            var metal = NOMaterials.Lit(NOMaterials.Gunmetal, 0.8f, 0.7f);
            var steel = NOMaterials.Lit(NOMaterials.DarkSteel, 0.8f, 0.75f);
            var magenta = NOMaterials.Emissive(NOMaterials.Magenta, 5f);
            var cyan = NOMaterials.Emissive(NOMaterials.Cyan, 3f);

            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.04f), new Vector3(0.07f, 0.09f, 0.3f), metal);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.022f, 0.01f, 0.28f), new Vector3(0.014f, 0.03f, 0.36f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(-0.022f, 0.01f, 0.28f), new Vector3(0.014f, 0.03f, 0.36f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.01f, 0.28f), new Vector3(0.006f, 0.008f, 0.34f), magenta);
            for (int i = 0; i < 4; i++)
                NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.01f, 0.16f + i * 0.08f), new Vector3(0.075f, 0.007f, 0.075f), magenta, new Vector3(90f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.02f, -0.24f), new Vector3(0.05f, 0.08f, 0.14f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.08f, -0.1f), new Vector3(0.036f, 0.09f, 0.042f), metal, new Vector3(-18f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.075f, 0.04f), new Vector3(0.05f, 0.07f, 0.08f), steel);
            NOMaterials.Part(PrimitiveType.Cube, root, new Vector3(0.036f, -0.075f, 0.04f), new Vector3(0.003f, 0.05f, 0.06f), cyan);
            // scope
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.075f, 0.0f), new Vector3(0.036f, 0.08f, 0.036f), steel, new Vector3(90f, 0f, 0f));
            NOMaterials.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.075f, 0.081f), new Vector3(0.03f, 0.002f, 0.03f), magenta, new Vector3(90f, 0f, 0f));

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 0.01f, 0.47f);
            NoShadows(root.gameObject);
            return root.gameObject;
        }
    }
}
