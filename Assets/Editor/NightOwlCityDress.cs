using System.Collections.Generic;
using NightOwl;
using UnityEngine;
using UnityEngine.Rendering;

// Brings the outer districts up to the inner city's finish: the plain blockout boxes get the same
// Quaternius facade kit on their street floors, window-shader bodies with per-building variation,
// crowns and blade signs, and every dressed face gets a paved sidewalk with a curb.
public static partial class NightOwlArenaBuilder
{
    static Material dPavement, dCurb;

    static void DistrictDress()
    {
        dPavement = Tri("D_Pavement", Shader.Find("NightOwl/Triplanar PBR"), new[] { "PavingStones130", "Concrete" }, new Color(0.5f, 0.48f, 0.46f), 1.6f, 0.2f, 0f, 0.7f, Color.black, 4f, 0.01f);
        dCurb = Lit("D_Curb", new Color(0.3f, 0.3f, 0.31f), 0f, 0.3f);
        Physics.SyncTransforms();
        var targets = new List<Transform>();
        foreach (var t in districts.GetComponentsInChildren<Transform>(true))
            if (t.name == "Corner Block" || t.name == "Band Block" || t.name == "Wall Tower" || t.name == "Ruined Tower" || t.name == "Boiler Hall" || t.name == "Warehouse" || t.name == "Infill Block")
                targets.Add(t);
        var root = Group(districts, "District Dressing");
        int faces = 0, modules = 0, seed = 11;
        foreach (var t in targets)
        {
            var bc = t.GetComponent<BoxCollider>();
            if (bc == null) continue;
            float yaw = t.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Round(yaw / 90f) * 90f)) > 1f) continue;   // only axis-aligned blocks
            if (bc.bounds.size.y < 6f || Mathf.Min(bc.bounds.size.x, bc.bounds.size.z) < 6f) continue;
            seed += 7;
            bool hall = t.name == "Boiler Hall" || t.name == "Warehouse";
            bool tower = !hall;

            // the kit wall sits on the collider line: towers step their visual body 0.8 m back,
            // halls keep their brick body and grow the collider 0.8 m out to cover the kit instead
            Vector3 ls = t.localScale;
            if (ls.x > 3f && ls.z > 3f)
            {
                if (tower)
                {
                    t.localScale = new Vector3(ls.x - 1.6f, ls.y, ls.z - 1.6f);
                    bc.size = new Vector3(ls.x / (ls.x - 1.6f), 1f, ls.z / (ls.z - 1.6f));
                }
                else bc.size = new Vector3((ls.x + 1.6f) / ls.x, 1f, (ls.z + 1.6f) / ls.z);
            }
            Physics.SyncTransforms();
            Bounds b = bc.bounds;
            var r = t.GetComponent<Renderer>();
            if (tower && r != null)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", seed * 2.3f);
                mpb.SetFloat("_Density", 0.18f + (seed % 5) * 0.06f);
                mpb.SetFloat("_Pal", seed % 3);   // the kit palette DistrictFacadeRow uses below
                r.SetPropertyBlock(mpb);
            }

            Vector3 min = b.min, max = b.max;
            float y0 = min.y;
            var sides = new[]
            {
                (new Vector3(min.x, y0, min.z), new Vector3(max.x, y0, min.z), Vector3.back),
                (new Vector3(max.x, y0, min.z), new Vector3(max.x, y0, max.z), Vector3.right),
                (new Vector3(max.x, y0, max.z), new Vector3(min.x, y0, max.z), Vector3.forward),
                (new Vector3(min.x, y0, max.z), new Vector3(min.x, y0, min.z), Vector3.left),
            };
            int floors = hall ? Mathf.Clamp(Mathf.FloorToInt(b.size.y / 3f) - 1, 2, 3) : 2;
            int s = 0;
            foreach (var (p0, p1, n) in sides)
            {
                s++;
                Vector3 mid = (p0 + p1) * 0.5f;
                if (Mathf.Abs(mid.x) > OuterHalf - 5f || Mathf.Abs(mid.z) > OuterHalf - 5f) continue;
                // a face pressed against something (another block, a wall) is never seen
                if (Physics.Raycast(mid + Vector3.up * 1.5f + n * 0.3f, n, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float len = Vector3.Distance(p0, p1);
                Vector3 along = (p1 - p0).normalized;
                bool blade = tower && len > 10f;
                Vector3 fp = mid + along * ((seed % 3) - 1) * len * 0.25f;
                int placed = DistrictFacadeRow(root, p0, p1, n, floors, seed + s * 3, y0, seed % 3, blade ? fp : (Vector3?)null);
                if (placed == 0) continue;
                ShopfrontAwnings(root, p0, p1, n, y0, seed * 13 + s);
                modules += placed;
                faces++;
                // sidewalk + curb in front of the dressed face (visual only, flush with the ground)
                Vector3 walkSize = Mathf.Abs(n.x) > 0.5f ? new Vector3(3.2f, 0.03f, len + 3.2f) : new Vector3(len + 3.2f, 0.03f, 3.2f);
                NoShadow(Box(root, "Sidewalk", mid + n * 1.6f + Vector3.up * 0.018f, walkSize, dPavement, false));
                Vector3 curbSize = Mathf.Abs(n.x) > 0.5f ? new Vector3(0.3f, 0.12f, len + 3.2f) : new Vector3(len + 3.2f, 0.12f, 0.3f);
                NoShadow(Box(root, "Curb", mid + n * 3.25f + Vector3.up * 0.06f, curbSize, dCurb, false));
                // neon blade sign on the tower faces, hanging over the sidewalk
                if (blade)
                {
                    int w = (seed + s * 5) % BladeWords.Length;
                    BladeSign(root, fp + n * 1.4f + Vector3.up * (3.4f + (seed % 3) * 0.5f), along, BladeWords[w], NeonPalette[w % NeonPalette.Length]);
                }
            }
            if (tower && b.size.y > 18f && t.name != "Ruined Tower")
                TowerCrown(root, new Vector3(b.center.x, 0f, b.center.z), b.size, b.max.y, seed);
            // corner pilasters tie the kit rows together
            if (tower)
                foreach (var corner in new[] { min, new Vector3(max.x, y0, min.z), new Vector3(max.x, y0, max.z), new Vector3(min.x, y0, max.z) })
                    FacadeCorner(root, corner, y0, Mathf.FloorToInt(Mathf.Min(b.size.y, 9f) / 3f), seed, seed % 3);
        }
        Debug.Log($"[NightOwl] District dressing: {targets.Count} blocks, {faces} faces, {modules} facade modules");
    }

    // Empty lots in the outer band get city blocks on a 30 m grid (buildings 18-22 m wide, so every
    // block keeps 8-12 m streets). Boulevards, breaches, caches and shrines stay open; about a third
    // of the lots stay empty as plazas for horde fights.
    static void DistrictInfill()
    {
        Physics.SyncTransforms();
        var root = Group(districts, "Infill");
        var rng = new System.Random(4242);
        const float Cell = 30f;
        int placed = 0, noGround = 0;
        var blockers = new Dictionary<string, int>();
        for (float x = -OuterHalf + 20f; x <= OuterHalf - 20f; x += Cell)
            for (float z = -OuterHalf + 20f; z <= OuterHalf - 20f; z += Cell)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < BandIn + 14f) continue;       // inner city + sector wall
                if (Mathf.Abs(x) < 24f || Mathf.Abs(z) < 24f) continue;                     // boulevards / breaches
                if (rng.NextDouble() < 0.34) continue;                                      // open plazas
                bool nearPoi = false;
                foreach (var p in cacheSpots) if (Mathf.Abs(p.x - x) < 22f && Mathf.Abs(p.z - z) < 22f) nearPoi = true;
                foreach (var p in shrineSpots) if (Mathf.Abs(p.x - x) < 22f && Mathf.Abs(p.z - z) < 22f) nearPoi = true;
                if (nearPoi) continue;
                float w = 18f + (float)rng.NextDouble() * 4f, d = 18f + (float)rng.NextDouble() * 4f;
                Vector3 c = new Vector3(x + ((float)rng.NextDouble() - 0.5f) * 2f, 0f, z + ((float)rng.NextDouble() - 0.5f) * 2f);
                // the whole cell must be an empty lot at street level (keeps every existing path intact)
                // only real structures block a lot; lamps, barriers and small props just get swallowed
                bool blocked = false;
                foreach (var col in Physics.OverlapBox(c + Vector3.up * 6f, new Vector3(Cell * 0.5f - 2f, 5.6f, Cell * 0.5f - 2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    var cb = col.bounds;
                    if (cb.size.x * cb.size.z > 14f || cb.size.y > 9f || col.name.Contains("Ramp"))
                    {
                        blocked = true;
                        blockers[col.name] = blockers.TryGetValue(col.name, out int bn) ? bn + 1 : 1;
                        break;
                    }
                }
                if (blocked) continue;
                if (!Physics.Raycast(c + Vector3.up * 30f, Vector3.down, out var gh, 40f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(gh.point.y) > 0.3f) { noGround++; continue; }
                float h = 12f + (float)rng.NextDouble() * (rng.NextDouble() < 0.3 ? 26f : 12f);
                Box(root, "Infill Block", c + Vector3.up * h * 0.5f, new Vector3(w, h, d), facadeMat, true, false);
                placed++;
                Physics.SyncTransforms();
            }
        var top = new List<KeyValuePair<string, int>>(blockers);
        top.Sort((a, b) => b.Value.CompareTo(a.Value));
        Debug.Log($"[NightOwl] District infill: {placed} blocks, noGround {noGround}, blockers: " + string.Join(", ", top.GetRange(0, Mathf.Min(10, top.Count))));
    }

    // Same module language as the inner city's FacadeRow, but every module checks for clearance
    // (district streets are full of pipes, cranes and containers).
    static int DistrictFacadeRow(Transform parent, Vector3 a, Vector3 b, Vector3 n, int floors, int seed, float y0, int pal, Vector3? signSpot)
    {
        Vector3 along = b - a;
        float len = along.magnitude;
        along /= len;
        int count = Mathf.FloorToInt(len / 4f);
        float margin = (len - count * 4f) * 0.5f;
        var halfExt = new Vector3(Mathf.Abs(along.x) * 1.8f + Mathf.Abs(n.x) * 0.45f, 1.2f, Mathf.Abs(along.z) * 1.8f + Mathf.Abs(n.z) * 0.45f);
        int placed = 0;
        for (int i = 0; i < count; i++)
        {
            Vector3 line = a + along * (margin + 4f * i + 2f);
            if (Physics.CheckBox(line + n * 0.7f + Vector3.up * 1.6f, halfExt, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            bool clear = signSpot.HasValue && new Vector3(signSpot.Value.x - line.x, 0f, signSpot.Value.z - line.z).sqrMagnitude < 6.25f;
            FacadeBay(parent, line, n, y0, floors, 0, i, seed, pal, "t_cornice", clear);
            placed++;
        }
        return placed;
    }

    // ------------------------------------------------------------------ outer boulevards: inner-city density
    // Every district boulevard gets the market-street treatment: stall rows on both sidewalks, vending
    // machines, lantern strings and neon banners across the road, parked wrecks. Physics checks keep the
    // props off existing structures so the district landmarks stay untouched.
    static void DistrictStreetLife()
    {
        Physics.SyncTransforms();
        var root = Group(districts, "Boulevard Street Life");
        var rng = new System.Random(8812);
        int stalls = 0, strings = 0, banners = 0;
        for (int g = 0; g < 4; g++)
        {
            for (float z = BandIn + 10f; z < BreachZ - 12f; z += 12f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    if (rng.NextDouble() < 0.3) continue;
                    Vector3 p = Rot(new Vector3(side * 13.5f, 0f, z), g);
                    if (Physics.CheckBox(p + Vector3.up * 1.4f, new Vector3(1.8f, 1.2f, 1.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (rng.NextDouble() < 0.78) { Stall(root, p, g * 90f + (side > 0 ? -90f : 90f), rng.Next(20)); stalls++; }
                    else Vending(root, p, g * 90f + (side > 0 ? -90f : 90f), rng.Next(8));
                }
                // lantern string / neon banner across the road
                if (rng.NextDouble() < 0.55)
                {
                    Vector3 a = Rot(new Vector3(-11f, 7.2f + (float)rng.NextDouble(), z + 3f), g), b = Rot(new Vector3(11f, 7.2f + (float)rng.NextDouble(), z + 4f), g);
                    Lanterns(root, a, b, 1.4f, rng.Next(100));
                    strings++;
                }
                else if (rng.NextDouble() < 0.5)
                {
                    int wIdx = rng.Next(BladeWords.Length);
                    var col = NeonPalette[rng.Next(NeonPalette.Length)];
                    StreetBanner(root, Rot(new Vector3(0f, 8f + (float)rng.NextDouble() * 2f, z + 6f), g), g * 90f, wIdx, col);
                    banners++;
                }
                if (rng.NextDouble() < 0.16)
                {
                    Vector3 hp = Rot(new Vector3((rng.NextDouble() < 0.5 ? -1f : 1f) * 5f, 0f, z + 5f), g);
                    if (!Physics.CheckBox(hp + Vector3.up, new Vector3(2.5f, 0.8f, 2.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        Hovercar(root, hp, g * 90f + rng.Next(-25, 25), rng.Next(10));
                }
            }
        }
        Debug.Log($"[NightOwl] Boulevard street life: {stalls} stalls, {strings} lantern strings, {banners} banners");
    }

    // 9 m neon banner hung across a road on two cables, the same two words on both faces
    static void StreetBanner(Transform root, Vector3 c, float yaw, int wIdx, Color col)
    {
        var ban = Group(root, "Street Banner");
        ban.position = c;
        ban.rotation = Quaternion.Euler(0f, yaw, 0f);
        NoShadow(Box(ban, "Banner Board", c, new Vector3(9f, 1.7f, 0.2f), mDarkMetal, false, false, ban.eulerAngles));
        NoShadow(Box(ban, "Banner Neon", c + Vector3.down * 0.9f, new Vector3(9f, 0.08f, 0.24f), Neon("SignNeonBanner" + System.Array.IndexOf(NeonPalette, col), col, 3.5f), false, false, ban.eulerAngles));
        string txt = BladeWords[wIdx] + "   " + BladeWords[(wIdx + 7) % BladeWords.Length];
        SignText(ban, txt, new Vector3(0f, 0f, -0.12f), Quaternion.identity, 8f, col, krFont);
        SignText(ban, txt, new Vector3(0f, 0f, 0.12f), Quaternion.Euler(0f, 180f, 0f), 8f, col, krFont);
        for (int k = -1; k <= 1; k += 2) Box(ban, "Banner Cable", c + ban.right * 4.5f * k + Vector3.up * 1.6f, new Vector3(0.04f, 1.6f, 0.04f), mDarkMetal, false, false, ban.eulerAngles);
    }

    // ------------------------------------------------------------------ the towering megacity around the map
    // A dense wall of 50-160 m facade towers just beyond the outer wall (visual only): from every street
    // the sky is framed by lit high-rises, neon edges, giant vertical signs and billboards.
    static void DistrictSkyWall()
    {
        var root = Group(city, "Sky Wall");
        var rng = new System.Random(5150);
        float R() => (float)rng.NextDouble();
        int n = 0;
        for (int g = 0; g < 4; g++)
        {
            for (float s = -OuterHalf - 20f; s < OuterHalf + 20f; s += 16f + R() * 10f)
            {
                float depth = 14f + R() * 16f, width = 12f + R() * 10f;
                float h = 50f + R() * 110f;
                float off = OuterHalf + 4f + depth * 0.5f + R() * 18f;
                Vector3 c = Rot(new Vector3(s, h * 0.5f - 2f, off), g);
                var t = Box(root, "Sky Tower", c, Rot(new Vector3(width, h, depth), g).Abs2(), facadeMat, false);
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", 3000f + n * 7.3f);
                mpb.SetFloat("_Density", 0.35f + R() * 0.3f);
                t.GetComponent<Renderer>().SetPropertyBlock(mpb);
                t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var col = NeonPalette[rng.Next(NeonPalette.Length)];
                var edge = Neon("SignNeonTower" + System.Array.IndexOf(NeonPalette, col), col, 2.6f);
                Vector3 inward = Rot(Vector3.back, g), along = Rot(Vector3.right, g);
                // neon edges on the two street-facing corners
                foreach (float sx in new[] { -1f, 1f })
                    if (R() < 0.7f)
                        NoShadow(Box(root, "Tower Edge", c + along * sx * (width * 0.5f + 0.05f) + inward * (depth * 0.5f + 0.05f), new Vector3(0.18f, h, 0.18f), edge, false));
                // setback crown
                if (R() < 0.6f)
                {
                    float ch = 8f + R() * 22f;
                    var crown = Box(root, "Sky Tower", c + Vector3.up * (h * 0.5f + ch * 0.5f), Rot(new Vector3(width * 0.62f, ch, depth * 0.62f), g).Abs2(), facadeMat, false);
                    crown.GetComponent<Renderer>().SetPropertyBlock(mpb);
                    crown.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    NoShadow(Box(root, "Beacon", c + Vector3.up * (h * 0.5f + ch + 3f), Vector3.one * 0.8f, nRed, false));
                }
                // giant vertical sign or holo billboard facing the city
                float roll = R();
                Vector3 face = c + inward * (depth * 0.5f + 0.9f);
                if (roll < 0.35f)
                    DtVerticalSign(root, face + along * (R() - 0.5f) * width * 0.5f + Vector3.up * (R() * h * 0.3f), inward, Mathf.Min(h * 0.45f, 26f), TowerWords[rng.Next(TowerWords.Length)], NeonPalette[rng.Next(NeonPalette.Length)]);
                else if (roll < 0.6f)
                {
                    var bb = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(bb.GetComponent<Collider>());
                    bb.name = "Tower Billboard";
                    bb.transform.SetParent(root, false);
                    float bw = Mathf.Min(width * 0.85f, 16f);
                    bb.transform.position = c + inward * (depth * 0.5f + 0.3f) + Vector3.up * (R() - 0.3f) * h * 0.4f;
                    bb.transform.rotation = Quaternion.LookRotation(-inward);
                    bb.transform.localScale = new Vector3(bw, bw * (0.5f + R() * 0.5f), 1f);
                    int pick = rng.Next(5);
                    bb.GetComponent<Renderer>().sharedMaterial = AdMat();
                    NoShadow(bb);
                }
                n++;
            }
        }
        Debug.Log($"[NightOwl] Sky wall towers: {n}");
    }
}

static class DressVecExt
{
    public static Vector3 Abs2(this Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
