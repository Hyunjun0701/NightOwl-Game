using NightOwl;
using UnityEngine;
using UnityEngine.Rendering;

// Polish pass for Sector 7: rooftop life on the walkable roofs, shopfront awnings on the outer district
// ground floors and lit breach gates. Props hug edges / walls so the fighting space stays open.
public static partial class NightOwlArenaBuilder
{
    // Walkable roof: billboard on scaffolding over the street edge, vent rows, a rooftop shack with a
    // neon sign, satellite dishes, fenced edges and a string of lanterns across the deck.
    // the player's home deck: helipad, cargo stack, antenna masts and edge neon so the roof reads as a base
    static void HQDeckDress(Transform root)
    {
        var deck = Group(root, "HQ Deck Dress");
        Vector3 hp = new Vector3(-38f, RoofY, -35.5f);
        Cyl(deck, "Helipad", hp + Vector3.up * 0.03f, 3.3f, 0.05f, mDarkMetal);
        Ring(deck, "Helipad Ring", hp + Vector3.up * 0.07f, 3.05f, 0.08f, nAmber, 28, 0.7f);
        NoShadow(Box(deck, "Helipad H L", hp + new Vector3(-0.7f, 0.08f, 0f), new Vector3(0.22f, 0.02f, 2.2f), nAmber, false));
        NoShadow(Box(deck, "Helipad H R", hp + new Vector3(0.7f, 0.08f, 0f), new Vector3(0.22f, 0.02f, 2.2f), nAmber, false));
        NoShadow(Box(deck, "Helipad H M", hp + new Vector3(0f, 0.08f, 0f), new Vector3(1.4f, 0.02f, 0.22f), nAmber, false));
        var red = Lit("Container0", new Color(0.35f, 0.08f, 0.06f), 0.6f, 0.4f);
        var blue = Lit("Container1", new Color(0.06f, 0.18f, 0.3f), 0.6f, 0.4f);
        Vector3 cp = new Vector3(-13.2f, RoofY, -39.6f);
        Box(geo, "HQ Container", cp + Vector3.up * 1.3f, new Vector3(2.5f, 2.6f, 5.8f), red);
        Box(geo, "HQ Container Top", cp + new Vector3(0.15f, 3.9f, 0.6f), new Vector3(2.5f, 2.6f, 5.8f), blue);
        for (int k = -2; k <= 2; k++)
            Box(dress, "Container Rib", cp + new Vector3(-1.27f, 1.3f, k * 1.2f), new Vector3(0.06f, 2.5f, 0.12f), mDarkMetal, false);
        NoShadow(Box(dress, "Container Tag", cp + new Vector3(-1.29f, 2.0f, 0f), new Vector3(0.03f, 0.35f, 2.2f), nCyanSoft, false));
        foreach (var mp in new[] { new Vector3(-43f, RoofY, -33f), new Vector3(-43f, RoofY, -43f) })
        {
            Cyl(deck, "Antenna Mast", mp + Vector3.up * 4.5f, 0.14f, 9f, mDarkMetal);
            Box(deck, "Antenna Cross", mp + Vector3.up * 7.5f, new Vector3(1.6f, 0.08f, 0.08f), mDarkMetal, false);
            NoShadow(Box(deck, "Antenna Beacon", mp + Vector3.up * 9.1f, new Vector3(0.25f, 0.25f, 0.25f), nRed, false));
        }
        NoShadow(Box(deck, "Deck Edge Neon", new Vector3(-27.5f, RoofY + 0.04f, -32.35f), new Vector3(32f, 0.03f, 0.08f), nCyan, false));
        for (int i = 0; i < 6; i++)
            NoShadow(Box(deck, "Lift Hazard", new Vector3(-16f + (i - 2.5f) * 0.6f, RoofY + 0.03f, -36.2f), new Vector3(0.3f, 0.02f, 1f), i % 2 == 0 ? nAmber : mDarkMetal, false, false, new Vector3(0f, 45f, 0f)));
    }

    // footprint of the player's HQ deck (CityHQ / HQDeckDress): the helipad, screens, kiosk and deck edge live here
    static bool OnHqDeck(Vector3 p) => p.x > -44f && p.x < -11f && p.z > -45f && p.z < -31f;

