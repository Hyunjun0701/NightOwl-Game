using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Ground-floor street life: night-market stalls under the galleries, vending machines,
// sagging lantern strings and hanging cables, so L0 reads as an abandoned undercity street.
public static partial class NightOwlArenaBuilder
{
    static readonly string[] StallWords = { "ラーメン", "焼き鳥", "たこ焼き", "부품", "弾薬", "떡볶이", "餃子", "おでん" };
    static readonly Color[] StallColors =
    {
        new Color(1f, 0.25f, 0.2f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.3f, 0.8f), new Color(1f, 0.65f, 0.15f),
    };

    static void BuildMarket()
    {
        var root = Group(dress, "Night Market");
        int n = 0;
        for (int g = 0; g < 4; g++)
        {
            foreach (float u in new[] { -19f, 17f })
            {
                Stall(root, Rot(new Vector3(u, 0f, 37.6f), g), g * 90f, n);
                n++;
            }
            Vending(root, Rot(new Vector3(13.2f, 0f, 39f), g), g * 90f, g);
            Vending(root, Rot(new Vector3(-13.4f, 0f, 39f), g), g * 90f, g + 2);
            // lantern string sagging across under the gallery edge
            Lanterns(root, Rot(new Vector3(-24f, 7.2f, 25.6f), g), Rot(new Vector3(24f, 7.2f, 25.6f), g), 2.2f, n + g);
            // heavy cables hanging between the galleries over the kill floor
            Cable(root, Rot(new Vector3(-22f, 7.4f, 26f), g), Rot(new Vector3(-6f, 11.8f, 9.8f), g), 3f);
        }
    }

    static void Stall(Transform parent, Vector3 pos, float yaw, int idx)
    {
        var s = Group(parent, "Stall " + StallWords[idx % StallWords.Length]);
        s.position = pos;
        s.rotation = Quaternion.Euler(0f, yaw, 0f);
        Color c = StallColors[idx % StallColors.Length];
        Vector3 P(float x, float y, float z) => s.TransformPoint(new Vector3(x, y, z));
        // counter, awning, noren, goods and stools: Tools/models/stall.py, one colour variant per StallColors entry
        PropModel($"stall_gen_{idx % StallColors.Length}.bbmodel", s, s.position, s.rotation);
        var counter = s.gameObject.AddComponent<BoxCollider>();
        counter.center = new Vector3(0f, 0.55f, 0f);
        counter.size = new Vector3(3.6f, 1.1f, 1f);
        // neon sign on top
        var sign = Group(s, "Stall Sign");
        sign.position = P(0f, 3.6f, -0.9f);
        sign.rotation = s.rotation;
        Box(sign, "Sign Board", sign.position, new Vector3(2.6f, 0.8f, 0.12f), mDarkMetal, false, false, s.eulerAngles);
        SignText(sign, StallWords[idx % StallWords.Length], new Vector3(0f, 0f, -0.08f), Quaternion.identity, 7f, c, krFont);
        var l = new GameObject("Stall Light").AddComponent<Light>();
        l.transform.SetParent(s, false);
        l.transform.localPosition = new Vector3(0f, 2.2f, -1.6f);
        l.type = LightType.Point;
        l.color = Color.Lerp(c, new Color(1f, 0.75f, 0.45f), 0.5f);
        l.range = 7f;
        l.intensity = 1.6f;
        l.renderMode = LightRenderMode.ForceVertex;
    }

    // cube-modelled props: Tools/models/*.py (cube-modeling skill) -> *_gen.bbmodel, imported by NightOwlBBModelImporter; front on -Z
    const string PropModels = "Assets/Art/Models/Props/";
    public const string VendingModel = PropModels + "vending_machine_gen.bbmodel";   // 2.22 m tall with the antenna

    static Transform PropModel(string file, Transform parent, Vector3 pos, Quaternion rot)
    {
        var t = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PropModels + file), parent).transform;
        t.name = System.IO.Path.GetFileNameWithoutExtension(file);
        t.SetPositionAndRotation(pos, rot);
        return t;
    }

    // collision-only stand-in under a cube model: the merge and static passes skip disabled renderers
    static GameObject Hide(GameObject go)
    {
        go.GetComponent<Renderer>().enabled = false;
        return go;
    }

    static void Vending(Transform parent, Vector3 pos, float yaw, int idx)
    {
        var v = Group(parent, "Vending Machine");
        v.position = pos;
        v.rotation = Quaternion.Euler(0f, yaw, 0f);
        PropModel("vending_machine_gen.bbmodel", v, v.position, v.rotation);
        var bc = v.gameObject.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 1.1f, 0f);
        bc.size = new Vector3(1.3f, 2.2f, 0.9f);
    }

    static void Lanterns(Transform parent, Vector3 a, Vector3 b, float sag, int seed)
    {
        var root = Group(parent, "Lantern String");
        const int N = 22;
        Vector3 prev = a;
        for (int i = 1; i <= N; i++)
        {
            float t = i / (float)N;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * sag;
            Vector3 d = p - prev;
            var wire = Box(root, "Wire", (p + prev) * 0.5f, new Vector3(0.025f, 0.025f, d.magnitude), mTrim, false, false, Quaternion.LookRotation(d).eulerAngles);
            NoShadow(wire);
            // paper lantern (Tools/models/lantern.py, three colours), turned a little each so the octagons don't line up
            if (i < N && i % 2 == 0)
                NoShadow(PropModel($"lantern_gen_{(i + seed) % 3}.bbmodel", root, p + Vector3.down * 0.28f, Quaternion.Euler(0f, i * 37f, 0f)).gameObject);
            prev = p;
        }
    }

    static void Cable(Transform parent, Vector3 a, Vector3 b, float sag)
    {
        var root = Group(parent, "Hanging Cable");
        const int N = 16;
        Vector3 prev = a;
        for (int i = 1; i <= N; i++)
        {
            float t = i / (float)N;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * sag;
            Vector3 d = p - prev;
            NoShadow(Box(root, "Cable Seg", (p + prev) * 0.5f, new Vector3(0.09f, 0.09f, d.magnitude + 0.05f), mDarkMetal, false, false, Quaternion.LookRotation(d).eulerAngles));
            prev = p;
        }
    }
}
