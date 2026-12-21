using System.Collections.Generic;
using System.Linq;
using NightOwl;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Kenney Space Kit (CC0) vehicles and machines placed by the city builders in place of box-built props.
// The kit ships flat-coloured materials named metal / metalRed / metalDark / dark / _defaultMat;
// they are remapped to the NightOwl night palette (paint body, neon accent, gunmetal, glass).
public static partial class NightOwlArenaBuilder
{
    const string SpaceKitDir = "Assets/ThirdParty/Kenney/SpaceKit";
    static readonly Dictionary<string, GameObject> spaceKitCache = new Dictionary<string, GameObject>();

    static readonly Dictionary<string, (int n, float area)> primCensus = new Dictionary<string, (int, float)>();

    // build-time tally of box/cylinder primitives (most of them are merged later, so the scene can't tell)
    static void CountPrim(string name, Vector3 size)
    {
        primCensus.TryGetValue(name, out var r);
        primCensus[name] = (r.n + 1, r.area + 2f * (Mathf.Abs(size.x * size.y) + Mathf.Abs(size.y * size.z) + Mathf.Abs(size.x * size.z)));
    }

    static void LogPrimCensus()
    {
        var sb = new System.Text.StringBuilder("[NightOwl] build primitive census (by area)\n");
        foreach (var kv in primCensus.OrderByDescending(k => k.Value.area).Take(80))
            sb.AppendLine($"  {kv.Value.area,9:F0} m2 x{kv.Value.n,-5} {kv.Key}");
        Debug.Log(sb.ToString());
        primCensus.Clear();
    }

    static GameObject SpaceKitModel(string name)
    {
        if (spaceKitCache.TryGetValue(name, out var go) && go != null) return go;
        go = AssetDatabase.LoadAssetAtPath<GameObject>($"{SpaceKitDir}/{name}.fbx");
        if (go == null) Debug.LogWarning("[NightOwl] Missing Kenney model " + name);
        spaceKitCache[name] = go;
        return go;
    }

    static Material kGunmetal, kGlass;

    static Material KenneyRemap(string src, Material paint, Material accent, Material glass)
    {
        if (kGunmetal == null) kGunmetal = Lit("Kenney_Gunmetal", new Color(0.13f, 0.14f, 0.17f), 0.85f, 0.55f);
        if (kGlass == null) kGlass = Neon("Kenney_Glass", new Color(0.25f, 0.55f, 0.75f), 0.9f);
        if (src.StartsWith("metalRed")) return accent;
        if (src.StartsWith("metalDark")) return kGunmetal;
        if (src.StartsWith("metal")) return paint;
        if (src.StartsWith("dark")) return mDarkMetal;
        return glass != null ? glass : kGlass;
    }

    static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
    const string QProps = "Assets/ThirdParty/Quaternius/Props/";