    static void RooftopDress(Transform root, Vector3 min, Vector3 max, float h, int seed)
    {
        var rng = new System.Random(seed * 31 + 7);
        float R() => (float)rng.NextDouble();
        Vector3 c = (min + max) * 0.5f;
        Vector3 ext = (max - min) * 0.5f;
        if (ext.x < 5f || ext.z < 5f) return;
        var g = Group(root, "Rooftop Life");
        // pick the long edge that faces away from the map centre for the big billboard
        bool alongX = ext.x >= ext.z;
        Vector3 outward = alongX ? new Vector3(0f, 0f, Mathf.Sign(c.z == 0 ? 1f : c.z)) : new Vector3(Mathf.Sign(c.x == 0 ? 1f : c.x), 0f, 0f);
        Vector3 along = alongX ? Vector3.right : Vector3.forward;
        float halfLong = alongX ? ext.x : ext.z, halfShort = alongX ? ext.z : ext.x;
        // --- billboard on scaffolding, set back 1 m from the outer edge (walk under it)
        // (not on the HQ roof: there it stood in the HQ screen wall and buried the sign under an ad)
        if (!OnHqDeck(c + outward * (halfShort - 1f)))
        {
            float bw = Mathf.Min(halfLong * 1.2f, 14f), bh = bw * 0.5f;
            Vector3 bp = c + outward * (halfShort - 1f) + Vector3.up * (h + 3.2f + bh * 0.5f);
            var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(bb.GetComponent<Collider>());
            bb.name = "Roof Billboard";
            bb.transform.SetParent(g, false);
            bb.transform.position = bp + outward * 0.08f;
            bb.transform.rotation = Quaternion.LookRotation(-outward);
            bb.transform.localScale = new Vector3(bw, bh, 1f);
            bb.GetComponent<Renderer>().sharedMaterial = AdMat();
            NoShadow(bb);
            // back face shows another ad to the roof
            var back = Object.Instantiate(bb, g);
            back.transform.position = bp - outward * 0.08f;
            back.transform.rotation = Quaternion.LookRotation(outward);
            back.GetComponent<Renderer>().sharedMaterial = AdMat();
            Box(g, "Billboard Frame", bp + Vector3.up * (bh * 0.5f + 0.1f), Scale3(along, bw + 0.3f, 0.2f, 0.3f, outward), mDarkMetal, false);
            Box(g, "Billboard Frame", bp - Vector3.up * (bh * 0.5f + 0.1f), Scale3(along, bw + 0.3f, 0.2f, 0.3f, outward), mDarkMetal, false);
            foreach (float s in new[] { -0.4f, 0.4f })
            {
                Vector3 leg = bp + along * bw * s;
                Box(g, "Billboard Leg", new Vector3(leg.x, h + (bp.y - h) * 0.5f, leg.z), new Vector3(0.22f, bp.y - h, 0.22f), mDarkMetal, false);
                Box(g, "Billboard Brace", new Vector3(leg.x, h + 1.6f, leg.z) - outward * 0.9f, Scale3(outward, 1.9f, 0.12f, 0.12f, along), mDarkMetal, false);
            }
            // floodlights washing the board
            foreach (float s in new[] { -0.3f, 0.3f })
                NoShadow(Box(g, "Flood Lamp", bp + along * bw * s - Vector3.up * (bh * 0.5f + 0.35f) + outward * 0.4f, Vector3.one * 0.3f, nWhite, false));
        }
        // --- vent row along the opposite edge
        int vents = Mathf.Clamp(Mathf.FloorToInt(halfLong / 2.5f), 2, 7);
        for (int k = 0; k < vents; k++)
        {
            float t = (k + 0.5f) / vents * 2f - 1f;
            Vector3 vp = c - outward * (halfShort - 1.4f) + along * t * (halfLong - 2f);
            Kit(k % 3 == 0 ? "Prop_Vent_Big" : k % 3 == 1 ? "Prop_Vent_Wide" : "Prop_Vent_Small", g, new Vector3(vp.x, h, vp.z), Yaw(outward), 1.3f, seed + k);
        }
        // --- rooftop shack (stairwell) with a neon sign, in a corner
        {
            Vector3 corner = c - outward * (halfShort - 2.2f) + along * (halfLong - 2.4f);
            Box(g, "Roof Shack", corner + Vector3.up * (h + 1.4f), Scale3(along, 3.2f, 2.8f, 2.8f, outward), mPanel, true);
            Box(g, "Shack Roof", corner + Vector3.up * (h + 2.9f), Scale3(along, 3.6f, 0.2f, 3.2f, outward), mDarkMetal, false);
            var col = NeonPalette[rng.Next(NeonPalette.Length)];
            NoShadow(Box(g, "Shack Door Light", corner + outward * 1.42f + Vector3.up * (h + 2.4f), Scale3(along, 1.2f, 0.1f, 0.05f, outward), Neon("SignNeonShack" + System.Array.IndexOf(NeonPalette, col), col, 3f), false));
            var sign = Group(g, "Shack Sign");
            sign.position = corner + outward * 1.45f + Vector3.up * (h + 3.6f);
            sign.rotation = Quaternion.LookRotation(outward);
            SignText(sign, BladeWords[rng.Next(BladeWords.Length)], Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 9f, col, krFont);
        }
        // --- satellite dishes
        int dishes = 1 + rng.Next(3);
        for (int k = 0; k < dishes; k++)
        {
            Vector3 dp = c + along * (R() - 0.5f) * halfLong * 1.4f - outward * (halfShort - 0.9f) + Vector3.up * h;
            Box(g, "Dish Mast", dp + Vector3.up * 0.8f, new Vector3(0.1f, 1.6f, 0.1f), mDarkMetal, false);
            var dish = Cyl(g, "Dish", dp + Vector3.up * 1.7f, 0.7f, 0.08f, mPanel, false, new Vector3(-55f, R() * 360f, 0f));
            NoShadow(dish);
        }
        // --- fence rails along the two short edges (not the long edges: you can still drop to the street)
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 e = c + along * s * (halfLong - 0.2f);
            int segs = Mathf.Max(1, Mathf.FloorToInt(halfShort * 2f / 2f));
            for (int k = 0; k < segs; k++)
            {
                float t = (k + 0.5f) / segs * 2f - 1f;
                Kit("Prop_Rail_2", g, new Vector3(e.x, h, e.z) + outward * t * (halfShort - 0.5f), Yaw(along * s), 1f, seed);
            }
        }
        // --- lantern string across the deck
        Vector3 la = c + along * (halfLong - 1f) + outward * (halfShort - 1.5f) + Vector3.up * (h + 3.6f);
        Vector3 lb = c - along * (halfLong - 1f) - outward * (halfShort - 1.5f) + Vector3.up * (h + 3.6f);
        Lanterns(g, la, lb, 1f, seed);
        // --- crate / barrel clusters at corners
        Kit("Prop_Crate4", g, c + along * (halfLong - 1.3f) - outward * (halfShort - 1.3f) + Vector3.up * (h + 0.56f), R() * 90f, 1f, seed);
        Kit("Prop_Barrel_Large", g, c - along * (halfLong - 1.2f) + outward * (halfShort - 2.5f) + Vector3.up * h, 0f, 1.3f, seed);
    }

    // Ground floors of dressed outer blocks: fabric awnings + a hanging shop sign over every other bay
    static void ShopfrontAwnings(Transform root, Vector3 a, Vector3 b, Vector3 n, float y0, int seed)
    {
        Vector3 along = (b - a).normalized;
        float len = Vector3.Distance(a, b);
        int bays = Mathf.FloorToInt(len / 4f);
        var rng = new System.Random(seed);
        for (int i = 0; i < bays; i++)
        {
            if (rng.NextDouble() < 0.35) continue;
            Vector3 p = a + along * (i * 4f + 2f + (len - bays * 4f) * 0.5f) + Vector3.up * y0;
            int ci = rng.Next(StallColors.Length);
            var awn = Mat("Awning" + ci, "Standard", m => { m.color = StallColors[ci] * 0.45f; m.SetFloat("_Glossiness", 0.2f); });
            var awning = Box(root, "Awning", p + n * 1.1f + Vector3.up * 3.05f, new Vector3(3.4f, 0.1f, 1.6f), awn, false, false, Quaternion.LookRotation(n).eulerAngles + new Vector3(12f, 0f, 0f));
            NoShadow(awning);
            var col = StallColors[ci];
            NoShadow(Box(root, "Awning Neon", p + n * 1.9f + Vector3.up * 2.88f, Scale3(along, 3.4f, 0.05f, 0.05f, n), Neon("StallNeon" + ci, col, 3f), false));
            if (rng.NextDouble() < 0.6)
            {
                var sg = Group(root, "Shop Sign");
                sg.position = p + n * 0.25f + Vector3.up * 3.8f;
                sg.rotation = Quaternion.LookRotation(n);
                NoShadow(Box(sg, "Sign Board", sg.position, Scale3(along, 3.2f, 0.9f, 0.12f, n), mDarkMetal, false));
                SignText(sg, BladeWords[rng.Next(BladeWords.Length)], new Vector3(0f, 0f, 0.08f), Quaternion.Euler(0f, 180f, 0f), 8f, col, krFont);
            }
        }
    }

    // Outer breaches: floodlit gate frame, warning beacons and a big hazard sign so the edge reads at night
    static void BreachLights()
    {
        for (int g = 0; g < 4; g++)
        {
            var root = Group(districts, "Breach Lights " + "NESW"[g]);
            Vector3 gate = Rot(new Vector3(0f, 0f, OuterHalf - 3f), g);
            Vector3 inward = Rot(Vector3.back, g), across = Rot(Vector3.right, g);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 post = gate + across * s * 7.5f + inward * 3f;
                Box(root, "Flood Mast", post + Vector3.up * 5f, new Vector3(0.3f, 10f, 0.3f), mDarkMetal, false);
                NoShadow(Box(root, "Flood Head", post + Vector3.up * 10.1f + inward * 0.3f, new Vector3(1.4f, 0.5f, 0.5f), nWhite, false));
                NoShadow(Box(root, "Warning Beacon", post + Vector3.up * 10.6f, Vector3.one * 0.4f, nRed, false));
            }
            AddLight("Breach Flood " + g, gate + inward * 9f + Vector3.up * 8f, new Color(1f, 0.85f, 0.7f), 26f, 1.4f, LightShadows.None);
            var sign = Group(root, "Breach Sign");
            sign.position = gate + inward * 1.2f + Vector3.up * 11.5f;
            sign.rotation = Quaternion.LookRotation(inward);
            NoShadow(Box(sign, "Sign Board", sign.position, Scale3(across, 12f, 2.2f, 0.2f, inward), mDarkMetal, false));
            NoShadow(Box(sign, "Sign Hazard", sign.position - Vector3.up * 1.2f, Scale3(across, 12f, 0.25f, 0.22f, inward), mHazard, false));
            SignText(sign, "警告 // 외곽 봉쇄 구역", new Vector3(0f, 0f, 0.12f), Quaternion.Euler(0f, 180f, 0f), 10f, new Color(1f, 0.35f, 0.2f), krFont);
        }
    }

    // Terrace retaining walls: shops dug into the hillside at street level, ad posters on the tall walls,
    // laundry lines strung over the terrace tops.
    static void TerraceWallDress(Transform root, float s, float xin, float zs, float ze, float h, int g, int t)
    {
        Vector3 n = Rot(new Vector3(-s, 0f, 0f), g);
        Vector3 a = Rot(new Vector3(s * xin, 0f, zs + 2f), g), b = Rot(new Vector3(s * xin, 0f, ze - 8f), g);
        ShopfrontAwnings(root, a, b, n, 0f, g * 97 + t * 13 + (s > 0 ? 5 : 0));
        Vector3 along = (b - a).normalized;
        float len = Vector3.Distance(a, b);
        int k = 0;
        for (float u = 2f; u < len - 1f; u += 4f, k++)
        {
            if ((k + t) % 3 == 0) continue;
            var win = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(win.GetComponent<Collider>());
            win.name = "Shop Window";
            win.transform.SetParent(root, false);
            win.transform.position = a + along * u + n * 0.04f + Vector3.up * 1.4f;
            win.transform.rotation = Quaternion.LookRotation(-n);
            win.transform.localScale = new Vector3(3f, 2.1f, 1f);
            win.GetComponent<Renderer>().sharedMaterial = facadeMat;
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Seed", 700f + k + t * 31f);
            mpb.SetFloat("_Density", 0.95f);
            win.GetComponent<Renderer>().SetPropertyBlock(mpb);
            NoShadow(win);
        }
        if (h >= 6f)
        {
            for (float u = 6f; u < len - 4f; u += 14f)
            {
                var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(bb.GetComponent<Collider>());
                bb.name = "Wall Poster";
                bb.transform.SetParent(root, false);
                bb.transform.position = a + along * u + n * 0.06f + Vector3.up * (4.4f + (h - 6f) * 0.45f);
                bb.transform.rotation = Quaternion.LookRotation(-n);
                bb.transform.localScale = new Vector3(4.4f, 2.2f, 1f);
                bb.GetComponent<Renderer>().sharedMaterial = AdMat();
                NoShadow(bb);
            }
        }
        for (float z = zs + 8f; z < ze - 6f; z += 16f)
        {
            Vector3 la = Rot(new Vector3(s * (xin + 6f), h + 3.2f, z), g), lb = Rot(new Vector3(s * (xin + 22f), h + 3.4f, z + 2f), g);
            Laundry(root, la, lb, t * 11 + (int)z);
        }
    }

    static readonly Color[] ClothColors = { new Color(0.7f, 0.15f, 0.15f), new Color(0.85f, 0.8f, 0.7f), new Color(0.2f, 0.35f, 0.6f), new Color(0.75f, 0.6f, 0.2f), new Color(0.3f, 0.5f, 0.35f), new Color(0.6f, 0.3f, 0.55f) };

    static void Laundry(Transform parent, Vector3 a, Vector3 b, int seed)
    {
        var root = Group(parent, "Laundry Line");
        var rng = new System.Random(seed);
        const int N = 10;
        Vector3 prev = a;
        for (int i = 1; i <= N; i++)
        {
            float t = i / (float)N;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.6f;
            Vector3 d = p - prev;
            NoShadow(Box(root, "Wire", (p + prev) * 0.5f, new Vector3(0.02f, 0.02f, d.magnitude), mDarkMetal, false, false, Quaternion.LookRotation(d).eulerAngles));
            if (i < N && rng.NextDouble() < 0.75)
            {
                int ci = rng.Next(ClothColors.Length);
                float cw = 0.5f + (float)rng.NextDouble() * 0.5f, ch = 0.5f + (float)rng.NextDouble() * 0.6f;
                NoShadow(Box(root, "Cloth", p + Vector3.down * ch * 0.5f, new Vector3(cw, ch, 0.03f), Lit("D_Cloth" + ci, ClothColors[ci], 0f, 0.15f), false, false, Quaternion.LookRotation(Vector3.Cross(d, Vector3.up)).eulerAngles));
            }
            prev = p;
        }
    }

    // Night-market pockets: any big empty patch of street-level ground in the outer band (rail yard,
    // docks, lots) gets a cluster of stalls around a lamp, a lantern ring and crates. Boulevards and the
    // breach approaches stay clear for the horde.
    static void NightMarketPockets()
    {
        Physics.SyncTransforms();
        var root = Group(districts, "Night Market Pockets");
        var rng = new System.Random(4077);
        float R() => (float)rng.NextDouble();
        var placed = new System.Collections.Generic.List<Vector3>();
        int n = 0;
        for (int attempt = 0; attempt < 4000 && n < 46; attempt++)
        {
            var c = new Vector3((R() * 2f - 1f) * (OuterHalf - 12f), 0f, (R() * 2f - 1f) * (OuterHalf - 12f));
            if (Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.z)) < BandIn + 8f) continue;
            if (Mathf.Abs(c.x) < 14f || Mathf.Abs(c.z) < 14f) continue;
            bool near = false;
            foreach (var q in placed) if ((q - c).sqrMagnitude < 26f * 26f) { near = true; break; }
            if (near) continue;
            if (!Physics.Raycast(c + Vector3.up * 40f, Vector3.down, out var gh, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(gh.point.y) > 0.35f || gh.normal.y < 0.97f) continue;
            if (Physics.CheckBox(gh.point + Vector3.up * 2f, new Vector3(7f, 1.8f, 7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            c = gh.point;
            placed.Add(c);
            var g = Group(root, "Pocket");
            float yaw0 = R() * 360f;
            int stalls = 2 + rng.Next(2);
            for (int k = 0; k < stalls; k++)
            {
                float a = (yaw0 + k * 360f / stalls) * Mathf.Deg2Rad;
                Vector3 sp = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 4.2f;
                Stall(g, sp, yaw0 + k * 360f / stalls + 180f, rng.Next(20));
            }
            Lamp(g, c, Vector3.forward);
            // lantern ring from the lamp to the stalls
            for (int k = 0; k < stalls; k++)
            {
                float a = (yaw0 + k * 360f / stalls + 180f / stalls) * Mathf.Deg2Rad;
                Lanterns(g, c + Vector3.up * 6.6f, c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 6.5f + Vector3.up * 3.2f, 0.6f, rng.Next(100));
            }
            Kit("Prop_Crate4", g, c + new Vector3(2.2f, 0.56f, -2.4f), R() * 90f, 1f, n);
            Kit("Prop_Barrel_Large", g, c + new Vector3(-2.3f, 0f, 2.1f), 0f, 1.3f, n);
            if (R() < 0.5f) Vending(g, c + new Vector3(0f, 0f, -5.5f), 0f, rng.Next(8));
            n++;
        }
        Debug.Log($"[NightOwl] Night market pockets: {n}");
    }

    // Whole-city static merge: thousands of small dressing renderers (lanterns, stalls, kit trims, signs'
    // boards...) are folded into one mesh per (48 m cell, material, shadow mode). Anything the runtime
    // animates or looks up by name, text, and renderers carrying a per-object property block (facade
    // seeds) are left alone; colliders always stay on their original objects.
    static readonly string[] MergeSkip = { "Beacon", "Blast Door", "Crane Trolley", "Gear Rotor", "Monorail", "Prop_Fan", "Sign Text", "Label", "Train", "Door Slab", "Holo",
        // model props stay instances of their shared mesh (merging copies every vertex into the scene file)
        "Prop_Crate", "Prop_Barrel_Large", "Prop_Computer", "TrashCan", "ExplosiveBarrel", "VendingMachine", "vending_machine", "Hydrant", "craft_", "monorail_train" };

    static bool SkipMerge(Transform t)
    {
        for (var x = t; x != null; x = x.parent)
            foreach (var k in MergeSkip)
                if (x.name.Contains(k)) return true;
        return false;
    }

    static void MergeCityStatic(Transform root, float cell)
    {
        var groups = new System.Collections.Generic.Dictionary<(int, int, Material, bool), System.Collections.Generic.List<CombineInstance>>();
        int before = 0, kept = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || mf.sharedMesh == null || !r.enabled) continue;
            if (mf.GetComponent<TMPro.TMP_Text>() != null || r.HasPropertyBlock() || SkipMerge(mf.transform) || !mf.sharedMesh.isReadable && mf.sharedMesh.name.Length == 0) { kept++; continue; }
            var mats = r.sharedMaterials;
            if (mats.Length < mf.sharedMesh.subMeshCount) { kept++; continue; }
            Vector3 c = r.bounds.center;
            bool shadows = r.shadowCastingMode != ShadowCastingMode.Off;
            for (int k = 0; k < mf.sharedMesh.subMeshCount; k++)
            {
                if (mats[k] == null) continue;
                var key = (Mathf.FloorToInt(c.x / cell), Mathf.FloorToInt(c.z / cell), mats[k], shadows);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new System.Collections.Generic.List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = k, transform = mf.transform.localToWorldMatrix });
            }
            Object.DestroyImmediate(r);
            Object.DestroyImmediate(mf);
            before++;
        }
        var merged = Group(root, "Merged Static");
        int count = 0;
        foreach (var kv in groups)
        {
            var all = kv.Value;
            for (int start = 0; start < all.Count; start += 3000)
            {
                var part = all.GetRange(start, Mathf.Min(3000, all.Count - start));
                var mesh = new Mesh { name = $"CS_{kv.Key.Item1}_{kv.Key.Item2}_{kv.Key.Item3.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(part.ToArray(), true, true);
                mesh.uv2 = null;
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(merged, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Item3;
                mr.shadowCastingMode = kv.Key.Item4 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                count++;
            }
        }
        Debug.Log($"[NightOwl] City static merge: {before} renderers -> {count} (kept separate: {kept})");
    }
}
