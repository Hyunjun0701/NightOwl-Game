using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Replaces a humanoid's skinned mesh with chunky voxel blocks attached to its bones,
    // so the original animations drive a Minecraft-style cyber-infected body.
    public static class NOVoxelBody
    {
        struct Palette
        {
            public Color skin, cloth, pants, boots, implant;
        }

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        static Palette For(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Runner:
                    return new Palette { skin = new Color(0.5f, 0.62f, 0.55f), cloth = new Color(0.12f, 0.2f, 0.3f), pants = new Color(0.16f, 0.18f, 0.26f), boots = new Color(0.05f, 0.05f, 0.06f), implant = NOMaterials.Cyan };
                case EnemyKind.Bruiser:
                    return new Palette { skin = new Color(0.58f, 0.44f, 0.36f), cloth = new Color(0.46f, 0.3f, 0.1f), pants = new Color(0.2f, 0.17f, 0.14f), boots = new Color(0.06f, 0.05f, 0.04f), implant = NOMaterials.Amber };
                case EnemyKind.Crawler:
                    return new Palette { skin = new Color(0.55f, 0.58f, 0.45f), cloth = new Color(0.16f, 0.15f, 0.12f), pants = new Color(0.14f, 0.13f, 0.1f), boots = new Color(0.05f, 0.05f, 0.05f), implant = new Color(1f, 0.85f, 0.1f) };
                case EnemyKind.Spitter:
                    return new Palette { skin = new Color(0.4f, 0.6f, 0.32f), cloth = new Color(0.14f, 0.22f, 0.12f), pants = new Color(0.12f, 0.16f, 0.1f), boots = new Color(0.05f, 0.06f, 0.04f), implant = new Color(0.4f, 1f, 0.2f) };
                case EnemyKind.Exploder:
                    return new Palette { skin = new Color(0.72f, 0.45f, 0.3f), cloth = new Color(0.35f, 0.16f, 0.06f), pants = new Color(0.2f, 0.12f, 0.08f), boots = new Color(0.06f, 0.04f, 0.03f), implant = new Color(1f, 0.45f, 0.05f) };
                case EnemyKind.Shielder:
                    return new Palette { skin = new Color(0.45f, 0.5f, 0.55f), cloth = new Color(0.14f, 0.18f, 0.26f), pants = new Color(0.1f, 0.12f, 0.18f), boots = new Color(0.04f, 0.05f, 0.07f), implant = new Color(0.3f, 0.7f, 1f) };
                case EnemyKind.Leaper:
                    return new Palette { skin = new Color(0.5f, 0.4f, 0.6f), cloth = new Color(0.2f, 0.1f, 0.26f), pants = new Color(0.14f, 0.08f, 0.18f), boots = new Color(0.05f, 0.03f, 0.06f), implant = new Color(0.8f, 0.3f, 1f) };
                case EnemyKind.Titan:
                    return new Palette { skin = new Color(0.4f, 0.3f, 0.46f), cloth = new Color(0.2f, 0.08f, 0.26f), pants = new Color(0.14f, 0.09f, 0.18f), boots = new Color(0.04f, 0.03f, 0.05f), implant = NOMaterials.Magenta };
                default:
                    return new Palette { skin = new Color(0.48f, 0.58f, 0.44f), cloth = new Color(0.3f, 0.32f, 0.38f), pants = new Color(0.18f, 0.2f, 0.28f), boots = new Color(0.06f, 0.06f, 0.07f), implant = NOMaterials.Red };
            }
        }

        static Material Mat(EnemyKind kind, string part, Color c, Color rim, bool glow)
        {
            string key = kind + part;
            if (Mats.TryGetValue(key, out var m)) return m;
            if (glow) m = NOMaterials.Emissive(c, 5f);
            else
            {
                var tmpl = NOConfig.Instance.infectedTemplate;
                m = tmpl != null ? new Material(tmpl) : NOMaterials.Lit(c, 0f, 0.3f);
                m.mainTexture = PartTexture(kind, part, c);
                m.SetColor("_Color", Color.white);
                if (m.HasProperty("_SelfLit")) m.SetFloat("_SelfLit", kind == EnemyKind.Titan ? 0.12f : 0.17f);
                if (m.HasProperty("_RimColor"))
                {
                    m.SetColor("_RimColor", rim);
                    m.SetColor("_VeinColor", rim * 0.4f);
                    m.SetFloat("_RimStrength", kind == EnemyKind.Titan ? 0.55f : 0.75f);
                    m.SetFloat("_RimPower", 3.2f);
                    m.SetColor("_OutlineColor", kind == EnemyKind.Titan ? new Color(1f, 0.15f, 0.8f) : new Color(1f, 0.08f, 0.06f));
                }
            }
            m.enableInstancing = true;
            Mats[key] = m;
            return m;
        }

        // 8x8 pixel-art face texture per body part: mottled skin with wounds, fabric with seams/tears, boots with soles
        static Texture2D PartTexture(EnemyKind kind, string part, Color c)
        {
            const int N = 8;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Voxel " + kind + part };
            var rng = new System.Random((kind.GetHashCode() * 31 + part.GetHashCode()) & 0x7fffffff);
            float R() => (float)rng.NextDouble();
            Color bright = c * 1.2f;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float n = 0.82f + R() * 0.3f;
                    Color col = bright * n;
                    switch (part)
                    {
                        case "skin":
                            // bruised patches + open wounds
                            if (R() < 0.12f) col = Color.Lerp(bright, new Color(0.35f, 0.1f, 0.18f), 0.55f);
                            if (R() < 0.06f) col = new Color(0.55f, 0.05f, 0.04f);
                            if (R() < 0.05f) col = bright * 1.35f;
                            break;
                        case "cloth":
                            if (x == 0 || x == N - 1) col *= 0.6f;                       // seams
                            if (y == N - 1) col *= 0.55f;                                // collar/hem
                            if ((x + y * 3) % 7 == 0) col *= 1.2f;                       // weave
                            if (R() < 0.07f) col = new Color(0.4f, 0.5f, 0.38f) * 0.9f;  // tears showing skin
                            if (R() < 0.05f) col = new Color(0.45f, 0.04f, 0.04f);       // blood
                            break;
                        case "pants":
                            if (x == N / 2) col *= 0.7f;
                            if (y == 3 || y == 4) col *= (x > 1 && x < 6) ? 1.18f : 1f;   // knee patch
                            if (R() < 0.05f) col = new Color(0.45f, 0.04f, 0.04f);
                            break;
                        case "boots":
                            if (y == 0) col = new Color(0.02f, 0.02f, 0.02f);           // sole
                            if (y == 1) col = c * 2.2f;                                  // welt
                            if (y > 3 && x % 3 == 1) col = new Color(0.5f, 0.5f, 0.5f);  // laces
                            break;
                    }
                    col.a = 1f;
                    px[y * N + x] = col;
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        // returns true if the voxel body was built
        public static bool Build(Animator animator, EnemyKind kind, Color rim, out Vector3 headWorld, out float headSize)
        {
            headWorld = Vector3.zero;
            headSize = 0f;
            if (animator == null || !animator.isHuman) return false;
            // evaluate the idle pose first so blocks are fitted to real animated bones
            animator.Update(0f);
            var pal = For(kind);
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);

            var hips = B(HumanBodyBones.Hips);
            var spine = B(HumanBodyBones.Spine);
            var chest = B(HumanBodyBones.Chest) ?? spine;
            var neck = B(HumanBodyBones.Neck);
            var head = B(HumanBodyBones.Head);
            if (hips == null || head == null || spine == null) return false;

            float height = Vector3.Distance(head.position, hips.position) * 2.4f;
            float unit = height / 16f; // "voxel" size

            var skin = Mat(kind, "skin", pal.skin, rim, false);
            var cloth = Mat(kind, "cloth", pal.cloth, rim, false);
            var pants = Mat(kind, "pants", pal.pants, rim, false);
            var boots = Mat(kind, "boots", pal.boots, rim, false);
            var implant = Mat(kind, "implant", pal.implant, rim, true);

            // torso: hips -> neck
            Vector3 top = neck != null ? neck.position : head.position;
            Segment(hips, hips.position, top, unit * 4.2f, unit * 2.4f, cloth);
            // head block
            Vector3 headCenter = head.position + (head.position - top).normalized * unit * 1.6f;
            Vector3 hUp = (head.position - top).normalized;
            Vector3 fwd = animator.transform.forward;
            var headBlock = Block(head, headCenter, unit * 3.4f, unit * 3.6f, unit * 3.4f, skin, hUp, fwd);
            headBlock.GetComponent<NOHitbox>().isHead = true;
            headWorld = headCenter;
            headSize = unit * 3.6f;
            var eye = Mat(kind, "eye", rim, rim, true);
            foreach (float s in new[] { -1f, 1f })
                Block(head, headCenter + fwd * unit * 1.72f + animator.transform.right * unit * 0.8f * s + hUp * unit * 0.3f, unit * 0.9f, unit * 0.55f, unit * 0.12f, eye, hUp, fwd);
            // jaw / collar details
            Block(head, headCenter - (head.position - top).normalized * unit * 1.9f + animator.transform.forward * unit * 0.6f, unit * 2.6f, unit * 0.8f, unit * 2.2f, cloth, (head.position - top).normalized, animator.transform.forward);
            // cyber implant on the skull + spine
            Block(head, headCenter + animator.transform.right * unit * 1.75f, unit * 0.4f, unit * 1.4f, unit * 1.6f, implant, (head.position - top).normalized, animator.transform.forward);
            Block(chest, Vector3.Lerp(hips.position, top, 0.6f) - animator.transform.forward * unit * 1.3f, unit * 1.6f, unit * 2.6f, unit * 0.5f, implant, (top - hips.position).normalized, animator.transform.forward);

            // arms
            foreach (var side in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) })
            {
                var up = B(side.Item1);
                var low = B(side.Item2);
                var hand = B(side.Item3);
                if (up == null || low == null || hand == null) continue;
                Segment(up, up.position, low.position, unit * 1.9f, unit * 1.9f, kind == EnemyKind.Runner ? skin : cloth);
                Segment(low, low.position, hand.position, unit * 1.7f, unit * 1.7f, skin);
                Vector3 dir = (hand.position - low.position).normalized;
                Block(hand, hand.position + dir * unit * 0.9f, unit * 1.8f, unit * 1.8f, unit * 1.2f, skin, dir, animator.transform.forward);
                if (kind == EnemyKind.Bruiser || kind == EnemyKind.Titan)
                    Block(up, up.position + Vector3.up * unit * 0.8f, unit * 2.8f, unit * 1.2f, unit * 2.8f, implant, Vector3.up, animator.transform.forward);
            }
            // legs
            foreach (var side in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
            {
                var up = B(side.Item1);
                var low = B(side.Item2);
                var foot = B(side.Item3);
                if (up == null || low == null || foot == null) continue;
                Segment(up, up.position, low.position, unit * 2.1f, unit * 2.1f, pants);
                Segment(low, low.position, foot.position, unit * 1.9f, unit * 1.9f, pants);
                Block(foot, foot.position + animator.transform.forward * unit * 0.7f - Vector3.up * unit * 0.2f, unit * 1.9f, unit * 1.1f, unit * 2.8f, boots, Vector3.up, animator.transform.forward);
            }

            Decorate(animator, kind, unit, hips.position, top, headCenter, hUp, pal, rim);

            // hide the original skinned mesh
            foreach (var smr in animator.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.enabled = false;
            return true;
        }


        // ------------------------------------------------------------------ variant dressing

        static Material Flat(string key, Color c, bool glow = false)
        {
            if (Mats.TryGetValue(key, out var m)) return m;
            if (glow) m = NOMaterials.Emissive(c, 5f);
            else
            {
                var tmpl = NOConfig.Instance.infectedTemplate;
                m = tmpl != null ? new Material(tmpl) : NOMaterials.Lit(c, 0f, 0.3f);
                m.mainTexture = Texture2D.whiteTexture;
                m.SetColor("_Color", c);
                if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", 0.35f);
                if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", new Color(0.4f, 0.8f, 1f));
            }
            m.enableInstancing = true;
            Mats[key] = m;
            return m;
        }

        static void Decorate(Animator a, EnemyKind kind, float u, Vector3 hips, Vector3 neckTop, Vector3 head, Vector3 hUp, Palette pal, Color rim)
        {
            Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            var chest = B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            var headBone = B(HumanBodyBones.Head);
            var lArm = B(HumanBodyBones.LeftUpperArm);
            var rArm = B(HumanBodyBones.RightUpperArm);
            var lLow = B(HumanBodyBones.LeftLowerArm);
            var rLow = B(HumanBodyBones.RightLowerArm);
            var rHand = B(HumanBodyBones.RightHand);
            var lHand = B(HumanBodyBones.LeftHand);
            var lLeg = B(HumanBodyBones.LeftLowerLeg);
            Vector3 f = a.transform.forward, r = a.transform.right, up = (neckTop - hips).normalized;
            Vector3 torso = Vector3.Lerp(hips, neckTop, 0.55f);
            var bone = Flat("bone", new Color(0.78f, 0.74f, 0.62f));
            var blood = Flat("blood", new Color(0.35f, 0.02f, 0.04f));
            var wound = Flat("wound", new Color(1f, 0.15f, 0.08f), true);
            var metal = Flat("metal", new Color(0.32f, 0.34f, 0.38f));
            var dark = Flat("darkmetal", new Color(0.08f, 0.09f, 0.11f));

            void Add(Transform parent, Vector3 center, float w, float h, float d, Material m, Vector3? upAxis = null)
            {
                if (parent == null) return;
                Block(parent, center, w, h, d, m, upAxis ?? up, f);
            }

            // shared gore: exposed ribs on one side, glowing wound, blood stains
            float side = Random.value < 0.5f ? -1f : 1f;
            for (int i = 0; i < 3; i++)
                Add(chest, torso + f * u * 1.25f + r * side * u * 1.2f + up * (u * 0.9f - i * u * 0.6f), u * 1.3f, u * 0.25f, u * 0.2f, bone);
            Add(chest, torso + f * u * 1.22f - r * side * u * 0.9f - up * u * 0.8f, u * 0.7f, u * 0.7f, u * 0.15f, wound);
            Add(chest, torso + f * u * 1.21f + up * u * 1.6f, u * 1.8f, u * 0.5f, u * 0.12f, blood);

            int variant = Random.Range(0, 3);
            switch (kind)
            {
                case EnemyKind.Crawler:
                    // bony back ridge + mandible teeth
                    for (int i = 0; i < 4; i++)
                        Add(chest, Vector3.Lerp(hips, neckTop, 0.15f + i * 0.22f) - f * u * 1.3f + up * u * 0.2f, u * 0.5f, u * 1.1f, u * 0.5f, bone, (-f + up).normalized);
                    Add(headBone, head + f * u * 1.8f - hUp * u * 1.2f, u * 2.2f, u * 0.4f, u * 0.5f, bone, hUp);
                    break;
                case EnemyKind.Spitter:
                    // bloated glowing acid sac on the throat
                    Add(headBone, head + f * u * 1.2f - hUp * u * 1.9f, u * 2.6f, u * 2.2f, u * 2.2f, Flat("acid sac", new Color(0.4f, 1f, 0.2f), true), hUp);
                    Add(chest, torso + f * u * 1.25f + up * u * 0.8f, u * 0.4f, u * 2f, u * 0.2f, Flat("acid drip", new Color(0.3f, 0.9f, 0.15f), true));
                    break;
                case EnemyKind.Exploder:
                    // huge pulsing belly bomb strapped with pipes
                    Add(chest, torso + f * u * 1.9f - up * u * 0.6f, u * 4.4f, u * 4f, u * 2.4f, Flat("bomb belly", new Color(1f, 0.45f, 0.05f), true));
                    for (int i = -1; i <= 1; i++)
                        Add(chest, torso + f * u * 3.15f - up * u * 0.6f + r * i * u * 1.3f, u * 0.3f, u * 4.2f, u * 0.3f, metal);
                    break;
                case EnemyKind.Shielder:
                    // riot slab strapped to the left forearm, helmet
                    if (lLow != null) Add(lLow, lLow.position + f * u * 2.2f, u * 5.2f, u * 7.4f, u * 0.6f, Flat("riot shield", new Color(0.12f, 0.15f, 0.2f)), Vector3.up);
                    if (lLow != null) Add(lLow, lLow.position + f * u * 2.56f + Vector3.up * u * 1.8f, u * 3.6f, u * 0.5f, u * 0.1f, Flat("shield strip", new Color(0.3f, 0.7f, 1f), true), Vector3.up);
                    Add(headBone, head + hUp * u * 1.4f, u * 3.9f, u * 1.4f, u * 3.9f, Flat("riot helmet", new Color(0.1f, 0.12f, 0.16f)), hUp);
                    break;
                case EnemyKind.Leaper:
                    // forearm blades + digitigrade spurs
                    foreach (var arm in new[] { lLow, rLow })
                        if (arm != null) Add(arm, arm.position + f * u * 0.4f - Vector3.up * u * 1.6f, u * 0.3f, u * 3.6f, u * 0.8f, Flat("blade", new Color(0.8f, 0.3f, 1f), true), Vector3.up);
                    Add(chest, torso - f * u * 1.3f + up * u * 0.8f, u * 2.6f, u * 1.2f, u * 0.6f, dark);
                    break;
                case EnemyKind.Walker:
                    if (variant == 0)
                    {
                        // office worker: tie, skull patch
                        Add(chest, torso + f * u * 1.23f + up * u * 0.6f, u * 0.5f, u * 2.2f, u * 0.12f, Flat("tie", new Color(0.55f, 0.06f, 0.08f)));
                        Add(headBone, head + hUp * u * 1.75f + r * u * 0.6f, u * 1.6f, u * 0.3f, u * 1.6f, bone, hUp);
                    }
                    else if (variant == 1)
                    {
                        // security guard: helmet + glowing visor + vest
                        Add(headBone, head + hUp * u * 1.5f, u * 3.8f, u * 1.4f, u * 3.8f, Flat("helmet", new Color(0.1f, 0.14f, 0.24f)), hUp);
                        Add(headBone, head + f * u * 1.8f + hUp * u * 0.35f, u * 3.0f, u * 0.6f, u * 0.2f, Flat("visor", new Color(0.2f, 0.9f, 1f), true), hUp);
                        Add(chest, torso + f * u * 1.3f, u * 3.6f, u * 3.0f, u * 0.5f, Flat("vest", new Color(0.12f, 0.13f, 0.1f)));
                        Add(chest, torso + f * u * 1.58f + up * u * 0.6f, u * 1.4f, u * 0.4f, u * 0.1f, Flat("badge", new Color(1f, 0.8f, 0.2f), true));
                    }
                    else
                    {
                        // punk: mohawk, spiked shoulder
                        for (int i = 0; i < 4; i++)
                            Add(headBone, head + hUp * (u * 2.1f + (i % 2) * u * 0.3f) + f * (u * 1.2f - i * u * 0.8f), u * 0.5f, u * 1.2f, u * 0.7f, Flat("mohawk", new Color(1f, 0.15f, 0.7f), true), hUp);
                        Add(lArm, lArm.position + Vector3.up * u * 0.9f, u * 2.2f, u * 0.8f, u * 2.2f, dark);
                        for (int i = 0; i < 3; i++)
                            Add(lArm, lArm.position + Vector3.up * u * 1.5f + f * (i - 1) * u * 0.7f, u * 0.3f, u * 0.9f, u * 0.3f, metal);
                    }
                    break;
                case EnemyKind.Runner:
                    // hood with a neon stripe, cyber leg
                    Add(headBone, head - f * u * 0.4f + hUp * u * 0.6f, u * 3.9f, u * 3.2f, u * 3.2f, Flat("hood", new Color(0.1f, 0.12f, 0.18f)), hUp);
                    Add(chest, torso + f * u * 1.23f, u * 0.3f, u * 3.6f, u * 0.1f, Flat("stripe", new Color(0.2f, 1f, 1f), true));
                    if (lLeg != null)
                    {
                        Add(lLeg, lLeg.position + Vector3.down * u * 1.2f, u * 2.2f, u * 2.6f, u * 2.2f, metal, Vector3.up);
                        Add(lLeg, lLeg.position + f * u * 1.15f, u * 0.8f, u * 0.8f, u * 0.2f, Flat("joint", new Color(0.2f, 1f, 1f), true));
                    }
                    break;
                case EnemyKind.Bruiser:
                    // riot armor: chest plate, face grille, amber reactor
                    Add(chest, torso + f * u * 1.4f, u * 4.8f, u * 3.6f, u * 0.8f, dark);
                    Add(chest, torso + f * u * 1.86f + up * u * 0.2f, u * 1.3f, u * 1.3f, u * 0.2f, Flat("reactor", new Color(1f, 0.6f, 0.1f), true));
                    Add(headBone, head + f * u * 1.85f - hUp * u * 0.5f, u * 2.6f, u * 1.6f, u * 0.3f, metal, hUp);
                    for (int i = 0; i < 3; i++)
                        Add(headBone, head + f * u * 2.02f - hUp * u * (0.1f + i * 0.4f), u * 2.4f, u * 0.12f, u * 0.1f, dark, hUp);
                    if (rLow != null) Add(rLow, Vector3.Lerp(rLow.position, rHand != null ? rHand.position : rLow.position, 0.5f), u * 2.6f, u * 3.2f, u * 2.6f, dark, (rHand != null ? rHand.position - rLow.position : Vector3.down).normalized);
                    break;
                case EnemyKind.Titan:
                    // spine spikes with glowing tips, exhaust stacks, arm blades
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 bp = Vector3.Lerp(hips, neckTop, 0.2f + i * 0.18f) - f * u * 1.4f;
                        float h = u * (1.6f + (i % 2) * 0.9f);
                        Add(chest, bp - f * h * 0.4f, u * 0.6f, h, u * 0.6f, dark, (-f + up).normalized);
                        Add(chest, bp - f * h * 0.85f + up * h * 0.25f, u * 0.4f, u * 0.4f, u * 0.4f, Flat("spike tip", new Color(1f, 0.2f, 0.85f), true));
                    }
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        Add(chest, neckTop - f * u * 1.6f + r * s2 * u * 1.4f + up * u * 0.8f, u * 0.9f, u * 2.4f, u * 0.9f, Flat("brass", new Color(0.62f, 0.42f, 0.18f)));
                        Add(chest, neckTop - f * u * 1.6f + r * s2 * u * 1.4f + up * u * 2.05f, u * 0.7f, u * 0.2f, u * 0.7f, Flat("exhaust", new Color(1f, 0.4f, 0.1f), true));
                    }
                    foreach (var hand in new[] { lHand, rHand })
                    {
                        if (hand == null) continue;
                        Vector3 dir = (hand.position - (hand == lHand ? lLow : rLow).position).normalized;
                        Add(hand, hand.position + dir * u * 2.4f, u * 0.35f, u * 4.2f, u * 1.1f, Flat("blade", new Color(0.8f, 0.9f, 1f)), dir);
                        Add(hand, hand.position + dir * u * 2.4f + f * u * 0.2f, u * 0.1f, u * 4.0f, u * 0.3f, Flat("blade edge", new Color(1f, 0.2f, 0.85f), true), dir);
                    }
                    break;
            }
            // torn sleeve: one forearm shows bare skin with a wound
            var torn = side > 0 ? lLow : rLow;
            if (torn != null && kind != EnemyKind.Titan)
                Add(torn, torn.position + Vector3.down * u * 0.3f, u * 0.5f, u * 0.5f, u * 0.5f, wound);
        }

        // a box stretched from a to b, parented to `bone`
        static void Segment(Transform bone, Vector3 a, Vector3 b, float w, float d, Material mat)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.001f) return;
            Vector3 fwd = Vector3.Cross(dir.normalized, Vector3.right);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(dir.normalized, Vector3.forward);
            var go = MakeCube(mat);
            go.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(fwd, dir.normalized));
            go.transform.localScale = new Vector3(w, len + w * 0.3f, d);
            go.transform.SetParent(bone, true);
        }

        static GameObject Block(Transform bone, Vector3 center, float w, float h, float d, Material mat, Vector3 up, Vector3 forward)
        {
            var go = MakeCube(mat);
            Vector3 f = Vector3.ProjectOnPlane(forward, up);
            if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(f.normalized, up.normalized));
            go.transform.localScale = new Vector3(w, h, d);
            go.transform.SetParent(bone, true);
            return go;
        }

        static GameObject MakeCube(Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Voxel";
            // every voxel is a trigger hitbox so shots hit exactly what you see
            go.GetComponent<BoxCollider>().isTrigger = true;
            go.AddComponent<NOHitbox>();
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            return go;
        }
    }
}

namespace NightOwl
{
    // Shrinks and removes a debris cube after its lifetime.
    public class NODebris : MonoBehaviour
    {
        public float life = 2f;
        float t;
        Vector3 start;
        Rigidbody rb;
        MeshRenderer mr;

        public void Launch(Vector3 pos, Quaternion rot, Vector3 scale, Material mat, Vector3 velocity, Vector3 spin, float lifeTime)
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
                mr = GetComponent<MeshRenderer>();
            }
            transform.SetPositionAndRotation(pos, rot);
            transform.localScale = scale;
            start = scale;
            mr.sharedMaterial = mat;
            t = 0f;
            life = lifeTime;
            rb.position = pos;
            rb.rotation = rot;
            rb.linearVelocity = velocity;
            rb.angularVelocity = spin;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t > life)
            {
                float k = 1f - (t - life) / 0.6f;
                if (k <= 0f)
                {
                    NODebrisPool.Return(this);
                    return;
                }
                transform.localScale = start * k;
            }
        }
    }
}
