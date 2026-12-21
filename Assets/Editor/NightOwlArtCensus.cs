using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Art audit: lists every renderer in the play scene that still uses a Unity primitive mesh (Cube / Cylinder / Sphere ...),
// grouped by object name, ranked by visible surface area - the "made of Unity cubes" offenders to replace first.
public static class NightOwlArtCensus
{
    static readonly HashSet<string> Primitives = new HashSet<string> { "Cube", "Cylinder", "Sphere", "Capsule", "Quad", "Plane" };

    [MenuItem("NightOwl/Art/Primitive Census")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(NightOwlArenaBuilder.CityScenePath, OpenSceneMode.Single);
        var rows = new Dictionary<string, (int n, float area, string mesh, string sample)>();
        int total = 0, prim = 0;
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!mr.enabled) continue;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            total++;
            string mesh = mf.sharedMesh.name;
            bool isPrim = Primitives.Contains(mesh) || mesh.StartsWith("Combined Mesh") && false;
            if (!isPrim) continue;
            prim++;
            var s = mr.bounds.size;
            float area = 2f * (s.x * s.y + s.y * s.z + s.x * s.z);
            string key = mr.gameObject.name;
            var mat = mr.sharedMaterial != null ? mr.sharedMaterial.name : "-";
            rows.TryGetValue(key, out var r);
            string path = r.sample ?? Path(mr.transform);
            rows[key] = (r.n + 1, r.area + area, mesh, path + " [" + mat + "]");
        }
        var sb = new StringBuilder();
        sb.AppendLine($"[NightOwl] census renderers={total} primitive={prim}");
        foreach (var kv in rows.OrderByDescending(k => k.Value.area).Take(120))
            sb.AppendLine($"{kv.Value.area,10:F0} m2  x{kv.Value.n,-5} {kv.Value.mesh,-9} {kv.Key}  <- {kv.Value.sample}");
        File.WriteAllText("Temp/primitive_census.txt", sb.ToString());
        Debug.Log(sb.ToString());
    }

    static string Path(Transform t)
    {
        var parts = new List<string>();
        for (int i = 0; t != null && i < 4; i++, t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}
