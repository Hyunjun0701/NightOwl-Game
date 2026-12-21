using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightOwl;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Architecture pass: turns the arena walls into multi-storey sci-fi building facades using the
// Quaternius Modular Sci-Fi MegaKit, adds skybridges, rooftops and Korean neon street signage.
public static partial class NightOwlArenaBuilder
{
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]";
    static readonly Dictionary<string, GameObject> kitCache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> kitMats = new Dictionary<string, Material>();
    static Transform facadeRoot;
    static TMP_FontAsset krFont, enFont;

    static GameObject KitModel(string name)
    {
        if (kitCache.TryGetValue(name, out var go)) return go;
        var guid = AssetDatabase.FindAssets(name + " t:Model", new[] { KitRoot + "/FBX (Unity)" })
            .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == name);
        go = guid != null ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        if (go == null) Debug.LogWarning("[NightOwl] Missing kit model " + name);
        kitCache[name] = go;
        return go;
    }

    static Texture2D KitTex(string file, bool normal = false, bool linear = false)
    {
        string p = $"{KitRoot}/Textures/{file}.png";
        if (!File.Exists(p)) return null;
        if (normal) return LoadNormal(p);
        if (linear) return LoadLinear(p);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    // Maps the kit's embedded materials to NightOwl PBR variants (darker, neon emissive masks).
    static Material KitMaterial(Material src, int variant)
    {
        string key = src.name + "#" + variant;
        if (kitMats.TryGetValue(key, out var m)) return m;
        var pbr = Shader.Find("NightOwl/Kit PBR");
        string n = src.name;
        string safe = key.Replace("#", "_v");
        Color[] windowCols = { new Color(1f, 0.55f, 0.25f), new Color(0.2f, 0.85f, 1f), new Color(1f, 0.25f, 0.75f) };
        if (n.StartsWith("MI_Trim_01"))
            m = Mat("Kit_" + safe, pbr, x => SetKit(x, "T_Trim_01_BaseColor", "T_Trim_01_Normal", "T_Trim_01_ORM", "T_Trim_01_Emissive", variant % 2 == 0 ? NOMaterials.Cyan * 2.5f : NOMaterials.Magenta * 2.5f, 0.55f));
        else if (n.StartsWith("MI_Trim_02"))
            m = Mat("Kit_" + safe, pbr, x => SetKit(x, n.Contains("Rails") ? "T_Trim_02_BaseColor_Red" : variant % 3 == 1 ? "T_Trim_02_BaseColor_Blue" : "T_Trim_02_BaseColor", "T_Trim_02_Normal", "T_Trim_02_ORM", null, Color.black, 0.5f));
        else if (n.StartsWith("MI_Trim_03"))
            m = Mat("Kit_" + safe, pbr, x => SetKit(x, n.Contains("Cables") || n.Contains("Dark") ? "T_Trim_03_Cables" : "T_Trim_03_BaseColor", "T_Trim_03_Normal", "T_Trim_03_ORM", null, Color.black, 0.5f));
        else if (n.StartsWith("MI_PaddedWall"))
            m = Mat("Kit_" + safe, pbr, x => SetKit(x, "T_PaddedWall_BaseColor", "T_PaddedWall_Normal", "T_PaddedWall_ORM", "T_PaddingWall_Emissive", variant % 2 == 0 ? NOMaterials.Magenta * 2f : NOMaterials.Amber * 2f, 0.5f));
        else if (n.StartsWith("M_Glass"))
            m = Mat("Kit_" + safe, "Standard", x =>
            {
                Color wc = windowCols[variant % windowCols.Length];
                x.color = new Color(0.02f, 0.025f, 0.035f);
                x.SetFloat("_Glossiness", 0.95f);
                x.SetFloat("_Metallic", 0.3f);
                x.EnableKeyword("_EMISSION");
                x.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                x.SetColor("_EmissionColor", wc * (variant % 3 == 0 ? 0.04f : variant % 3 == 1 ? 0.35f : 0.18f));
            });
        else if (n.StartsWith("M_LightFade_Red"))
            m = nRed;
        else if (n.StartsWith("M_Light"))
            m = variant % 2 == 0 ? nWhite : nCyan;
        else if (n.StartsWith("M_Black"))
            m = mDarkMetal;
        else
            m = src;
        kitMats[key] = m;
        return m;
    }

    static void SetKit(Material x, string baseTex, string normal, string orm, string emissive, Color emissionColor, float tint)
    {
        x.SetTexture("_MainTex", KitTex(baseTex));
        x.SetTexture("_BumpMap", KitTex(normal, normal: true));
        x.SetTexture("_ORM", KitTex(orm, linear: true));
        x.SetTexture("_EmissionMap", emissive != null ? KitTex(emissive) : Texture2D.blackTexture);
        x.SetColor("_EmissionColor", emissionColor);
        x.SetColor("_Color", new Color(tint, tint * 1.02f, tint * 1.1f));
    }

    // cube-modelled stand-ins (Tools/models/clutter.py) for the kit's clutter props: each is built to its kit model's
    // bounds and pivot (DumpKitBounds), so every placement below keeps its spot, rotation and scale
    static readonly Dictionary<string, string> CubeKit = new Dictionary<string, string>
    {
        ["Prop_Crate4"] = "crate_gen.bbmodel", ["Prop_Crate3"] = "crate_gen.bbmodel", ["Prop_Barrel_Large"] = "barrel_gen.bbmodel",
        ["Prop_Fan_Small"] = "roof_fan_gen.bbmodel", ["Prop_Vent_Big"] = "floor_vent_gen.bbmodel", ["Column_Pipes"] = "pipe_column_gen.bbmodel",
        ["Prop_Rail_2"] = "railing_gen.bbmodel",
    };

    static GameObject Kit(string name, Transform parent, Vector3 pos, float yaw, Vector3 scale, int variant = 0)
    {
        if (CubeKit.TryGetValue(name, out var cube))
        {
            var t = PropModel(cube, parent, pos, Quaternion.Euler(0f, yaw, 0f));
            t.localScale = name == "Prop_Crate3" ? scale / 1.12f : scale;   // the cube crate is Prop_Crate4's 1.12 m
            return t.gameObject;
        }
        var model = KitModel(name);
        if (model == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = scale;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null) mats[i] = KitMaterial(mats[i], variant);
            r.sharedMaterials = mats;
        }
        return go;
    }

    static GameObject Kit(string name, Transform parent, Vector3 pos, float yaw, float scale = 1f, int variant = 0)
        => Kit(name, parent, pos, yaw, Vector3.one * scale, variant);

    // the kit model's renderer bounds in its own space (pivot-relative), for sizing cube stand-ins
    static Bounds KitBounds(GameObject model)
    {
        var go = Object.Instantiate(model);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds();
        foreach (var r in rs) b.Encapsulate(r.bounds);
        Object.DestroyImmediate(go);
        return b;
    }

    // Batch entry (modelling aid for Tools/models/clutter.py): size and pivot offset of the kit clutter props
    public static void DumpKitBounds()
    {
        foreach (var n in new[] { "Prop_Crate4", "Prop_Crate3", "Prop_Barrel_Large", "Prop_Fan_Small", "Prop_Vent_Big", "Column_Pipes", "Prop_Rail_2", "Prop_Light_Floor", "Prop_Light_Wide", "Prop_Computer" })
        {
            var m = KitModel(n);
            if (m == null) continue;
            var b = KitBounds(m);
            Debug.Log($"[NightOwl] kit {n}: min {b.min.x:F2},{b.min.y:F2},{b.min.z:F2} max {b.max.x:F2},{b.max.y:F2},{b.max.z:F2}");
        }
    }

    // ------------------------------------------------------------------ fonts for 3D signage

    static void EnsureSignFonts()
    {
        krFont = MakeFontAsset("Assets/ThirdParty/Fonts/Galmuri/Galmuri11.ttf", "Assets/Art/Fonts/NightOwl_Galmuri11_KRJP_Signs.asset");
        enFont = MakeFontAsset("Assets/ThirdParty/Fonts/Silkscreen/Silkscreen-Bold.ttf", "Assets/Art/Fonts/NightOwl_Silkscreen_Signs.asset");
        if (enFont != null && krFont != null)
        {
            enFont.fallbackFontAssetTable = new List<TMP_FontAsset> { krFont };
            EditorUtility.SetDirty(enFont);
        }
    }

    static TMP_FontAsset MakeFontAsset(string ttf, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;
        var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        if (font == null) return null;
        if (!AssetDatabase.IsValidFolder("Assets/Art/Fonts")) AssetDatabase.CreateFolder("Assets/Art", "Fonts");
        var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        fa.name = Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(fa, path);
        fa.atlasTextures[0].name = fa.name + " Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        fa.material.name = fa.name + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    static TextMeshPro SignText(Transform parent, string text, Vector3 localPos, Quaternion localRot, float size, Color color, TMP_FontAsset font)
    {
        var go = new GameObject("Sign Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        var t = go.AddComponent<TextMeshPro>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color * 1.8f;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(12f, 20f);
        t.lineSpacing = -20f;
        t.fontSharedMaterial.EnableKeyword("GLOW_ON");
        return t;
    }

    // ------------------------------------------------------------------ facade

    static void BuildFacades()
    {
        EnsureSignFonts();
        facadeRoot = Group(dress, "Building Facades");
        for (int g = 0; g < 4; g++)
        {
            var side = Group(facadeRoot, "Facade " + "NESW"[g]);
            float yaw = -90f + g * 90f;
            for (int i = 0; i < 20; i++)
            {
                float u = -38f + i * 4f;
                bool gateZone = Mathf.Abs(u) < 10f;
                int v = (i + g * 3) % 6;
                Vector3 P(float y, float inset = 2.1f) => Rot(new Vector3(u, y, Half - inset), g);

                if (!gateZone)
                {
                    Kit("WallAstra_Straight", side, P(0f), yaw, 1f, v);
                    Kit(v % 2 == 0 ? "WallBand_Straight" : "WallAstra_Straight_Divided", side, P(3f), yaw, 1f, v);
                    Kit("ShortWall_DarkMetal2_Straight", side, P(6f), yaw, 1f, v);
                    Kit("WallWindow_Straight", side, P(8f), yaw, 1f, v);
                    Kit("WallAstra_Straight_Window", side, P(11f), yaw, 1f, v);
                }
                else
                {
                    Kit("ShortWall_AccentStrip_Straight", side, P(13f), yaw, 1f, v);
                }
                Kit(v == 3 ? "WallBand_Straight_Broken" : "WallBand_Straight", side, P(14f), yaw, 1f, v);
                Kit("WallWindow_Straight", side, P(17f), yaw, 1f, v + 1);
                Kit(v % 3 == 0 ? "WallAstra_Straight_Divided" : "WallAstra_Straight", side, P(20f), yaw, 1f, v);
                Kit("WallWindow_Straight", side, P(23f), yaw, 1f, v + 2);
                Kit("WallAstra_Straight_Flat_Window", side, P(26f), yaw, 1f, v + 1);
                Kit(v % 2 == 0 ? "TopCables_Straight" : "TopWindow_Straight", side, P(26f), yaw, 1f, v);
                Kit("ShortWall_Metal2_Straight", side, P(31f), yaw, 1f, v);
                Kit("ShortWall_MetalPlates_Straight", side, P(33f), yaw, 1f, v);
                // cable hang under the gallery ceiling
                if (!gateZone && v == 1) Kit("TopCables_Straight_Hanging", side, P(3f), yaw, 1f, v);
            }

            // pilasters (large columns) between bays
            foreach (float u in new[] { -30f, -18f, 18f, 30f })
            {
                for (int k = 0; k < 3; k++)
                    Kit("Column_Large_Straight", side, Rot(new Vector3(u, k * 10f + (k == 0 ? 0f : 0f), Half - 0.9f), g), g * 90f, 1f, k);
            }

            // hangar-scale gate frame
            Kit("Door_Frame_A", side, Rot(new Vector3(0f, 0f, Half - 0.7f), g), g * 90f + 180f, new Vector3(3.1f, 2.6f, 1.6f), g);

            // balconies with rails & under-lights
            foreach (float u in new[] { -26f, -10f, 10f, 26f })
            {
                float y = (u * (g % 2 == 0 ? 1 : -1)) > 0 ? 20f : 23f;
                var bal = Group(side, "Balcony");
                Box(bal, "Balcony Slab", Rot(new Vector3(u, y - 0.15f, Half - 3f), g), Scale(g, new Vector3(6f, 0.3f, 6f)), mDarkMetal, true);
                Kit("Platform_DarkPlates", bal, Rot(new Vector3(u - 1f, y + 0.01f, Half - 3f), g), g * 90f, new Vector3(1f, 1f, 1.5f), g);
                Rail(bal, Rot(new Vector3(u - 3f, y, Half - 6f), g), Rot(new Vector3(u + 3f, y, Half - 6f), g), nCyanSoft, false);
                Rail(bal, Rot(new Vector3(u - 3f, y, Half - 6f), g), Rot(new Vector3(u - 3f, y, Half), g), nCyanSoft, false);
                Rail(bal, Rot(new Vector3(u + 3f, y, Half - 6f), g), Rot(new Vector3(u + 3f, y, Half), g), nCyanSoft, false);
                NoShadow(Box(bal, "Balcony Under Light", Rot(new Vector3(u, y - 0.32f, Half - 5.6f), g), Scale(g, new Vector3(5f, 0.05f, 0.15f)), nWhite, false));
                Kit("Prop_Computer", bal, Rot(new Vector3(u + 1.8f, y, Half - 1.2f), g), g * 90f + 180f, 1.2f, g);
                Kit("Prop_Barrel_Large", bal, Rot(new Vector3(u - 2f, y, Half - 1.4f), g), g * 90f, 1.3f, g);
            }

            BuildSigns(side, g);
            BuildRooftop(side, g);
        }

        // corner towers
        for (int c = 0; c < 4; c++)
        {
            Vector3 corner = Rot(new Vector3(Half - 1.2f, 0f, Half - 1.2f), c);
            for (int k = 0; k < 4; k++) Kit("Column_Large_Straight", facadeRoot, corner + Vector3.up * k * 10f, c * 90f + 45f, 1.4f, k);
            NoShadow(Box(facadeRoot, "Corner Neon", corner + Vector3.up * 18f - corner.normalized * 1.2f, new Vector3(0.12f, 34f, 0.12f), c % 2 == 0 ? nMagenta : nCyan, false));
        }

        BuildSkybridges();
    }

    static readonly string[] SignWords = { "ラーメン", "居酒屋", "カラオケ", "호텔", "薬局", "24時", "電脳", "노래방", "質屋", "夜市", "寿司", "PC방", "パチンコ", "占い" };
    static readonly string[] SignWordsEn = { "HOTEL", "BAR", "NOODLE", "ARCADE", "CLINIC", "SUSHI" };
    static readonly string[] SignWordsJp = { "ホテル", "バー", "ラーメン", "ゲーム", "診療所", "寿司" };

    static void BuildSigns(Transform side, int g)
    {
        Color[] cols = { NOMaterials.Cyan, NOMaterials.Magenta, NOMaterials.Amber, NOMaterials.Red, new Color(0.3f, 1f, 0.5f) };
        // vertical blade signs sticking out of the facade
        float[] us = { -34f, -22f, -6f, 14f, 22f, 34f };
        for (int i = 0; i < us.Length; i++)
        {
            int k = (i + g * 5) % SignWords.Length;
            Color col = cols[(i + g) % cols.Length];
            string word = SignWords[k];
            float h = Mathf.Max(3.2f, word.Length * 2.2f);
            float y = 14.5f + ((i * 7 + g * 3) % 9);
            var sign = new GameObject("Blade Sign " + word).transform;
            sign.SetParent(side, false);
            sign.position = Rot(new Vector3(us[i], y, Half - 1.6f), g);
            sign.rotation = Quaternion.Euler(0f, g * 90f + 90f, 0f);
            Box(sign, "Sign Body", sign.position, new Vector3(2.4f, h, 0.35f), mDarkMetal, false, false, sign.eulerAngles);
            var edge = Neon("SignNeon" + ((i + g) % cols.Length), col, 4f);
            foreach (float s in new[] { -1f, 1f })
            {
                NoShadow(Box(sign, "Sign Edge", sign.position + sign.right * 1.2f * s, new Vector3(0.08f, h, 0.4f), edge, false, false, sign.eulerAngles));
                NoShadow(Box(sign, "Sign Cap", sign.position + Vector3.up * (h * 0.5f) * s, new Vector3(2.4f, 0.08f, 0.4f), edge, false, false, sign.eulerAngles));
            }
            string vertical = string.Join("\n", word.ToCharArray());
            SignText(sign, vertical, new Vector3(0f, 0f, -0.2f), Quaternion.identity, 13f, col, krFont);
            SignText(sign, vertical, new Vector3(0f, 0f, 0.2f), Quaternion.Euler(0f, 180f, 0f), 13f, col, krFont);
            var l = new GameObject("Sign Glow").AddComponent<Light>();
            l.transform.SetParent(sign, false);
            l.transform.localPosition = new Vector3(0f, 0f, -1.5f);
            l.type = LightType.Point;
            l.color = col;
            l.range = 9f;
            l.intensity = 1.4f;
            l.renderMode = LightRenderMode.ForceVertex;
        }
        // horizontal shop signs over the gallery level
        for (int i = 0; i < 2; i++)
        {
            float u = i == 0 ? -20f : 26f;
            Color col = cols[(i * 2 + g + 1) % cols.Length];
            var sign = new GameObject("Shop Sign").transform;
            sign.SetParent(side, false);
            sign.position = Rot(new Vector3(u, 13.2f, Half - 0.6f), g);
            sign.rotation = Quaternion.Euler(0f, g * 90f, 0f);
            Box(sign, "Shop Sign Body", sign.position, Scale(g, new Vector3(7f, 1.6f, 0.3f)), mDarkMetal, false);
            SignText(sign, SignWordsEn[(i + g * 2) % SignWordsEn.Length], new Vector3(0f, 0.25f, -0.2f), Quaternion.identity, 8f, col, enFont);
            SignText(sign, SignWordsJp[(i + g * 2) % SignWordsJp.Length], new Vector3(0f, -0.45f, -0.2f), Quaternion.identity, 4.5f, Color.Lerp(col, Color.white, 0.4f), krFont);
            NoShadow(Box(sign, "Shop Sign Neon", sign.position - sign.forward * 0.2f + Vector3.down * 0.85f, Scale(g, new Vector3(7f, 0.06f, 0.06f)), Neon("SignNeon" + ((i * 2 + g + 1) % cols.Length), col, 4f), false));
        }
    }

    static void BuildRooftop(Transform side, int g)
    {
        var roof = Group(side, "Rooftop");
        float top = 34f;
        // water tanks, HVAC blocks, antennas along the wall top (outside the arena, visible above)
        for (int i = 0; i < 4; i++)
        {
            float u = -30f + i * 20f + (g % 2) * 5f;
            Vector3 p = Rot(new Vector3(u, top, Half + 1f), g);
            if (i % 2 == 0)
            {
                Cyl(roof, "Water Tank", p + Vector3.up * 2.2f, 1.6f, 3.6f, mPanel);
                Cyl(roof, "Tank Band", p + Vector3.up * 3.2f, 1.65f, 0.2f, mBrass);
                for (int l = 0; l < 4; l++)
                {
                    float a = l * 90f * Mathf.Deg2Rad;
                    Box(roof, "Tank Leg", p + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 1.2f + Vector3.up * 0.2f, new Vector3(0.2f, 0.8f, 0.2f), mDarkMetal, false);
                }
            }
            else
            {
                Box(roof, "HVAC", p + Vector3.up * 0.9f, new Vector3(3f, 1.8f, 2.2f), mPanel, false, false, new Vector3(0f, g * 90f, 0f));
                Kit("Prop_Fan_Small", roof, p + Vector3.up * 1.82f, g * 90f, 1f, g);
            }
            // antenna mast with a blinking beacon
            Box(roof, "Antenna", p + new Vector3(2.5f, 5f, 0f), new Vector3(0.15f, 10f, 0.15f), mDarkMetal, false);
            NoShadow(Box(roof, "Antenna Beacon", p + new Vector3(2.5f, 10.1f, 0f), Vector3.one * 0.35f, nRed, false));
        }
        // big rooftop brand sign on the north wall
        if (g == 0)
        {
            var sign = new GameObject("Rooftop NIGHT OWL").transform;
            sign.SetParent(roof, false);
            sign.position = new Vector3(0f, top + 5.5f, Half + 0.8f);
            Box(sign, "Frame", sign.position + Vector3.up * -0.2f, new Vector3(34f, 0.4f, 0.5f), mDarkMetal, false);
            for (int s = -1; s <= 1; s += 2) Box(sign, "Strut", sign.position + new Vector3(s * 14f, -2.8f, 0f), new Vector3(0.4f, 5f, 0.4f), mDarkMetal, false);
            SignText(sign, "NIGHT OWL", new Vector3(0f, 2.5f, -0.3f), Quaternion.identity, 60f, NOMaterials.Cyan, enFont);
            SignText(sign, "夜梟  //  나이트 아울  //  スチームアーク防衛区域", new Vector3(0f, -1.2f, -0.3f), Quaternion.identity, 16f, NOMaterials.Magenta, krFont);
        }
    }

    static void BuildSkybridges()
    {
        var root = Group(dress, "Skybridges");
        var glass = Mat("BridgeGlass", "Standard", m =>
        {
            m.SetFloat("_Mode", 3f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.One);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.color = new Color(0.1f, 0.35f, 0.45f, 0.25f);
            m.SetFloat("_Glossiness", 0.95f);
        });
        foreach (float z in new[] { -20f, 20f })
        {
            float y = z > 0 ? 25f : 22f;
            Box(root, "Bridge Deck", new Vector3(0f, y - 0.3f, z), new Vector3(80f, 0.6f, 4.6f), mDarkMetal, true);
            Box(root, "Bridge Roof", new Vector3(0f, y + 3.2f, z), new Vector3(80f, 0.35f, 4.8f), mPanel, true);
            for (int i = 0; i <= 20; i++)
            {
                float x = -40f + i * 4f;
                for (int s = -1; s <= 1; s += 2)
                    Box(root, "Bridge Rib", new Vector3(x, y + 1.5f, z + s * 2.3f), new Vector3(0.25f, 3.2f, 0.25f), mDarkMetal, false);
                if (i < 20) Kit("Platform_Window_Thin", root, new Vector3(x + 2f, y + 0.01f, z), 90f, 1f, i);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var gl = Box(root, "Bridge Glass", new Vector3(0f, y + 1.5f, z + s * 2.3f), new Vector3(80f, 3f, 0.05f), glass, false);
                NoShadow(gl);
                NoShadow(Box(root, "Bridge Neon Low", new Vector3(0f, y - 0.62f, z + s * 2.35f), new Vector3(80f, 0.07f, 0.07f), z > 0 ? nMagenta : nCyan, false));
                NoShadow(Box(root, "Bridge Neon High", new Vector3(0f, y + 3.4f, z + s * 2.45f), new Vector3(80f, 0.05f, 0.05f), nCyanSoft, false));
            }
            for (int i = 0; i < 8; i++) NoShadow(Box(root, "Bridge Ceiling Light", new Vector3(-35f + i * 10f, y + 2.98f, z), new Vector3(3f, 0.05f, 0.6f), nWhite, false));
            // hanging girders under the bridge
            Box(root, "Bridge Truss", new Vector3(0f, y - 1.1f, z), new Vector3(80f, 1f, 0.5f), mDarkMetal, false);
        }
    }
}
