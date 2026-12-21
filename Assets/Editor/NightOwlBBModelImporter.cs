using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

// Blockbench .bbmodel (the cube-modeling skill's output) imported as a prefab with one static mesh.
// Geometry follows the skill's own renderer (bb_render.py: cube_faces corners, euler Z*Y*X, element then group chain),
// is built in Blockbench's right-handed space and mirrored on X at the end, so the model looks the same as in Blockbench.
// 16 Blockbench units = 1 m; the model's front faces north (-Z), which is local -Z in Unity too.
// A top-level group named "bone:<Bone>" becomes its own child object "<Bone>" (origin = the group's origin), so a
// script can move or parent that part on its own. Materials are named "BB <model>_..." so the city builder can tell
// the cube models' glow parts apart (NightOwlArenaBuilder.Spills).
[ScriptedImporter(2, "bbmodel")]
public class NightOwlBBModelImporter : ScriptedImporter
{
    // HDR emission at light_emission 15; the r19 bloom threshold is 1.6, so level 15 neon blooms and level <= 7 only glows
    const float GlowIntensity = 3f;

    public override void OnImportAsset(AssetImportContext ctx)
    {
        string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
        var model = NightOwlBBModel.Parse(File.ReadAllText(ctx.assetPath));
        model.mesh.name = name;
        ctx.AddObjectToAsset("mesh", model.mesh);
        foreach (var p in model.parts)
        {
            p.mesh.name = name + " " + p.name;
            ctx.AddObjectToAsset("mesh " + p.name, p.mesh);
        }

        var textures = new Texture2D[model.textures.Count];
        for (int i = 0; i < textures.Length; i++)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = $"{name}_tex{i}" };
            tex.LoadImage(model.textures[i]);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            textures[i] = tex;
            ctx.AddObjectToAsset("tex" + i, tex);
        }

        // one material per (texture, glow) pair, shared by the root mesh and every bone part
        var matOf = new Dictionary<(int, int), Material>();
        Material[] Mats(List<(int, int)> subs)
        {
            var arr = new Material[subs.Count];
            for (int s = 0; s < arr.Length; s++)
            {
                if (!matOf.TryGetValue(subs[s], out var m))
                {
                    m = MakeMaterial(name, subs[s], textures);
                    ctx.AddObjectToAsset("mat" + matOf.Count, m);
                    matOf[subs[s]] = m;
                }
                arr[s] = m;
            }
            return arr;
        }

        var go = new GameObject(name);
        if (model.mesh.vertexCount > 0)
        {
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = Mats(model.submeshes);
        }
        foreach (var p in model.parts)
        {
            var child = new GameObject(p.name);
            child.transform.SetParent(go.transform, false);
            child.transform.localPosition = p.origin;
            child.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            child.AddComponent<MeshRenderer>().sharedMaterials = Mats(p.submeshes);
        }
        ctx.AddObjectToAsset("root", go);
        ctx.SetMainObject(go);
    }

    static Material MakeMaterial(string name, (int, int) sub, Texture2D[] textures)
    {
        var (ti, glow) = sub;
        var m = new Material(Shader.Find("Standard")) { name = $"BB {name}_{ti}{(glow > 0 ? "_glow" + glow : "")}" };
        m.mainTexture = textures[ti];
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Glossiness", 0.25f);
        m.enableInstancing = true;   // the same prop repeats along every street
        // cutout: zero-thickness plates (cloth, cables, signs) punch holes with alpha
        m.SetFloat("_Mode", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        if (glow > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", textures[ti]);
            m.SetColor("_EmissionColor", Color.white * (GlowIntensity * glow / 15f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return m;
    }
}

public static class NightOwlBBModel
{
    public class Result
    {
        public Mesh mesh;
        public readonly List<byte[]> textures = new List<byte[]>();
        public readonly List<(int texture, int glow)> submeshes = new List<(int, int)>();   // glow = light_emission 0..15
        public readonly List<Part> parts = new List<Part>();
    }

    // a "bone:<name>" group: its own mesh, vertices relative to the group origin (Unity space, metres)
    public class Part
    {
        public string name;
        public Vector3 origin;
        public Mesh mesh;
        public readonly List<(int texture, int glow)> submeshes = new List<(int, int)>();
    }

    class Buf
    {
        public Vector3 origin;
        public readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly Dictionary<(int, int), List<int>> tris = new Dictionary<(int, int), List<int>>();

        public Mesh Build(List<(int texture, int glow)> submeshes)
        {
            var mesh = new Mesh { indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            int sm = 0;
            foreach (var kv in tris)
            {
                mesh.SetTriangles(kv.Value, sm++);
                submeshes.Add(kv.Key);
            }
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static readonly string[] FaceNames = { "north", "south", "west", "east", "up", "down" };

    public static Result Parse(string json)
    {
        var d = JObject.Parse(json);
        var res = new Result();
        float resW = d["resolution"]?.Value<float>("width") ?? 16f, resH = d["resolution"]?.Value<float>("height") ?? 16f;
        var texSize = new List<Vector2>();
        foreach (var t in d["textures"] ?? new JArray())
        {
            string src = (string)t["source"] ?? "";
            int comma = src.IndexOf(',');
            res.textures.Add(src.StartsWith("data:") && comma > 0 ? Convert.FromBase64String(src.Substring(comma + 1)) : null);
            texSize.Add(new Vector2(t.Value<float?>("uv_width") ?? resW, t.Value<float?>("uv_height") ?? resH));
        }

        var elements = new Dictionary<string, JObject>();
        foreach (JObject e in d["elements"] ?? new JArray()) elements[(string)e["uuid"]] = e;
        var groups = new Dictionary<string, JObject>();
        foreach (JObject g in d["groups"] ?? new JArray()) groups[(string)g["uuid"]] = g;

        var rootBuf = new Buf();
        var partBufs = new List<(string name, Buf buf)>();

        void Element(JObject e, Matrix4x4 parent, Buf buf)
        {
            if (((string)e["type"] ?? "cube") != "cube" || e.Value<bool?>("visibility") == false || e.Value<bool?>("export") == false) return;
            var M = parent * Pivot(e["rotation"], e["origin"]);
            var f = Vec(e["from"]);
            var t = Vec(e["to"]);
            float inf = e.Value<float?>("inflate") ?? 0f;
            f -= Vector3.one * inf;
            t += Vector3.one * inf;
            int glow = Mathf.Clamp(e.Value<int?>("light_emission") ?? 0, 0, 15);
            foreach (string fn in FaceNames)
            {
                var face = e["faces"]?[fn] as JObject;
                if (face == null || face["texture"] == null || face["texture"].Type != JTokenType.Integer) continue;
                int ti = (int)face["texture"];
                if (ti < 0 || ti >= res.textures.Count || res.textures[ti] == null) continue;
                var (corners, n) = Corners(fn, f, t);
                var uv = face["uv"] as JArray;
                float u0 = (float)uv[0], v0 = (float)uv[1], u1 = (float)uv[2], v1 = (float)uv[3];
                int turns = ((face.Value<int?>("rotation") ?? 0) / 90 % 4 + 4) % 4;
                Vector3 wn = M.MultiplyVector(n).normalized;
                wn.x = -wn.x;
                int a = buf.verts.Count;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 p = M.MultiplyPoint3x4(corners[c]) / 16f;
                    p.x = -p.x;   // Blockbench is right-handed, Unity left-handed
                    buf.verts.Add(p - buf.origin);
                    buf.normals.Add(wn);
                    // corner (s, t) on the face, turned like Minecraft face rotation: (s, t) -> (t, 1 - s) per 90 degrees
                    float s = c == 1 || c == 2 ? 1f : 0f, q = c >= 2 ? 1f : 0f;
                    for (int k = 0; k < turns; k++) (s, q) = (q, 1f - s);
                    var size = texSize[ti];
                    buf.uvs.Add(new Vector2((u0 + (u1 - u0) * s) / size.x, 1f - (v0 + (v1 - v0) * q) / size.y));
                }
                // TL,TR,BR,BL is clockwise seen from outside after the mirror: Unity's front-face winding
                if (!buf.tris.TryGetValue((ti, glow), out var list)) buf.tris[(ti, glow)] = list = new List<int>();
                list.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
            }
        }

        void Walk(JToken nodes, Matrix4x4 parent, Buf buf)
        {
            foreach (var n in nodes ?? new JArray())
            {
                if (n.Type == JTokenType.String)
                {
                    if (elements.TryGetValue((string)n, out var e)) Element(e, parent, buf);
                    continue;
                }
                var g = groups.TryGetValue((string)n["uuid"] ?? "", out var def) ? def : (JObject)n;
                if (g.Value<bool?>("visibility") == false) continue;
                var into = buf;
                string gname = (string)g["name"] ?? "";
                if (buf == rootBuf && gname.StartsWith("bone:"))
                {
                    Vector3 o = parent.MultiplyPoint3x4(Vec(g["origin"])) / 16f;
                    o.x = -o.x;
                    into = new Buf { origin = o };
                    partBufs.Add((gname.Substring(5), into));
                }
                Walk(n["children"], parent * Pivot(g["rotation"], g["origin"]), into);
            }
        }
        Walk(d["outliner"], Matrix4x4.identity, rootBuf);

        res.mesh = rootBuf.Build(res.submeshes);
        foreach (var (pname, b) in partBufs)
        {
            var part = new Part { name = pname, origin = b.origin };
            part.mesh = b.Build(part.submeshes);
            res.parts.Add(part);
        }
        return res;
    }

    static Vector3 Vec(JToken a) => a == null ? Vector3.zero : new Vector3((float)a[0], (float)a[1], (float)a[2]);

    // rotate about the origin, Blockbench order: R = Rz * Ry * Rx
    static Matrix4x4 Pivot(JToken rot, JToken origin)
    {
        var r = Vec(rot);
        if (r.sqrMagnitude < 1e-12f) return Matrix4x4.identity;
        var o = Vec(origin);
        var R = Matrix4x4.Rotate(Quaternion.AngleAxis(r.z, Vector3.forward) * Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right));
        return Matrix4x4.Translate(o) * R * Matrix4x4.Translate(-o);
    }

    // corners TL, TR, BR, BL of each face as seen from outside (bb_render.cube_faces)
    static (Vector3[], Vector3) Corners(string face, Vector3 a, Vector3 b)
    {
        switch (face)
        {
            case "north": return (new[] { new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z), new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z) }, Vector3.back);
            case "south": return (new[] { new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z) }, Vector3.forward);
            case "west": return (new[] { new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, a.y, a.z) }, Vector3.left);
            case "east": return (new[] { new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z) }, Vector3.right);
            case "up": return (new[] { new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z) }, Vector3.up);
            default: return (new[] { new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, a.y, a.z), new Vector3(a.x, a.y, a.z) }, Vector3.down);
        }
    }
}
