using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Real prop models (Quaternius CC0 kits, one CC-BY vending machine) by id, instantiated as plain visuals:
    // colliders / animators stripped, normalised to a target size, optional material remap.
    public static class NOModels
    {
        static Dictionary<string, GameObject> map;

        public static GameObject Prefab(string id)
        {
            if (map == null)
            {
                map = new Dictionary<string, GameObject>();
                var props = NOConfig.Instance.props;
                if (props != null) foreach (var p in props) if (p != null && p.prefab != null) map[p.id] = p.prefab;
            }
            return map.TryGetValue(id, out var go) ? go : null;
        }

        public static bool Has(string id) => Prefab(id) != null;

        static Material kGunmetal, kDark, kGlass;

        // Kenney Space Kit models ship flat materials named metal / metalRed / metalDark / dark / _defaultMat:
        // repaint them into the night palette (paint body, neon accent, gunmetal trim, lit glass)
        public static System.Func<Material, Material> KenneyPaint(Material paint, Material accent, Material glass = null)
        {
            if (kGunmetal == null)
            {
                kGunmetal = NOMaterials.Lit(new Color(0.13f, 0.14f, 0.17f), 0.85f, 0.55f);
                kDark = NOMaterials.Lit(new Color(0.05f, 0.055f, 0.07f), 0.6f, 0.4f);
                kGlass = NOMaterials.Emissive(new Color(0.25f, 0.6f, 0.8f), 0.6f);
            }
            return m =>
            {
                string n = m != null ? m.name : "";
                if (n.StartsWith("metalRed")) return accent;
                if (n.StartsWith("metalDark")) return kGunmetal;
                if (n.StartsWith("metal")) return paint;
                if (n.StartsWith("dark")) return kDark;
                return glass != null ? glass : kGlass;
            };
        }

        // size = the model's largest dimension in metres; the model sits centred on localPos (bottom-aligned when grounded)
        public static Transform Spawn(string id, Transform parent, float size, Vector3 localPos, Quaternion localRot, bool grounded = false, System.Func<Material, Material> remap = null)
        {
            var prefab = Prefab(id);
            if (prefab == null) return null;
            var holder = new GameObject(id).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            holder.localRotation = localRot;
            var inst = Object.Instantiate(prefab, holder);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var a in inst.GetComponentsInChildren<Animator>()) Object.Destroy(a);
            var rs = inst.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                // bounds in holder space (prefab instantiated at identity under the holder)
                var b = new Bounds(holder.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
                foreach (var r in rs)
                {
                    var rb = r.bounds;
                    b.Encapsulate(holder.InverseTransformPoint(rb.min));
                    b.Encapsulate(holder.InverseTransformPoint(rb.max));
                }
                float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float s = max > 1e-4f ? size / max : 1f;
                inst.transform.localScale = Vector3.one * s;
                Vector3 c = b.center * s;
                inst.transform.localPosition = grounded ? new Vector3(-c.x, -b.min.y * s, -c.z) : -c;
                foreach (var r in rs)
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (remap == null) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = remap(mats[i]);
                    r.sharedMaterials = mats;
                }
            }
            return holder;
        }
    }
}