    // Any model asset by path (Quaternius props, Kenney kits), uniformly scaled so its largest dimension is maxDim,
    // standing on groundPos. Optional material remap and a box collider fitted to the model (for cover).
    static GameObject PlaceModel(string path, Transform parent, Vector3 groundPos, Quaternion rot, float maxDim, bool collider, System.Func<Material, Material> remap = null)
    {
        if (!modelCache.TryGetValue(path, out var prefab))
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) Debug.LogWarning("[NightOwl] Missing model " + path);
            modelCache[path] = prefab;
        }
        if (prefab == null) return null;
        var holder = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path)).transform;
        holder.SetParent(parent, false);
        holder.position = groundPos;
        holder.rotation = rot;
        var go = Object.Instantiate(prefab, holder);   // plain copy: the detail merge strips its renderers later
        go.name = prefab.name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return holder.gameObject;
        Bounds Local()
        {
            var b = new Bounds(holder.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
            foreach (var r in rs)
            {
                var rb = r.bounds;
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(holder.InverseTransformPoint(new Vector3((i & 1) == 0 ? rb.min.x : rb.max.x, (i & 2) == 0 ? rb.min.y : rb.max.y, (i & 4) == 0 ? rb.min.z : rb.max.z)));
            }
            return b;
        }
        var lb = Local();
        float max = Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z));
        go.transform.localScale = Vector3.one * (max > 1e-4f ? maxDim / max : 1f);
        lb = Local();
        go.transform.localPosition = new Vector3(-lb.center.x, -lb.min.y, -lb.center.z);
        if (remap != null)
            foreach (var r in rs)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = remap(mats[i]);
                r.sharedMaterials = mats;
            }
        if (collider)
        {
            lb = Local();
            var bc = holder.gameObject.AddComponent<BoxCollider>();
            bc.center = lb.center;
            bc.size = lb.size;
        }
        return holder.gameObject;
    }

    // drop-in for Box(...) on concrete barriers: same footprint/collider, the cube-modelled barrier (Tools/models/barrier.py,
    // long axis = model Z) stretched to the box (long axis = larger of x/z)
    static GameObject Jersey(Transform parent, string name, Vector3 center, Vector3 size, Material mat, Vector3 euler = default)
    {
        var go = Box(parent, name, center, size, mat, true, false, euler);
        bool alongX = size.x > size.z;
        var vis = PropModel("barrier_gen.bbmodel", go.transform.parent, center - Vector3.up * size.y * 0.5f, Quaternion.Euler(euler) * (alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity));
        var b = vis.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        vis.localScale = alongX ? new Vector3(size.z / b.x, size.y / b.y, size.x / b.z) : new Vector3(size.x / b.x, size.y / b.y, size.z / b.z);
        go.GetComponent<Renderer>().enabled = false;
        return go;
    }

    static Mesh pillowMesh;

    // soft rounded block (superellipsoid), unit sized: sandbags, cushions, bags - anything that should not read as a cube
    static Mesh PillowMesh()
    {
        if (pillowMesh != null) return pillowMesh;
        const string path = "Assets/Art/Generated/Pillow.asset";
        pillowMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (pillowMesh != null) return pillowMesh;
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
                v.Add(new Vector3(Sp(cu, 0.45f) * Sp(Mathf.Cos(w), 0.3f), Sp(su, 0.6f), Sp(cu, 0.45f) * Sp(Mathf.Sin(w), 0.3f)) * 0.5f);
                uv.Add(new Vector2(j / (float)lon, i / (float)lat));
            }
        }
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * (lon + 1) + j, b = a + lon + 1;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        pillowMesh = new Mesh { name = "Pillow" };
        pillowMesh.SetVertices(v); pillowMesh.SetUVs(0, uv); pillowMesh.SetTriangles(tri, 0);
        pillowMesh.RecalculateNormals();
        // outward winding check against the centre
        var n = pillowMesh.normals;
        if (Vector3.Dot(n[(lat / 2) * (lon + 1)], v[(lat / 2) * (lon + 1)]) < 0f) { tri.Reverse(); pillowMesh.SetTriangles(tri, 0); pillowMesh.RecalculateNormals(); }
        pillowMesh.RecalculateBounds();
        pillowMesh.RecalculateTangents();
        if (!AssetDatabase.IsValidFolder("Assets/Art/Generated")) AssetDatabase.CreateFolder("Assets/Art", "Generated");
        AssetDatabase.CreateAsset(pillowMesh, path);
        return pillowMesh;
    }

    static GameObject Pillow(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider, Vector3 euler = default)
    {
        var go = Box(parent, name, center, size, mat, collider, false, euler);
        go.GetComponent<MeshFilter>().sharedMesh = PillowMesh();
        return go;
    }

    static Mesh leafMesh;

    // palm frond: a folded blade along +Z that arches up then droops, tapering to a point (double-sided), unit length
    static Mesh LeafMesh()
    {
        if (leafMesh != null) return leafMesh;
        const string path = "Assets/Art/Generated/PalmFrond.asset";
        leafMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (leafMesh != null && leafMesh.vertexCount == 66) return leafMesh;
        if (leafMesh != null) AssetDatabase.DeleteAsset(path);
        const int seg = 10;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg;
            float y = 0.25f * t - 0.75f * t * t;            // rises a little, then droops
            float w = 0.16f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, t)) + 0.01f;
            float fold = w * 0.35f;                          // V-shaped midrib
            v.Add(new Vector3(-w, y + fold, t)); v.Add(new Vector3(0f, y, t)); v.Add(new Vector3(w, y + fold, t));
            uv.Add(new Vector2(0f, t)); uv.Add(new Vector2(0.5f, t)); uv.Add(new Vector2(1f, t));
        }
        for (int i = 0; i < seg; i++)
            for (int k = 0; k < 2; k++)
            {
                int a = i * 3 + k, b = a + 3;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        // front side normals, then a mirrored copy of every vertex for the back side (shared vertices would cancel out)
        var tmp = new Mesh();
        tmp.SetVertices(v); tmp.SetTriangles(tri, 0); tmp.RecalculateNormals();
        var nrm = new List<Vector3>(tmp.normals);
        Object.DestroyImmediate(tmp);
        int vc = v.Count, n = tri.Count;
        for (int i = 0; i < vc; i++) { v.Add(v[i]); uv.Add(uv[i]); nrm.Add(-nrm[i]); }
        for (int i = 0; i < n; i += 3) tri.AddRange(new[] { tri[i] + vc, tri[i + 2] + vc, tri[i + 1] + vc });
        leafMesh = new Mesh { name = "Palm Frond" };
        leafMesh.SetVertices(v); leafMesh.SetUVs(0, uv); leafMesh.SetTriangles(tri, 0);
        leafMesh.SetNormals(nrm);
        leafMesh.RecalculateBounds();
        if (!AssetDatabase.IsValidFolder("Assets/Art/Generated")) AssetDatabase.CreateFolder("Assets/Art", "Generated");
        AssetDatabase.CreateAsset(leafMesh, path);
        return leafMesh;
    }

    static GameObject Leaf(Transform parent, Vector3 basePos, Quaternion rot, float length, Material mat)
    {
        var go = new GameObject("Frond");
        go.transform.SetParent(parent, false);
        go.transform.position = basePos;
        go.transform.rotation = rot;
        go.transform.localScale = Vector3.one * length;
        go.AddComponent<MeshFilter>().sharedMesh = LeafMesh();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static string KitProp(string name) => KitRoot + "/FBX (Unity)/Props/" + name + ".fbx";
    static System.Func<Material, Material> KitRemap(int variant) => m => KitMaterial(m, variant);

    // Places a kit model so its longest horizontal axis runs along the parent-local Z, its footprint fits
    // `fit` (uniform scale unless stretch), bottom on the ground at `pos`. Returns null when the model is missing.
    static GameObject SpaceKit(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 fit, Material paint, Material accent, Material glass = null, bool stretch = false)
    {
        var prefab = SpaceKitModel(name);
        if (prefab == null) return null;
        var holder = new GameObject(name).transform;
        holder.SetParent(parent, false);
        holder.position = pos;
        holder.rotation = rot;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return holder.gameObject;
        Bounds Local()
        {
            var b = new Bounds(holder.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
            foreach (var r in rs)
            {
                var rb = r.bounds;
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(holder.InverseTransformPoint(new Vector3((i & 1) == 0 ? rb.min.x : rb.max.x, (i & 2) == 0 ? rb.min.y : rb.max.y, (i & 4) == 0 ? rb.min.z : rb.max.z)));
            }
            return b;
        }
        var lb = Local();
        if (lb.size.x > lb.size.z * 1.05f) { go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); lb = Local(); }
        Vector3 k = new Vector3(fit.x / Mathf.Max(0.01f, lb.size.x), fit.y / Mathf.Max(0.01f, lb.size.y), fit.z / Mathf.Max(0.01f, lb.size.z));
        float u = Mathf.Min(k.x, Mathf.Min(k.y, k.z));
        go.transform.localScale = stretch ? new Vector3(k.x, k.y, k.z) : Vector3.one * u;
        if (stretch && go.transform.localRotation != Quaternion.identity) go.transform.localScale = new Vector3(k.z, k.y, k.x);
        lb = Local();
        go.transform.localPosition = new Vector3(-lb.center.x, -lb.min.y, -lb.center.z);
        foreach (var r in rs)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = KenneyRemap(mats[i] != null ? mats[i].name : "", paint, accent, glass);
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return holder.gameObject;
    }
}
