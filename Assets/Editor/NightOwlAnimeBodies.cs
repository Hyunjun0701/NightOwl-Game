using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightOwl;
using UnityEditor;
using UnityEngine;

// The operatives' bodies: VRoid sample avatars converted by Tools/models/vroid.py (an FBX, its textures and a JSON
// of materials and the humanoid bone map). Each becomes a prefab with a Humanoid avatar built from that bone map and
// NightOwl/Anime Character materials, so the pack clips retargeted by umc_humanoid_clips.py drive it.
public static class NightOwlAnimeBodies
{
    const string Dir = "Assets/ThirdParty/VRoid/";
    const string ShaderName = "NightOwl/Anime Character";
    // by PlayerClass: Rifleman, Sniper, Samurai, Engineer, Gunslinger
    internal static readonly string[] ClassBodies = { "Vita", "Darkness", "Shino", "Vivi", "Fumiriya" };

    [System.Serializable] class Sidecar { public MaterialInfo[] materials; public Bone[] human; public Spring[] springs; public ColliderBone[] colliders; }
    [System.Serializable] class MaterialInfo { public string name, texture, alpha; public float cutoff; public float[] color, shade; public bool twoSided; }
    [System.Serializable] class Bone { public string bone, node; }
    [System.Serializable] class Spring { public float stiffness, gravity, drag, radius; public string[] roots; public int[] colliders; }
    [System.Serializable] class ColliderBone { public string node; public SphereInfo[] spheres; }
    [System.Serializable] class SphereInfo { public float[] offset; public float radius; }

    // The avatar's swaying bones (hair, skirt, sleeves, bust) as NOSpringBones data: every bone below a spring root
    // is a joint, with the body spheres its group slides off.
    static void AddSprings(GameObject go, Sidecar side)
    {
        if (side.springs == null || side.springs.Length == 0) return;
        var all = go.GetComponentsInChildren<Transform>(true);
        var spheres = new List<NOSpringBones.Sphere>();
        var groups = new List<int>[side.colliders.Length];
        for (int g = 0; g < groups.Length; g++)
        {
            groups[g] = new List<int>();
            var bone = System.Array.Find(all, t => t.name == side.colliders[g].node);
            if (bone == null) { Debug.LogWarning($"[NightOwl] {go.name}: collider bone {side.colliders[g].node} is not in the FBX"); continue; }
            foreach (var s in side.colliders[g].spheres)
            {
                // the file's offset is in the avatar's own axes; the FBX bones carry axes of their own
                Vector3 at = bone.position + go.transform.TransformVector(new Vector3(s.offset[0], s.offset[1], s.offset[2]));
                groups[g].Add(spheres.Count);
                spheres.Add(new NOSpringBones.Sphere { bone = bone, offset = bone.InverseTransformPoint(at), radius = s.radius });
            }
        }
        var joints = new List<NOSpringBones.Joint>();
        var hits = new List<int>();
        foreach (var sp in side.springs)
        {
            int first = hits.Count;
            foreach (int g in sp.colliders) hits.AddRange(groups[g]);
            foreach (string name in sp.roots)
            {
                var root = System.Array.Find(all, t => t.name == name);
                if (root == null) { Debug.LogWarning($"[NightOwl] {go.name}: spring bone {name} is not in the FBX"); continue; }
                foreach (var t in root.GetComponentsInChildren<Transform>(true))   // parents before children
                {
                    // the tip: the next bone, or 7 cm further along for the last bone of a chain (as VRM defines it)
                    Vector3 tail = t.childCount > 0 ? t.GetChild(0).localPosition : t.InverseTransformPoint(t.position + (t.position - t.parent.position).normalized * 0.07f);
                    if (tail.sqrMagnitude < 1e-10f) continue;
                    joints.Add(new NOSpringBones.Joint { bone = t, tail = tail, stiffness = sp.stiffness, gravity = sp.gravity, drag = sp.drag, radius = sp.radius, firstSphere = first, sphereCount = hits.Count - first });
                }
            }
        }
        var sway = go.AddComponent<NOSpringBones>();
        sway.joints = joints.ToArray();
        sway.spheres = spheres.ToArray();
        sway.hits = hits.ToArray();
    }

