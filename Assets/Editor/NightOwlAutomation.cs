using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-mode helpers used for automated inspection (hierarchy dumps and screenshots).
// Usage: Unity.exe -batchmode -projectPath <p> -executeMethod NightOwlAutomation.DumpHierarchy -scene <path> -out <file> -quit
public static class NightOwlAutomation
{
    static string Arg(string name, string fallback = null)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name) return args[i + 1];
        }
        return fallback;
    }

    public static void DumpHierarchy()
    {
        string scenePath = Arg("-scene", "Assets/Scenes/NightOwl_CyberSteam_Blockout.unity");
        string outPath = Arg("-out", "hierarchy.txt");
        int maxDepth = int.Parse(Arg("-depth", "2"));
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects())
        {
            Dump(root.transform, 0, maxDepth, sb);
        }
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[NightOwlAutomation] Hierarchy written to " + outPath);
    }

    static void Dump(Transform t, int depth, int maxDepth, StringBuilder sb)
    {
        var comps = t.GetComponents<Component>()
            .Where(c => c != null && !(c is Transform))
            .Select(c => c.GetType().Name);
        sb.Append(new string(' ', depth * 2))
          .Append(t.gameObject.activeSelf ? "" : "[off] ")
          .Append(t.name)
          .Append($"  pos={t.position.ToString("F1")} scl={t.lossyScale.ToString("F1")} layer={LayerMask.LayerToName(t.gameObject.layer)} children={t.childCount}")
          .Append("  {").Append(string.Join(",", comps)).Append("}")
          .AppendLine();
        if (depth >= maxDepth) return;
        for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), depth + 1, maxDepth, sb);
    }

    // Writes mesh bounds (size / min / max in model space) for every model in -folder to -out.
    public static void DumpModelBounds()
    {
        string folder = Arg("-folder", "Assets/ThirdParty");
        string outPath = Arg("-out", "bounds.txt");
        var sb = new StringBuilder();
        foreach (var p in AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
            inst.transform.position = Vector3.zero;
            bool first = true;
            var b = new Bounds();
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            int mats = inst.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Distinct().Count();
            sb.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(p)}\tsize={b.size.ToString("F2")}\tmin={b.min.ToString("F2")}\tmax={b.max.ToString("F2")}\tmats={mats}\trot={inst.transform.rotation.eulerAngles.ToString("F0")}");
            UnityEngine.Object.DestroyImmediate(inst);
        }
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[NightOwlAutomation] Bounds written " + outPath);
    }

    // Bakes the runtime navmesh for the arena scene and reports path status between key points.
    public static void TestNavPaths()
    {
        string scenePath = Arg("-scene", "Assets/Scenes/NightOwl_Arena.unity");
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int mask = ~LayerMask.GetMask("Enemy", "Player", "DeadEnemy", "Exp", "Money", "Weapon", "Ignore Raycast", "UI", "Turret", "MainCenter", "TurretPlace");
        var bounds = new Bounds(new Vector3(0f, 14f, 0f), new Vector3(96f, 40f, 96f));
        var sources = new System.Collections.Generic.List<UnityEngine.AI.NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(bounds, mask, UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders, 0, new System.Collections.Generic.List<UnityEngine.AI.NavMeshBuildMarkup>(), sources);
        sources.RemoveAll(src => src.component is Collider c && (c.isTrigger || c.GetComponentInParent<NightOwl.NOJumpPad>() != null));
        var settings = UnityEngine.AI.NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.45f; settings.agentHeight = 1.8f; settings.agentClimb = 0.4f; settings.agentSlope = 48f;
        var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        UnityEngine.AI.NavMesh.AddNavMeshData(data);
        var pts = new (string, Vector3)[]
        {
            ("L0 north", new Vector3(0f, 0.3f, 30f)), ("L1 south W", new Vector3(-25f, 8f, -33f)), ("L1 south E", new Vector3(25f, 8f, -33f)),
            ("deck", new Vector3(0f, 13.5f, -32f)), ("core plat", new Vector3(0f, 12.5f, -8f)), ("L1 north", new Vector3(0f, 8f, 30f)),
        };
        var sb = new StringBuilder();
        foreach (var (na, a) in pts)
        foreach (var (nb, b) in pts)
        {
            if (na == nb) continue;
            var path = new UnityEngine.AI.NavMeshPath();
            bool okA = UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 3f, UnityEngine.AI.NavMesh.AllAreas);
            bool okB = UnityEngine.AI.NavMesh.SamplePosition(b, out var hb, 3f, UnityEngine.AI.NavMesh.AllAreas);
            string st = okA && okB && UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path) ? path.status.ToString() + " corners=" + path.corners.Length + " end=" + (path.corners.Length > 0 ? path.corners[path.corners.Length - 1].ToString("F1") : "-") : $"sample {okA}/{okB}";
            sb.AppendLine($"{na} -> {nb}: {st}");
        }
        File.WriteAllText(Arg("-out", "nav.txt"), sb.ToString());
    }

    public static void DumpModelMaterials()
    {
        string folder = Arg("-folder", "Assets/ThirdParty");
        string outPath = Arg("-out", "mats.txt");
        var sb = new StringBuilder();
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var p in AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x))
        {
            var mats = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>();
            var names = mats.Select(m => m.name).ToArray();
            sb.AppendLine(System.IO.Path.GetFileNameWithoutExtension(p) + "\t" + string.Join(", ", names));
            foreach (var m in mats)
            {
                if (!seen.Add(m.name)) continue;
                var texProps = m.GetTexturePropertyNames().Where(n => m.GetTexture(n) != null).Select(n => n + "=" + m.GetTexture(n).name);
                sb.AppendLine("   MAT " + m.name + " shader=" + m.shader.name + " color=" + m.color + " " + string.Join(" ", texProps));
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    // Renders every FBX in -folder on a labelled grid: -folder <assetDir> -out <png> [-filter prefix]
    public static void PreviewModels()
    {
        string folder = Arg("-folder", "Assets/ThirdParty/Kenney/Models/BlasterKit");
        string outPath = Arg("-out", "models.png");
        string filter = Arg("-filter", "");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var paths = AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileName(p).StartsWith(filter)).OrderBy(p => p).ToArray();
        int cols = Mathf.CeilToInt(Mathf.Sqrt(paths.Length));
        float cell = 2.2f;
        for (int i = 0; i < paths.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float s = 1.6f / Mathf.Max(0.01f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            go.transform.localScale *= s;
            int cx = i % cols, cz = i / cols;
            go.transform.position = new Vector3(cx * cell, 0f, -cz * cell) - (b.center * s);
            var label = new GameObject("L").AddComponent<TMPro.TextMeshPro>();
            label.text = System.IO.Path.GetFileNameWithoutExtension(paths[i]);
            label.fontSize = 3f;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = Color.yellow;
            label.transform.position = new Vector3(cx * cell, 0.05f, -cz * cell - 0.95f);
            label.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            label.rectTransform.sizeDelta = new Vector2(2.2f, 0.5f);
        }
        var light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.55f);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        float span = cols * cell;
        cam.orthographicSize = span * 0.5f + 0.5f;
        camGo.transform.position = new Vector3((cols - 1) * cell * 0.5f, 20f, -((paths.Length - 1) / cols) * cell * 0.5f);
        camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.15f, 0.15f, 0.18f);
        int size = 1600;
        var rt = new RenderTexture(size, size, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("[NightOwlAutomation] Model preview " + outPath + " (" + paths.Length + ")");
    }

    // -shots "x,y,z,rx,ry;x,y,z,rx,ry" -outdir <dir>
    public static void CaptureShots()
    {
        string scenePath = Arg("-scene", "Assets/Scenes/NightOwl_CyberSteam_Blockout.unity");
        string outDir = Arg("-outdir", "shots");
        string shots = Arg("-shots", "0,30,-60,20,0");
        int width = int.Parse(Arg("-w", "1600"));
        int height = int.Parse(Arg("-h", "900"));
        Directory.CreateDirectory(outDir);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        var go = new GameObject("__CaptureCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = float.Parse(Arg("-fov", "70"));
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 1000f;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        var sceneCam = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c != cam && c.CompareTag("MainCamera"));
        if (sceneCam != null)
        {
            cam.clearFlags = sceneCam.clearFlags;
            cam.backgroundColor = sceneCam.backgroundColor;
        }

        int index = 0;
        foreach (string shot in shots.Split(';'))
        {
            float[] v = shot.Split(',').Select(s => float.Parse(s.Trim())).ToArray();
            go.transform.position = new Vector3(v[0], v[1], v[2]);
            go.transform.rotation = Quaternion.Euler(v[3], v[4], 0f);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, $"shot_{index++}.png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        Debug.Log("[NightOwlAutomation] Captured " + index + " shots to " + outDir);
    }
}
