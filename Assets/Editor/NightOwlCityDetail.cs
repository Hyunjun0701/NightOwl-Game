using NightOwl;
using UnityEngine;
using UnityEngine.Rendering;

// Detail pass for the megacity: a physics-driven scatter that dresses every street, alley and roof
// after the blockout exists. Props hug walls (never block lanes), cables span the gaps between
// buildings, puddles and debris break up the ground. Deterministic (fixed seed).
public static partial class NightOwlArenaBuilder
{
    static Material dWood, dWoodDark, dBarrelRed, dBarrelBlue, dBarrelOlive, dDumpster, dBag, dCardboard, dPuddle, dCable, dGrille, dPaper, dSandbag, dLantern, dVendor, dFireGlow, dCone;
    static Transform detailRoot;
    const int DetailMask = ~0;

    static void DetailMaterials()
    {
        dWood = Lit("DT_Wood", new Color(0.3f, 0.2f, 0.12f), 0f, 0.25f);
        dWoodDark = Lit("DT_WoodDark", new Color(0.16f, 0.11f, 0.07f), 0f, 0.2f);
        dBarrelRed = Lit("DT_BarrelRed", new Color(0.38f, 0.1f, 0.07f), 0.6f, 0.45f);
        dBarrelBlue = Lit("DT_BarrelBlue", new Color(0.08f, 0.15f, 0.26f), 0.6f, 0.45f);
        dBarrelOlive = Lit("DT_BarrelOlive", new Color(0.2f, 0.22f, 0.12f), 0.6f, 0.4f);
        dDumpster = Lit("DT_Dumpster", new Color(0.09f, 0.17f, 0.13f), 0.5f, 0.35f);
        dBag = Lit("DT_TrashBag", new Color(0.03f, 0.03f, 0.035f), 0f, 0.85f);
        dCardboard = Lit("DT_Cardboard", new Color(0.36f, 0.27f, 0.17f), 0f, 0.1f);
        dPuddle = Mat("DT_Puddle", "Standard", m =>
        {
            m.color = new Color(0.03f, 0.03f, 0.032f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Glossiness", 0.72f);
        });
        dCable = Lit("DT_Cable", new Color(0.02f, 0.02f, 0.02f), 0.2f, 0.4f);
        dGrille = Lit("DT_Grille", new Color(0.05f, 0.05f, 0.055f), 0.7f, 0.5f);
        dPaper = Lit("DT_Paper", new Color(0.42f, 0.4f, 0.36f), 0f, 0.05f);
        dSandbag = Lit("DT_Sandbag", new Color(0.3f, 0.27f, 0.19f), 0f, 0.1f);
        dLantern = Neon("DT_Lantern", new Color(1f, 0.45f, 0.15f), 3f);
        dVendor = Neon("SignVendor", new Color(0.3f, 0.8f, 1f), 2.2f);
        dFireGlow = Neon("DT_FireGlow", new Color(1f, 0.4f, 0.08f), 4f);
        dCone = Lit("DT_Cone", new Color(0.8f, 0.3f, 0.05f), 0f, 0.4f);
    }

    static void CityDetail()
    {
        detailRoot = Group(geo, "City Detail");
        DetailMaterials();
        Physics.SyncTransforms();
        var rng = new System.Random(7331);
        float R() => (float)rng.NextDouble();
        int clutter = 0, wallKit = 0, cables = 0, puddles = 0, debris = 0;
        var clutterRoot = Group(detailRoot, "Wall Clutter");
        var wallRoot = Group(detailRoot, "Wall Kit");
        var cableRoot = Group(detailRoot, "Street Cables");
        var groundRoot = Group(detailRoot, "Ground Detail");

        for (int attempt = 0; attempt < 26000; attempt++)
        {
            Vector3 xz = new Vector3((R() * 2f - 1f) * (OuterHalf - 4f), 0f, (R() * 2f - 1f) * (OuterHalf - 4f));
            if (Mathf.Abs(xz.x) < 5f && Mathf.Abs(xz.z) < 5f) continue;
            if (!Physics.Raycast(xz + Vector3.up * 90f, Vector3.down, out var gHit, 120f, DetailMask, QueryTriggerInteraction.Ignore)) continue;
            if (gHit.normal.y < 0.97f) continue;
            Vector3 ground = gHit.point;
            float pick = R();
            // the HQ screen wall has no clutter / wall kits: an electrical panel bolted over the sign hid the T of NIGHT OWL
            if (pick < 0.62f && OnHqDeck(ground)) continue;

            if (pick < 0.42f && clutter < 1100)
            {
                // clutter against a wall
                if (!FindWall(ground + Vector3.up * 0.6f, R() * 360f, 2.6f, out var wHit)) continue;
                Vector3 n = wHit.normal; n.y = 0f; n.Normalize();
                if (Physics.Raycast(wHit.point + n * 0.2f + Vector3.up * 0.6f, n, 3.4f, DetailMask, QueryTriggerInteraction.Ignore)) continue; // keep the lane open
                Vector3 basePos = new Vector3(wHit.point.x, ground.y, wHit.point.z);
                if (ClutterCluster(clutterRoot, basePos, n, rng)) clutter++;
            }
            else if (pick < 0.62f && wallKit < 700)
            {
                // AC units / pipes / lamps up the facades
                float h = 2.6f + R() * 9f;
                if (!FindWall(ground + Vector3.up * h, R() * 360f, 3f, out var wHit)) continue;
                Vector3 n = wHit.normal; n.y = 0f; n.Normalize();
                if (WallKit(wallRoot, wHit.point, n, ground.y, rng)) wallKit++;
            }
            else if (pick < 0.78f && cables < 320)
            {
                if (Cable(cableRoot, ground, rng)) cables++;
            }
            else if (pick < 0.9f && puddles < 420)
            {
                float r = 0.8f + R() * 2.4f;
                if (Physics.CheckBox(ground + Vector3.up * 0.3f, new Vector3(r, 0.2f, r), Quaternion.identity, DetailMask, QueryTriggerInteraction.Ignore)) continue;
                var p = Cyl(groundRoot, "Puddle", ground + Vector3.up * 0.018f, r, 0.01f, dPuddle, false, new Vector3(0f, R() * 180f, 0f));
                p.transform.localScale = new Vector3(r * 2f, 0.005f, r * (1.1f + R() * 0.9f));
                NoShadow(p);
                puddles++;
            }
            else if (debris < 900)
            {
                // scattered paper / cardboard flats / bricks
                for (int k = 0; k < 3; k++)
                {
                    Vector3 o = ground + new Vector3(R() * 2f - 1f, 0f, R() * 2f - 1f) * 1.4f;
                    bool paper = R() < 0.6f;
                    var d = Box(groundRoot, paper ? "Paper" : "Brick Chunk", o + Vector3.up * (paper ? 0.012f : 0.08f),
                        paper ? new Vector3(0.3f, 0.01f, 0.4f) : new Vector3(0.22f, 0.12f, 0.14f), paper ? dPaper : steamBrick, false, false, new Vector3(0f, R() * 360f, 0f));
                    NoShadow(d);
                }
                debris++;
            }
        }
        Debug.Log($"[NightOwl] City detail: clutter {clutter}, wall kit {wallKit}, cables {cables}, puddles {puddles}, debris {debris}");
        MergeDetail(detailRoot);
    }

    // Thousands of tiny props would cost a renderer (culling + draw) each: fold them into one mesh
    // per 40 m cell per material. Colliders stay on their original (now invisible) objects.
    static void MergeDetail(Transform root)
    {
        const float Cell = 64f;
        var groups = new System.Collections.Generic.Dictionary<(int, int, Material), System.Collections.Generic.List<CombineInstance>>();
        int before = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null) continue;
            // detailed model props keep their own renderer: baking hundreds of copies would bloat the build
            if (mf.sharedMesh.vertexCount > 300) continue;
            before++;
            Vector3 c = r.bounds.center;
            // multi-material models (prop kits) merge per sub-mesh
            var mats = r.sharedMaterials;
            for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
            {
                if (mats[s] == null) continue;
                var key = (Mathf.FloorToInt(c.x / Cell), Mathf.FloorToInt(c.z / Cell), mats[s]);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new System.Collections.Generic.List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = mf.transform.localToWorldMatrix });
            }
            Object.DestroyImmediate(r);
            Object.DestroyImmediate(mf);
        }
        // drop the now-empty helper objects (keep anything that still carries a collider)
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = all.Length - 1; i >= 0; i--)
        {
            var t = all[i];
            if (t == root || t == null) continue;
            if (t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
        }
        var merged = Group(root, "Merged Detail");
        foreach (var kv in groups)
        {
            var mesh = new Mesh { name = $"Detail_{kv.Key.Item1}_{kv.Key.Item2}_{kv.Key.Item3.name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject(mesh.name);
            go.transform.SetParent(merged, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = kv.Key.Item3;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        Debug.Log($"[NightOwl] Detail merge: {before} renderers -> {groups.Count}");
    }

    static bool FindWall(Vector3 from, float yaw, float dist, out RaycastHit hit)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw + i * 90f, 0f) * Vector3.forward;
            if (Physics.Raycast(from, dir, out hit, dist, DetailMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.15f
                && hit.collider is BoxCollider && hit.collider.bounds.size.y > 2.5f)
                return true;
        }
        hit = default;
        return false;
    }

    // one of several prop groupings placed flush against a wall; frame: +fwd = away from wall
    static bool ClutterCluster(Transform root, Vector3 wallBase, Vector3 fwd, System.Random rng)
    {
        float R() => (float)rng.NextDouble();
        var rot = Quaternion.LookRotation(fwd);
        Vector3 right = rot * Vector3.right;
        int kind = rng.Next(0, 7);
        Vector3 size = kind == 0 ? new Vector3(2.4f, 1.6f, 1.2f) : kind == 1 ? new Vector3(2.2f, 1.4f, 1.3f) : kind == 2 ? new Vector3(2.2f, 1.1f, 1.2f)
            : kind == 3 ? new Vector3(1.2f, 1.9f, 0.9f) : kind == 4 ? new Vector3(3f, 0.9f, 0.9f) : kind == 5 ? new Vector3(1.6f, 0.6f, 1.2f) : new Vector3(1.2f, 1.2f, 1.2f);
        Vector3 center = wallBase + fwd * (size.z * 0.5f + 0.08f) + Vector3.up * (size.y * 0.5f + 0.05f);
        if (Physics.CheckBox(center, size * 0.5f, rot, DetailMask, QueryTriggerInteraction.Ignore)) return false;
        var g = Group(root, "Clutter");
        g.position = wallBase + fwd * 0.08f;
        g.rotation = rot;
        Vector3 P(float x, float y, float z) => g.TransformPoint(new Vector3(x, y, z));
        Vector3 E(float yaw = 0f) => new Vector3(0f, g.eulerAngles.y + yaw, 0f);
        switch (kind)
        {
            case 0: // crate stack
                {
                    // sci-fi cargo crates from the Quaternius kit (box fallback if the kit is missing)
                    var c1 = PlaceModel(KitProp("Prop_Crate3"), g, P(-0.55f, 0f, 0.55f), Quaternion.Euler(E(R() * 8f)), 1.05f, true, KitRemap(0));
                    if (c1 != null)
                    {
                        PlaceModel(KitProp("Prop_Crate4"), g, P(0.5f, 0f, 0.5f), Quaternion.Euler(E(-R() * 10f)), 0.95f, true, KitRemap(1));
                        float top = 0f; foreach (var cr in c1.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, cr.bounds.max.y);
                        PlaceModel(KitProp(R() < 0.5f ? "Prop_Crate4" : "Prop_Crate3"), g, new Vector3(P(-0.45f, 0f, 0.55f).x, top, P(-0.45f, 0f, 0.55f).z), Quaternion.Euler(E(R() * 25f)), 0.62f, false, KitRemap(2));
                        break;
                    }
                }
                Box(g, "Crate", P(-0.55f, 0.5f, 0.55f), Vector3.one, dWood, true, false, E(R() * 8f));
                Box(g, "Crate", P(0.5f, 0.45f, 0.5f), Vector3.one * 0.9f, dWoodDark, true, false, E(-R() * 10f));
                Box(g, "Crate", P(-0.45f, 1.3f, 0.55f), Vector3.one * 0.6f, dWood, false, false, E(R() * 25f));
                Box(g, "Crate Band", P(-0.55f, 0.5f, 1.06f), new Vector3(1.02f, 0.08f, 0.02f), mDarkMetal, false, false, E());
                break;
            case 1: // barrels, sometimes a burning one
                for (int i = 0; i < 3; i++)
                {
                    Vector3 bp = P(-0.7f + i * 0.7f, 0f, 0.45f + (i % 2) * 0.35f);
                    var model = i == 1 ? PlaceModel(QProps + "ExplosiveBarrel.fbx", g, bp, Quaternion.Euler(E(R() * 360f)), 1.0f, true)
                                       : PlaceModel(KitProp("Prop_Barrel_Large"), g, bp, Quaternion.Euler(E(R() * 360f)), 1.0f, false, KitRemap(i));
                    if (model != null) continue;
                    var m = i == 0 ? dBarrelRed : i == 1 ? dBarrelBlue : dBarrelOlive;
                    Cyl(g, "Barrel", P(-0.7f + i * 0.7f, 0.5f, 0.45f + (i % 2) * 0.35f), 0.32f, 1f, m, i == 1);
                }
                if (R() < 0.3f)
                    NoShadow(Cyl(g, "Barrel Fire", P(0f, 1.02f, 0.8f), 0.26f, 0.04f, dFireGlow));
                break;
            case 2: // trash cans + bags
                if (PlaceModel(QProps + "TrashCan.fbx", g, P(-0.35f, 0f, 0.55f), Quaternion.Euler(E(R() * 30f - 15f)), 1.15f, true) != null)
                    PlaceModel(QProps + "TrashCanSmall.fbx", g, P(0.55f, 0f, 0.45f), Quaternion.Euler(E(R() * 360f)), 0.75f, false);
                else
                {
                    Box(g, "Dumpster", P(0f, 0.55f, 0.6f), new Vector3(1.9f, 1.1f, 1.1f), dDumpster, true, false, E());
                    Box(g, "Dumpster Lid", P(0f, 1.13f, 0.55f), new Vector3(1.95f, 0.06f, 1.18f), dDumpster, false, false, new Vector3(-8f, g.eulerAngles.y, 0f));
                }
                for (int i = 0; i < 3; i++)
                {
                    Pillow(g, "Trash Bag", P(1.2f + R() * 0.3f, 0.22f, 0.4f + i * 0.35f), new Vector3(0.6f, 0.45f, 0.55f), dBag, false, E(R() * 60f));
                }
                break;
            case 3: // vending machine (lit face counts as signage)
                // the cube model's front is -Z; this slot's face looks along +Z
                if (PlaceModel(VendingModel, g, P(0f, 0f, 0.45f), Quaternion.Euler(E()) * Quaternion.Euler(0f, 180f, 0f), 2.22f, true) != null) break;
                Box(g, "Vendor", P(0f, 0.95f, 0.45f), new Vector3(1.1f, 1.9f, 0.85f), mDarkMetal, true, false, E());
                NoShadow(Box(g, "Vendor Face", P(-0.1f, 1.15f, 0.885f), new Vector3(0.7f, 1.1f, 0.02f), dVendor, false, false, E()));
                NoShadow(Box(g, "Vendor Slot", P(0f, 0.3f, 0.885f), new Vector3(0.6f, 0.15f, 0.02f), dGrille, false, false, E()));
                break;
            case 4: // sandbag wall
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 5 - row; i++)
                        Pillow(g, "Sandbag", P(-1.2f + i * 0.6f + row * 0.3f, 0.15f + row * 0.26f, 0.45f), new Vector3(0.62f, 0.3f, 0.82f), dSandbag, row == 0 && i == 2, E(R() * 6f - 3f));
                break;
            case 5: // cardboard + pallet
                Box(g, "Pallet", P(0f, 0.07f, 0.6f), new Vector3(1.2f, 0.14f, 1f), dWoodDark, false, false, E());
                Box(g, "Box", P(-0.2f, 0.34f, 0.5f), new Vector3(0.5f, 0.4f, 0.45f), dCardboard, false, false, E(R() * 20f));
                Box(g, "Box", P(0.35f, 0.3f, 0.7f), new Vector3(0.4f, 0.32f, 0.4f), dCardboard, false, false, E(-R() * 20f));
                break;
            default: // cones + hydrant
                if (PlaceModel(QProps + "Hydrant.fbx", g, P(0f, 0f, 0.4f), Quaternion.Euler(E(R() * 360f)), 0.9f, false) == null)
                {
                    Cyl(g, "Hydrant", P(0f, 0.4f, 0.4f), 0.16f, 0.8f, dBarrelRed);
                    Cyl(g, "Hydrant Cap", P(0f, 0.85f, 0.4f), 0.12f, 0.12f, mBrass);
                }
                for (int i = 0; i < 2; i++)
                {
                    Cyl(g, "Cone", P(-0.5f + i, 0.25f, 0.8f), 0.16f, 0.5f, dCone);
                    Box(g, "Cone Base", P(-0.5f + i, 0.02f, 0.8f), new Vector3(0.45f, 0.04f, 0.45f), dCone, false);
                }
                break;
        }
        return true;
    }

    static bool WallKit(Transform root, Vector3 at, Vector3 n, float groundY, System.Random rng)
    {
        float R() => (float)rng.NextDouble();
        var rot = Quaternion.LookRotation(n);
        int kind = rng.Next(0, 4);
        Vector3 size = kind == 0 ? new Vector3(1f, 0.8f, 0.7f) : kind == 1 ? new Vector3(0.4f, 0.4f, 0.5f) : kind == 2 ? new Vector3(0.6f, 0.5f, 0.45f) : new Vector3(1.8f, 0.9f, 0.3f);
        Vector3 c = at + n * (size.z * 0.5f + 0.03f);
        if (Physics.CheckBox(c, size * 0.5f, rot, DetailMask, QueryTriggerInteraction.Ignore)) return false;
        var g = Group(root, "Wall Kit");
        g.position = at;
        g.rotation = rot;
        Vector3 P(float x, float y, float z) => g.TransformPoint(new Vector3(x, y, z));
        Vector3 E = new Vector3(0f, g.eulerAngles.y, 0f);
        switch (kind)
        {
            case 0: // AC unit with fan grille, pipes and drip hose (Tools/models/ac_unit.py; its front is -Z, this slot faces +Z)
                PropModel("ac_unit_gen.bbmodel", g, P(0f, 0f, 0.36f), g.rotation * Quaternion.Euler(0f, 180f, 0f));
                break;
            case 1: // vertical copper downpipe to the ground
            {
                float h = at.y - groundY;
                if (h < 1.5f) return false;
                Cyl(g, "Downpipe", new Vector3(c.x, groundY + h * 0.5f + 0.3f, c.z), 0.12f, h + 0.6f, copperPipe);
                for (float y = groundY + 1f; y < at.y; y += 2.2f)
                    Box(g, "Pipe Clamp", new Vector3(c.x, y, c.z) - n * 0.05f, new Vector3(0.34f, 0.08f, 0.3f), mDarkMetal, false, false, E);
                break;
            }
            case 2: // caged wall lamp (warm, no real light — cheap)
                Box(g, "Lamp Arm", P(0f, 0.3f, 0.25f), new Vector3(0.08f, 0.08f, 0.5f), mDarkMetal, false, false, E);
                NoShadow(Box(g, "Lamp", P(0f, 0.1f, 0.45f), new Vector3(0.26f, 0.3f, 0.26f), dLantern, false, false, E));
                Box(g, "Lamp Hood", P(0f, 0.3f, 0.45f), new Vector3(0.38f, 0.06f, 0.38f), mDarkMetal, false, false, E);
                break;
            default: // electrical panel + conduit
                Box(g, "Panel", P(0f, 0f, 0.15f), new Vector3(0.9f, 0.9f, 0.3f), mDarkMetal, false, false, E);
                Box(g, "Panel Stripe", P(0f, 0.3f, 0.31f), new Vector3(0.7f, 0.08f, 0.02f), mHazard, false, false, E);
                Box(g, "Conduit", P(0.6f, 0f, 0.08f), new Vector3(1.2f + R() * 3f, 0.1f, 0.1f), dGrille, false, false, E);
                break;
        }
        return true;
    }

    // sagging power / lantern cable across a street between two walls
    static bool Cable(Transform root, Vector3 ground, System.Random rng)
    {
        float R() => (float)rng.NextDouble();
        Vector3 p = ground + Vector3.up * (6.5f + R() * 5f);
        if (Physics.CheckSphere(p, 0.4f, DetailMask, QueryTriggerInteraction.Ignore)) return false;
        Vector3 axis = R() < 0.5f ? Vector3.right : Vector3.forward;
        if (!Physics.Raycast(p, axis, out var a, 28f, DetailMask, QueryTriggerInteraction.Ignore)) return false;
        if (!Physics.Raycast(p, -axis, out var b, 28f, DetailMask, QueryTriggerInteraction.Ignore)) return false;
        float span = (a.point - b.point).magnitude;
        if (span < 6f || span > 32f || Mathf.Abs(a.normal.y) > 0.2f || Mathf.Abs(b.normal.y) > 0.2f) return false;
        var g = Group(root, "Cable");
        float sag = span * (0.06f + R() * 0.05f);
        const int segs = 7;
        bool lanterns = R() < 0.4f;
        Vector3 prev = b.point;
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector3 q = Vector3.Lerp(b.point, a.point, t) + Vector3.down * (4f * sag * t * (1f - t));
            Vector3 d = q - prev;
            var seg = Box(g, "Wire", (prev + q) * 0.5f, new Vector3(0.05f, 0.05f, d.magnitude + 0.04f), dCable, false, false, Quaternion.LookRotation(d).eulerAngles);
            NoShadow(seg);
            if (lanterns && i < segs)
            {
                NoShadow(Box(g, "Cable Lantern", q + Vector3.down * 0.35f, new Vector3(0.22f, 0.32f, 0.22f), dLantern, false));
                NoShadow(Box(g, "Lantern Cord", q + Vector3.down * 0.08f, new Vector3(0.02f, 0.16f, 0.02f), dCable, false));
            }
            prev = q;
        }
        return true;
    }
}