    // null when the avatar has not been converted on this machine (the caller keeps the pack bodies)
    internal static GameObject Build(string name)
    {
        string dir = Dir + name + "/", fbx = dir + name + ".fbx", json = dir + name + ".json";
        if (!File.Exists(fbx) || !File.Exists(json)) return null;
        var side = JsonUtility.FromJson<Sidecar>(File.ReadAllText(json));
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (imp.animationType != ModelImporterAnimationType.Generic || imp.importAnimation || imp.materialLocation != ModelImporterMaterialLocation.InPrefab)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = false;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;   // the embedded materials carry the names matched below
            imp.SaveAndReimport();
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        go.name = name;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var info = mats[i] != null ? side.materials.FirstOrDefault(m => m.name == mats[i].name) : null;
                if (info == null) Debug.LogWarning($"[NightOwl] {name}: no material data for slot {i} of {r.name}");
                else mats[i] = MakeMaterial(dir, info);
            }
            r.sharedMaterials = mats;
        }

        var bones = go.GetComponentsInChildren<Transform>(true);
        var human = new List<HumanBone>();
        foreach (var b in side.human)
        {
            // faces stay as modelled: the clips carry no eye or jaw motion
            if (b.bone.EndsWith("Eye") || b.bone == "jaw") continue;
            if (!System.Enum.TryParse<HumanBodyBones>(char.ToUpperInvariant(b.bone[0]) + b.bone.Substring(1), out var hb)) continue;
            if (bones.All(t => t.name != b.node)) { Debug.LogWarning($"[NightOwl] {name}: bone {b.node} is not in the FBX"); continue; }
            human.Add(new HumanBone { boneName = b.node, humanName = HumanTrait.BoneName[(int)hb], limit = new HumanLimit { useDefaultValues = true } });
        }
        // the FBX rests in the T-pose the avatar is defined from
        var desc = new HumanDescription
        {
            human = human.ToArray(),
            skeleton = bones.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f,
        };
        var avatar = AvatarBuilder.BuildHumanAvatar(go, desc);
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            Debug.LogWarning($"[NightOwl] {name}: humanoid avatar failed ({human.Count} bones mapped)");
            Object.DestroyImmediate(go);
            return null;
        }
        avatar.name = name + " Avatar";
        string avatarPath = dir + name + "_Avatar.asset";
        AssetDatabase.DeleteAsset(avatarPath);
        AssetDatabase.CreateAsset(avatar, avatarPath);
        var anim = go.GetComponent<Animator>();
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.avatar = avatar;
        AddSprings(go, side);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, dir + name + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Material MakeMaterial(string dir, MaterialInfo info)
    {
        string path = dir + info.name + ".mat";
        var shader = Shader.Find(ShaderName);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        bool cut = info.alpha != "OPAQUE";
        if (!string.IsNullOrEmpty(info.texture))
        {
            // cut-out edges sample the colour under transparent texels: without the bleed they fringe dark
            var ti = AssetImporter.GetAtPath(dir + info.texture) as TextureImporter;
            if (ti != null && ti.alphaIsTransparency != cut) { ti.alphaIsTransparency = cut; ti.SaveAndReimport(); }
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + info.texture);
        }
        mat.color = info.color != null && info.color.Length == 4 ? new Color(info.color[0], info.color[1], info.color[2], info.color[3]) : Color.white;
        // soft-edged overlays (lashes, brows, the back hair) are cut where they are a third opaque
        mat.SetFloat("_Cutoff", info.alpha == "MASK" ? info.cutoff : info.alpha == "BLEND" ? 0.33f : 0f);
        mat.SetFloat("_Cull", info.twoSided ? 0f : 2f);
        // eyes, brows, lashes and the mouth are flat decals on the face: no shadow tone, edge light or ink line of their own
        bool decal = info.name.EndsWith("_FACE") || info.name.EndsWith("_EYE");
        mat.SetColor("_ShadeColor", decal || info.shade == null || info.shade.Length < 3 ? Color.white : new Color(info.shade[0], info.shade[1], info.shade[2]));
        mat.SetFloat("_RimStrength", decal ? 0f : 0.7f);
        // half its own light plus a share of the street's: at 0.6 the faces and white cloth burned out to blank white
        mat.SetFloat("_SelfLit", 0.5f);
        mat.SetShaderPassEnabled("Always", !decal);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
