using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightOwl;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Downtown rebuild: the megacity's streets and blocks are laid out with the Quaternius Downtown City
// MegaKit (CC0) — real road tiles, sidewalks with curbs, modular brick / metal facades with lit fake
// interiors, storefront ground floors, cornices and roofs — then dressed with NightOwl neon.
public static partial class NightOwlArenaBuilder
{
    const string DtRoot = "Assets/ThirdParty/Quaternius/DowntownCity";
    static readonly Dictionary<string, GameObject> dtCache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> dtMats = new Dictionary<string, Material>();

    static GameObject DtModel(string name)
    {
        if (dtCache.TryGetValue(name, out var go)) return go;
        go = AssetDatabase.LoadAssetAtPath<GameObject>($"{DtRoot}/FBX/{name}.fbx");
        if (go == null) Debug.LogWarning("[NightOwl] Missing downtown piece " + name);
        dtCache[name] = go;
        return go;
    }

    // batch probe: sizes + pivots of every piece (used to author the layout grid)
    public static void ProbeDowntown()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var p in Directory.GetFiles($"{DtRoot}/FBX", "*.fbx").OrderBy(x => x))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'));
            if (go == null) continue;
            var inst = (GameObject)Object.Instantiate(go);
            var rs = inst.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Object.DestroyImmediate(inst); continue; }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var mats = string.Join(",", rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct());
            sb.AppendLine($"[DT] {go.name,-40} size=({b.size.x:0.00},{b.size.y:0.00},{b.size.z:0.00}) min=({b.min.x:0.00},{b.min.y:0.00},{b.min.z:0.00}) mats={mats}");
            Object.DestroyImmediate(inst);
        }
        File.WriteAllText("Temp/downtown_probe.txt", sb.ToString());
        Debug.Log(sb.ToString());
    }
}
