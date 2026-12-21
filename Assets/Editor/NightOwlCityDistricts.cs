using System.Collections.Generic;
using NightOwl;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Outer districts of the Sector 7 megacity (96 m .. 240 m from the core).
// Four themed bands on the avenue axes + four corner blocks, all authored "north" (+z) and rotated per side:
//   N  Steam Foundry      boilers, smokestacks, pipe bridges, giant gears, catwalks          (steampunk)
//   E  Neon Terraces      stepped hillside slum, tiled roofs, hangul neon, lanterns          (Sanabi)
//   S  Canal Docks        flooded canal + bridges, container maze, gantry cranes
//   W  Rail Yard          tracks + train cars, elevated highway, station
//   corners               substation (tesla coils), tank farm, radio mast, scrap yards
// Every band keeps a 16 m boulevard on its axis from the inner blast gate to the outer breach (enemy route).
public static partial class NightOwlArenaBuilder
{
    const float OuterHalf = 240f;
    const float BandIn = 98f;          // district ground starts just past the inner wall
    const float BreachZ = OuterHalf - 6f;
    static Transform districts;
    static readonly List<Vector3> cacheSpots = new List<Vector3>();
    static readonly List<Vector3> shrineSpots = new List<Vector3>();

    // ------------------------------------------------------------------ helpers (authored north frame -> side g)

    static GameObject B(Transform p, string n, Vector3 c, Vector3 s, Material m, int g, bool col = true, bool walk = false, float yaw = 0f)
        => Box(p, n, Rot(c, g), s, m, col, walk, new Vector3(0f, g * 90f + yaw, 0f));

    static GameObject C(Transform p, string n, Vector3 c, float r, float h, Material m, int g, bool col = false, Vector3 euler = default)
        => Cyl(p, n, Rot(c, g), r, h, m, col, new Vector3(euler.x, euler.y + g * 90f, euler.z));

    static void Glow(Transform p, string n, Vector3 c, Vector3 s, Material m, int g, float yaw = 0f)
        => NoShadow(B(p, n, c, s, m, g, false, false, yaw));

    static Material steamBrick, rustIron, copperPipe, oldBrass, giwa, plaster, water, containerA, containerB, containerC, containerD, railSteel, sleeper, asphaltDark;

    static void DistrictMaterials()
    {
        // textured triplanar surfaces (tinted warm so the steampunk districts don't read as cyan plastic)
        var tri = Shader.Find("NightOwl/Triplanar PBR");
        steamBrick = Tri("D_SteamBrickT", tri, new[] { "Bricks076C", "Tiles107" }, new Color(0.62f, 0.42f, 0.36f), 2.2f, 0.25f, 0f, 0.7f, new Color(0.08f, 0.03f, 0.02f), 3f, 0.02f);
        rustIron = Tri("D_RustIronT", tri, new[] { "PaintedMetal016", "PaintedMetal" }, new Color(0.42f, 0.2f, 0.1f), 3f, 0.15f, 0.4f, 0.9f, new Color(0.1f, 0.05f, 0.02f), 4f, 0.015f);
        // warm metals get a faint self-glow so the night's cyan light doesn't turn them green
        Material Warm(string n, Color c, float glow) => Mat(n, "Standard", m =>
        {
            m.color = c;
            m.SetFloat("_Metallic", 0.3f);
            m.SetFloat("_Glossiness", 0.45f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });
        copperPipe = Warm("D_CopperPipe3", new Color(0.5f, 0.18f, 0.06f), 0.18f);
        oldBrass = Warm("D_OldBrass3", new Color(0.55f, 0.3f, 0.05f), 0.22f);
        giwa = Lit("D_GiwaTile", new Color(0.09f, 0.1f, 0.12f), 0.2f, 0.55f);
        plaster = Lit("D_Plaster", new Color(0.36f, 0.33f, 0.3f), 0f, 0.15f);
        water = Mat("D_Water", "Standard", m =>
        {
            m.color = new Color(0.02f, 0.07f, 0.09f);
            m.SetFloat("_Metallic", 0.2f);
            m.SetFloat("_Glossiness", 0.97f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.0f, 0.05f, 0.07f));
        });
        containerA = Tri("D_ContRedT", tri, new[] { "CorrugatedSteel005" }, new Color(0.62f, 0.16f, 0.12f), 2.4f, 0.05f, 0.4f, 0.7f, Color.black, 4f, 0.001f);
        containerB = Tri("D_ContBlueT", tri, new[] { "CorrugatedSteel005" }, new Color(0.14f, 0.28f, 0.5f), 2.4f, 0.05f, 0.4f, 0.7f, Color.black, 4f, 0.001f);
        containerC = Tri("D_ContOchreT", tri, new[] { "CorrugatedSteel005" }, new Color(0.66f, 0.46f, 0.14f), 2.4f, 0.05f, 0.4f, 0.7f, Color.black, 4f, 0.001f);
        containerD = Tri("D_ContTealT", tri, new[] { "CorrugatedSteel005" }, new Color(0.12f, 0.42f, 0.38f), 2.4f, 0.05f, 0.4f, 0.7f, Color.black, 4f, 0.001f);
        railSteel = Lit("D_RailSteel", new Color(0.5f, 0.5f, 0.52f), 0.95f, 0.8f);
        sleeper = Lit("D_Sleeper", new Color(0.12f, 0.09f, 0.07f), 0f, 0.2f);
        asphaltDark = Tri("D_AsphaltT", tri, new[] { "Asphalt026C" }, new Color(0.3f, 0.3f, 0.32f), 3f, 0.12f, 0f, 0.6f, Color.black, 4f, 0.001f);
    }

    // ================================================================== entry

    static void CityDistricts()
    {
        districts = Group(geo, "Outer Districts");
        cacheSpots.Clear();
        shrineSpots.Clear();
        DistrictMaterials();
        for (int g = 0; g < 4; g++)
        {
            Boulevard(g);
            switch (g)
            {
                case 0: Foundry(g); break;
                case 1: Terraces(g); break;
                case 2: Docks(g); break;
                default: RailYard(g); break;
            }
            BandFill(g, Group(districts, "Band Fill " + "NESW"[g]));
            Corner(g);
            OuterBreach(g);
        }
        OuterWall();
        DistrictMarkers();
    }

    // ------------------------------------------------------------------ shared: boulevard, breach, outer wall

    static void Boulevard(int g)
    {
        var root = Group(districts, "Boulevard " + "NESW"[g]);
        float mid = (BandIn + BreachZ) * 0.5f, len = BreachZ - BandIn;
        Glow(root, "Boulevard Paint", new Vector3(0f, 0.025f, mid), new Vector3(16f, 0.02f, len), asphaltDark, g);
        for (float z = BandIn + 4f; z < BreachZ - 4f; z += 7f)
            Glow(root, "Boulevard Dash", new Vector3(0f, 0.04f, z), new Vector3(0.25f, 0.02f, 3f), nAmber, g);
        foreach (float s in new[] { -1f, 1f })
        {
            Glow(root, "Boulevard Edge", new Vector3(s * 8.1f, 0.05f, mid), new Vector3(0.12f, 0.03f, len), s < 0 ? nCyanSoft : nMagenta, g);
            // hazard jersey barriers every so often (cover, never on the lane)
            for (float z = BandIn + 18f; z < BreachZ - 20f; z += 34f)
            {
                Jersey(root, "Jersey Barrier", Rot(new Vector3(s * 10.5f, 0.55f, z), g), new Vector3(1f, 1.1f, 4.5f), mConcrete, new Vector3(0f, g * 90f, 0f));
                Glow(root, "Barrier Stripe", new Vector3(s * 10.5f, 0.85f, z), new Vector3(0.46f, 0.2f, 4.52f), mHazard, g);
            }
            // tall street lamps along the boulevard
            for (float z = BandIn + 10f; z < BreachZ; z += 26f)
            {
                C(root, "Boulevard Lamp", new Vector3(s * 9.2f, 4.5f, z), 0.14f, 9f, mDarkMetal, g);
                Glow(root, "Lamp Head", new Vector3(s * 8.2f, 8.9f, z), new Vector3(2.2f, 0.14f, 0.6f), nWhite, g);
            }
        }
        // district name gantry at the inner edge
        string[] names = { "蒸気鋳造所  //  스팀 파운드리", "네온 달동네  //  NEON TERRACES", "第七埠頭  //  CANAL DOCKS", "操車場  //  RAIL YARD" };
        var sign = Group(root, "District Gantry");
        sign.position = Rot(new Vector3(0f, 10.5f, BandIn + 6f), g);
        sign.rotation = Quaternion.Euler(0f, g * 90f + 180f, 0f);
        B(root, "Gantry Beam", new Vector3(0f, 10.5f, BandIn + 6f), new Vector3(22f, 1.6f, 0.5f), mDarkMetal, g, false);
        foreach (float s in new[] { -1f, 1f }) B(root, "Gantry Post", new Vector3(s * 10.8f, 5.25f, BandIn + 6f), new Vector3(0.5f, 10.5f, 0.5f), mDarkMetal, g);
        SignText(sign, names[g], new Vector3(0f, 0f, -0.3f), Quaternion.identity, 13f, g == 1 ? NOMaterials.Magenta : NOMaterials.Amber, krFont);
        // outposts: a pair of turret pads + a supply cache spot half way out
        cacheSpots.Add(Rot(new Vector3(13f, 0.3f, 150f), g));
        cacheSpots.Add(Rot(new Vector3(-60f, 0.3f, 200f), g));
    }

    static void OuterBreach(int g)
    {
        var root = Group(districts, "Outer Breach " + "NESW"[g]);
        float z = OuterHalf;
        var gate = Group(dress, "Gate " + "NESW"[g]);
        foreach (int side in new[] { -1, 1 })
        {
            var door = new GameObject(side < 0 ? "Blast Door L" : "Blast Door R").transform;
            door.SetParent(gate, false);
            door.position = Rot(new Vector3(side * 4.5f, 6.5f, z - 1.8f), g);
            door.rotation = Quaternion.Euler(0f, g * 90f, 0f);
            // the slab keeps the collider; the look is the cube-modelled half (Tools/models/landmarks.py) riding along when NOEnvironment slides the door
            Hide(Box(door, "Door Slab", door.position, Scale(g, new Vector3(9f, 13f, 0.8f)), mPanel, true));
            PropModel(side < 0 ? "Landmarks/blast_door_L.bbmodel" : "Landmarks/blast_door_R.bbmodel", door, door.position, door.rotation);
        }
        NoShadow(Box(gate, "Frame Neon Top", Rot(new Vector3(0f, 13.2f, z - 2.4f), g), Scale(g, new Vector3(18.4f, 0.16f, 0.1f)), nRed, false));
        // torn section of the outer wall with a red hive glow behind it
        foreach (float s in new[] { -1f, 1f })
        {
            B(root, "Breach Jamb", new Vector3(s * 11f, 9f, z), new Vector3(4f, 18f, 4f), rustIron, g);
            for (int k = 0; k < 4; k++)
                B(root, "Breach Rubble", new Vector3(s * (9f + k * 1.3f), 0.6f + k * 0.2f, z - 3f - k * 1.2f), new Vector3(2.4f, 1.2f + k * 0.3f, 2f), mConcrete, g, true, false, k * 23f * s);
        }
        B(root, "Breach Lintel (broken)", new Vector3(-4f, 16.5f, z), new Vector3(14f, 3f, 4f), rustIron, g, true, false, 6f);
        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.name = "Hive Glow";
        glow.transform.SetParent(root, false);
        glow.transform.position = Rot(new Vector3(0f, 7f, z + 2.5f), g);
        glow.transform.rotation = Quaternion.Euler(0f, g * 90f, 0f);
        glow.transform.localScale = new Vector3(18f, 14f, 1f);
        glow.GetComponent<Renderer>().sharedMaterial = Mat("BreachDepth", Shader.Find("NightOwl/Hologram"), m => { m.SetColor("_Color", new Color(1f, 0.08f, 0.05f)); m.SetFloat("_Intensity", 0.9f); m.SetFloat("_Scan", 90f); m.SetFloat("_ScrollY", 0.4f); });
        NoShadow(glow);
        Glow(root, "Breach Hazard Floor", new Vector3(0f, 0.04f, z - 7f), new Vector3(18f, 0.02f, 8f), mHazard, g);
        var l = Label(root, "HIVE BREACH  //  감염 돌파구", Rot(new Vector3(0f, 20.5f, z - 2.2f), g), g * 90f + 180f, 10f, new Color(1f, 0.3f, 0.25f));
        l.font = krFont;
        AddLight("Breach Red " + g, Rot(new Vector3(0f, 6f, z - 8f), g), new Color(1f, 0.4f, 0.2f), 26f, 1.3f, LightShadows.None);
    }

    static void OuterWall()
    {
        float h = 30f;
        for (int g = 0; g < 4; g++)
            foreach (float s in new[] { -1f, 1f })
            {
                float from = 13f, to = OuterHalf + 4f;
                B(geo, "Outer Wall", new Vector3(s * (from + to) * 0.5f, h * 0.5f, OuterHalf + 2f), new Vector3(to - from, h, 3f), mWall, g);
                // buttresses + warning lights on the inside face
                for (float u = 30f; u < OuterHalf; u += 36f)
                {
                    B(geo, "Wall Buttress", new Vector3(s * u, h * 0.4f, OuterHalf - 0.5f), new Vector3(3f, h * 0.8f, 3f), mDarkMetal, g);
                    Glow(dress, "Wall Beacon", new Vector3(s * u, h * 0.8f + 0.4f, OuterHalf - 2.1f), new Vector3(0.6f, 0.6f, 0.2f), nRed, g);
                }
            }
    }

    // ================================================================== N: Steam Foundry

    static void Foundry(int g)
    {
        var root = Group(districts, "District Foundry");
        foreach (float s in new[] { -1f, 1f })
        {
            // two boiler halls per side with saw-tooth roofs, smokestacks and furnace glow
            foreach (float z in new[] { 128f, 196f })
            {
                float x = s * 46f, w = 50f, d = 44f, h = 15f;
                B(root, "Boiler Hall", new Vector3(x, h * 0.5f, z), new Vector3(w, h, d), steamBrick, g, true, true);
                for (int row = 0; row < 2; row++)
                    for (float wz = z - d * 0.5f + 3f; wz < z + d * 0.5f - 2f; wz += 4.2f)
                        Glow(root, "Hall Window", new Vector3(x - s * (w * 0.5f + 0.03f), 7f + row * 4f, wz), new Vector3(0.05f, 2f, 2.2f), (int)(wz + row) % 3 == 0 ? Neon("HallWinDark", new Color(0.25f, 0.15f, 0.1f), 0.4f) : Neon("HallWinWarm", new Color(1f, 0.55f, 0.2f), 0.8f), g);
                B(root, "Rivet Band", new Vector3(x - s * (w * 0.5f + 0.1f), 5.2f, z), new Vector3(0.25f, 0.5f, d), rustIron, g, false);
                B(root, "Rivet Band", new Vector3(x - s * (w * 0.5f + 0.1f), 13.2f, z), new Vector3(0.25f, 0.5f, d), rustIron, g, false);
                for (int k = 0; k < 5; k++)
                {
                    float zz = z - d * 0.5f + 4.4f + k * 8.8f;
                    B(root, "Sawtooth Roof", new Vector3(x, h + 2.2f, zz), new Vector3(w, 0.5f, 9.3f), rustIron, g, false, false, 0f);
                    Glow(root, "Roof Skylight", new Vector3(x, h + 3.4f, zz + 3.8f), new Vector3(w - 2f, 2.2f, 0.15f), Neon("SkylightAmber", new Color(1f, 0.55f, 0.15f), 0.9f), g);
                }
                // furnace mouths facing the boulevard
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 fm = new Vector3(x - s * (w * 0.5f + 0.05f), 2.2f, z + k * 12f);
                    Glow(root, "Furnace Mouth", fm, new Vector3(0.1f, 3.2f, 5f), Neon("FurnaceGlow", new Color(1f, 0.35f, 0.05f), 3f), g);
                    B(root, "Furnace Arch", fm + new Vector3(-s * 0.3f, 2.1f, 0f), new Vector3(0.6f, 1f, 6f), oldBrass, g, false);
                    if (k == 0)
                    {
                        var fl = new GameObject("Furnace Light").AddComponent<Light>();
                        fl.transform.SetParent(lights, false);
                        fl.transform.position = Rot(fm + new Vector3(-s * 3f, 1.5f, 0f), g);
                        fl.color = new Color(1f, 0.45f, 0.12f);
                        fl.range = 16f;
                        fl.intensity = 2.2f;
                        fl.renderMode = LightRenderMode.ForceVertex;
                    }
                }
                // smokestacks with brass bands; named tops get steam at runtime
                for (int k = 0; k < 2; k++)
                {
                    Vector3 sp = new Vector3(x + s * (k == 0 ? 12f : -8f), 0f, z + (k == 0 ? -10f : 12f));
                    float sh = 44f + k * 9f;
                    C(root, "Smokestack", sp + Vector3.up * sh * 0.5f, 2.3f, sh, steamBrick, g, true);
                    for (int b = 1; b < 5; b++) C(root, "Stack Band", sp + Vector3.up * (b * sh / 5f), 2.45f, 0.5f, oldBrass, g);
                    var top = new GameObject("Smokestack Top");
                    top.transform.SetParent(root, false);
                    top.transform.position = Rot(sp + Vector3.up * (sh + 0.5f), g);
                    Glow(root, "Stack Warning", sp + Vector3.up * (sh - 1f) + new Vector3(0f, 0f, -2.4f), new Vector3(0.5f, 0.5f, 0.2f), nRed, g);
                }
                // giant wall gear (animated at runtime by name)
                Vector3 gp = new Vector3(x - s * (w * 0.5f + 0.6f), 9f, z + 6f);
                Gear(root, gp, 5f, g, s < 0 ? 90f : -90f);
            }
            // overhead pipe bridges across the boulevard, catwalk between the halls
            foreach (float z in new[] { 112f, 162f, 214f })
            {
                C(root, "Pipe Bridge", new Vector3(0f, 9.5f, z), 0.9f, 32f, copperPipe, g, false, new Vector3(0f, 0f, 90f));
                C(root, "Pipe Bridge B", new Vector3(0f, 11.1f, z + 1.6f), 0.55f, 32f, oldBrass, g, false, new Vector3(0f, 0f, 90f));
                for (int k = -1; k <= 1; k += 2) C(root, "Pipe Flange", new Vector3(k * 6f, 9.5f, z), 1.1f, 0.4f, oldBrass, g, false, new Vector3(0f, 0f, 90f));
                Glow(root, "Pipe Gauge", new Vector3(3f, 10.6f, z - 0.9f), new Vector3(0.5f, 0.5f, 0.05f), nAmber, g);
            }
            // catwalk on the hall roofs connected by a bridge + stairs up from the street
            B(root, "Catwalk", new Vector3(s * 46f, 15.1f, 162f), new Vector3(4f, 0.3f, 24f), mGrate, g, true, true);
            Rail(dress, Rot(new Vector3(s * 44f, 15.25f, 150f), g), Rot(new Vector3(s * 44f, 15.25f, 174f), g), nAmber);
            Rail(dress, Rot(new Vector3(s * 48f, 15.25f, 150f), g), Rot(new Vector3(s * 48f, 15.25f, 174f), g), nAmber);
            Ramp(geo, "Foundry Stair", Rot(new Vector3(s * 19f, 0f, 176f), g), Rot(new Vector3(s * 19f, 15f, 150.5f), g), 3.4f, mGrate);
            B(root, "Stair Landing", new Vector3(s * 19f, 14.7f, 147.5f), new Vector3(3.6f, 0.6f, 6f), mGrate, g, true, true);
            B(root, "Stair Bridge", new Vector3(s * 20.5f, 14.8f, 147.5f), new Vector3(3f, 0.4f, 3.6f), mGrate, g, true, true);
            // pipe racks along the hall walls
            for (int k = 0; k < 3; k++)
                C(root, "Wall Pipe", new Vector3(s * (20.3f + k * 0.9f), 4f + k * 1.6f, 162f), 0.35f + k * 0.08f, 110f, k == 1 ? oldBrass : copperPipe, g, false, new Vector3(90f, 0f, 0f));
            // pressure tanks near the breach
            for (int k = 0; k < 3; k++)
            {
                Vector3 tp = new Vector3(s * (28f + k * 9f), 0f, 226f);
                C(root, "Pressure Tank", tp + Vector3.up * 5f, 3.4f, 10f, rustIron, g, true);
                C(root, "Tank Cap", tp + Vector3.up * 10.3f, 2.4f, 0.6f, oldBrass, g);
                Glow(root, "Tank Valve Light", tp + new Vector3(0f, 6f, -3.45f), new Vector3(0.4f, 0.4f, 0.1f), k % 2 == 0 ? nAmber : nRed, g);
            }
        }
        SignText(Signpost(root, new Vector3(17f, 6f, 118f), g, 180f), "철공소\n製鉄所", Vector3.zero, Quaternion.identity, 12f, NOMaterials.Amber, krFont);
        SignText(Signpost(root, new Vector3(-17f, 6f, 186f), g, 0f), "危険 高温\n위험 고온", Vector3.zero, Quaternion.identity, 11f, NOMaterials.Red, krFont);
        shrineSpots.Add(Rot(new Vector3(-46f, 15.2f, 162f), g));   // up on the catwalk roofs
    }

    static void Gear(Transform root, Vector3 c, float r, int g, float yaw)
    {
        var gear = new GameObject("Gear Rotor").transform;
        gear.SetParent(root, false);
        gear.position = Rot(c, g);
        gear.rotation = Quaternion.Euler(0f, g * 90f + yaw, 0f);
        var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(hub.GetComponent<Collider>());
        hub.transform.SetParent(gear, false);
        hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        hub.transform.localScale = new Vector3(r * 2f, 0.3f, r * 2f);
        hub.GetComponent<Renderer>().sharedMaterial = oldBrass;
        int teeth = Mathf.RoundToInt(r * 3.2f);
        for (int i = 0; i < teeth; i++)
        {
            float a = i * 360f / teeth;
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(t.GetComponent<Collider>());
            t.transform.SetParent(gear, false);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, a);
            t.transform.localPosition = t.transform.localRotation * new Vector3(0f, r + 0.35f, 0f);
            t.transform.localScale = new Vector3(0.8f, 0.9f, 0.55f);
            t.GetComponent<Renderer>().sharedMaterial = oldBrass;
        }
        var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(core.GetComponent<Collider>());
        core.transform.SetParent(gear, false);
        core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        core.transform.localScale = new Vector3(r * 0.5f, 0.45f, r * 0.5f);
        core.GetComponent<Renderer>().sharedMaterial = nAmber;
    }

    static Transform Signpost(Transform root, Vector3 c, int g, float yaw)
    {
        var sp = Group(root, "Signpost");
        sp.position = Rot(c, g);
        sp.rotation = Quaternion.Euler(0f, g * 90f + yaw, 0f);
        Box(sp, "Sign Board", sp.position, new Vector3(3.4f, 4.6f, 0.3f), mDarkMetal, false, false, sp.eulerAngles);
        return sp;
    }

    // ================================================================== E: Neon Terraces (Sanabi hillside)

    static readonly string[] SlumWords = { "만물상", "국밥", "전당포", "여관", "노래방", "수리점", "약국", "다방", "철물", "만화방", "コインランドリー", "焼酎", "占い", "당구장" };

    static void Terraces(int g)
    {
        var root = Group(districts, "District Terraces");
        // four stepped terraces per side, rising away from the core
        float[] z0 = { 110f, 142f, 174f, 206f };
        float[] hgt = { 3f, 6f, 9f, 12f };
        int seed = 0;
        foreach (float s in new[] { -1f, 1f })
        {
            for (int t = 0; t < 4; t++)
            {
                float zs = z0[t], ze = t < 3 ? z0[t + 1] : BreachZ - 2f, h = hgt[t];
                float xin = 13f, xout = 94f;
                var terrace = B(root, "Terrace", new Vector3(s * (xin + xout) * 0.5f, h * 0.5f, (zs + ze) * 0.5f), new Vector3(xout - xin, h, ze - zs), mConcrete, g, true, true);
                Glow(root, "Terrace Edge Neon", new Vector3(s * (xin + 0.1f), h + 0.1f, (zs + ze) * 0.5f), new Vector3(0.08f, 0.08f, ze - zs), t % 2 == 0 ? nMagenta : nCyanSoft, g);
                for (float wz = zs + 3f; wz < ze - 2f; wz += 7f)
                    C(root, "Wall Drain Pipe", new Vector3(s * (xin - 0.35f), h * 0.5f, wz), 0.22f, h, rustIron, g);
                var mural = Group(root, "Terrace Sign");
                mural.position = Rot(new Vector3(s * (xin - 0.2f), h * 0.55f, (zs + ze) * 0.5f), g);
                mural.rotation = Quaternion.Euler(0f, g * 90f + (s > 0 ? -90f : 90f), 0f);
                Color mc = NeonPalette[(t + (s > 0 ? 1 : 3)) % NeonPalette.Length];
                Box(mural, "Sign Frame", mural.position, new Vector3(Mathf.Min(ze - zs - 6f, 18f), Mathf.Min(h * 0.7f, 4.5f), 0.2f), mDarkMetal, false, false, mural.eulerAngles);
                SignText(mural, SlumWords[(t * 3 + (s > 0 ? 1 : 5)) % SlumWords.Length], new Vector3(0f, 0f, -0.15f), Quaternion.identity, 14f, mc, krFont);
                TerraceWallDress(root, s, xin, zs, ze, h, g, t);
                Rail(dress, Rot(new Vector3(s * (xin + 0.6f), h, zs + 1f), g), Rot(new Vector3(s * (xin + 0.6f), h, ze - 7f), g), nAmber, true, 1f);
                // frontal stair ramps up from the level below (street for the first terrace)
                float below = t > 0 ? hgt[t - 1] : 0f;
                foreach (float rx in new[] { 30f, 70f })
                    Ramp(geo, "Terrace Stair", Rot(new Vector3(s * rx, below, zs - 9f), g), Rot(new Vector3(s * rx, h, zs + 0.25f), g), 4f, t % 2 == 0 ? mGrate : mConcrete);
                // shanty houses on the terrace
                for (float x = 22f; x < 90f; x += 11f)
                    for (float z = zs + 5f; z < ze - 4f; z += 12f)
                    {
                        seed++;
                        if (Mathf.Abs(x - 70f) < 5f || Mathf.Abs(x - 30f) < 5f) continue;   // keep the stairs clear
                        if ((seed * 7) % 5 == 0) continue;                       // alleys
                        Shanty(root, new Vector3(s * x, h, z), g, seed, s);
                    }
                var tl = new GameObject("Terrace Light").AddComponent<Light>();
                tl.transform.SetParent(lights, false);
                tl.transform.position = Rot(new Vector3(s * 50f, h + 6f, (zs + ze) * 0.5f), g);
                tl.color = t % 2 == 0 ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.3f, 0.6f);
                tl.range = 30f;
                tl.intensity = 1.6f;
                tl.renderMode = LightRenderMode.ForceVertex;
                // lantern strings across the terrace alleys
                Lanterns(dress, Rot(new Vector3(s * 20f, h + 5f, zs + 8f), g), Rot(new Vector3(s * 88f, h + 5.5f, zs + 10f), g), 1.8f, seed + t);
            }
        }
        // hilltop shrine + giant hanging banner over the boulevard
        shrineSpots.Add(Rot(new Vector3(52f, 12.2f, 220f), g));
        // cloth banner (dark red fabric, neon hems) with the district name on both faces
        Glow(root, "Boulevard Banner", new Vector3(0f, 16f, 160f), new Vector3(0.2f, 5f, 10f), Lit("D_BannerCloth", new Color(0.32f, 0.04f, 0.06f), 0f, 0.3f), g, 90f);
        foreach (float yy in new[] { 13.45f, 18.55f })
            Glow(root, "Banner Hem", new Vector3(0f, yy, 160f), new Vector3(0.26f, 0.12f, 10.2f), Neon("BannerRed", new Color(1f, 0.12f, 0.25f), 3f), g, 90f);
        var ban = Group(root, "Banner Text");
        ban.position = Rot(new Vector3(0f, 16f, 160f), g);
        ban.rotation = Quaternion.Euler(0f, g * 90f + 180f, 0f);
        foreach (float side in new[] { -1f, 1f })
            SignText(ban, "달동네" + System.Environment.NewLine.Substring(System.Environment.NewLine.Length - 1) + "夜市", new Vector3(0f, 0f, 0.15f * side), side < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), 16f, NOMaterials.Amber, krFont);
        Cable(dress, Rot(new Vector3(-12f, 21f, 160f), g), Rot(new Vector3(12f, 21f, 160f), g), 1.5f);
    }

    static void Shanty(Transform root, Vector3 baseP, int g, int seed, float side)
    {
        float w = 5f + (seed % 3), d = 5f + ((seed * 5) % 3), hh = 3.2f + (seed % 4) * 0.9f;
        Material wall = (seed % 4) switch { 0 => plaster, 1 => rustIron, 2 => mPanel, _ => steamBrick };
        B(root, "Shanty", baseP + new Vector3(0f, hh * 0.5f, 0f), new Vector3(w, hh, d), wall, g, true, true);
        // hanok-style tiled roof: two sloped slabs + upturned eave tips
        float roofY = baseP.y + hh;
        B(root, "Giwa Roof", baseP + new Vector3(0f, hh + 0.55f, -d * 0.24f), new Vector3(w + 1.4f, 0.35f, d * 0.62f), giwa, g, false, false, 0f);
        B(root, "Giwa Roof", baseP + new Vector3(0f, hh + 0.55f, d * 0.24f), new Vector3(w + 1.4f, 0.35f, d * 0.62f), giwa, g, false, false, 0f);
        var ra = B(root, "Giwa Ridge", baseP + new Vector3(0f, hh + 0.95f, 0f), new Vector3(w + 1.6f, 0.3f, 0.5f), giwa, g, false);
        foreach (float e in new[] { -1f, 1f })
            foreach (float f in new[] { -1f, 1f })
                B(root, "Eave Tip", baseP + new Vector3(e * (w * 0.5f + 0.75f), hh + 0.75f, f * d * 0.5f), new Vector3(0.4f, 0.3f, 0.4f), giwa, g, false, false, 45f);
        // lit windows / door, a neon hangul sign on some
        Glow(root, "Shanty Window", baseP + new Vector3(-side * 0f, hh * 0.55f, -d * 0.5f - 0.03f), new Vector3(w * 0.4f, hh * 0.25f, 0.05f), (seed % 3) == 0 ? Neon("WinWarm", new Color(1f, 0.6f, 0.3f), 1.2f) : Neon("WinCool", new Color(0.3f, 0.7f, 1f), 0.9f), g);
        // door with a warm lamp and a pair of paper lanterns
        Glow(root, "Shanty Door", baseP + new Vector3(w * 0.25f, 1.1f, -d * 0.5f - 0.03f), new Vector3(1f, 2.1f, 0.05f), Lit("D_ShantyDoor", new Color(0.12f, 0.08f, 0.06f), 0f, 0.3f), g);
        Glow(root, "Door Lamp", baseP + new Vector3(w * 0.25f, 2.45f, -d * 0.5f - 0.15f), new Vector3(0.35f, 0.18f, 0.2f), Neon("LanternDoor", new Color(1f, 0.55f, 0.2f), 3f), g);
        if (seed % 2 == 1)
            foreach (float lx in new[] { -0.9f, 0.9f })
                C(root, "Lantern", baseP + new Vector3(w * 0.25f + lx, hh - 0.4f, -d * 0.5f - 0.35f), 0.16f, 0.36f, Neon("Lantern" + (seed % 3), new Color(1f, 0.3f, 0.12f), 2.5f), g);
        Glow(root, "Shanty Window", baseP + new Vector3(w * 0.5f + 0.03f, hh * 0.55f, 0f), new Vector3(0.05f, hh * 0.25f, d * 0.35f), (seed % 2) == 0 ? Neon("WinWarm", new Color(1f, 0.6f, 0.3f), 1.2f) : Neon("WinCool", new Color(0.3f, 0.7f, 1f), 0.9f), g);
        if (seed % 2 == 0)
        {
            var sg = Group(root, "Shanty Sign");
            sg.position = Rot(baseP + new Vector3(0f, hh + 1.9f, -d * 0.5f - 0.2f), g);
            sg.rotation = Quaternion.Euler(0f, g * 90f + 180f, 0f);
            Color col = NeonPalette[seed % NeonPalette.Length];
            Box(sg, "Sign Board", sg.position, new Vector3(Mathf.Min(w, 4.4f), 1.3f, 0.15f), mDarkMetal, false, false, sg.eulerAngles);
            SignText(sg, SlumWords[seed % SlumWords.Length], new Vector3(0f, 0f, 0.1f), Quaternion.identity, 8f, col, krFont);
        }
        if (seed % 4 == 1) C(root, "Rooftop Tank", baseP + new Vector3(w * 0.25f, hh + 1.7f, d * 0.2f), 0.7f, 1.4f, oldBrass, g);
        if (seed % 5 == 2) B(root, "AC Unit", baseP + new Vector3(w * 0.5f + 0.35f, hh * 0.6f, 0f), new Vector3(0.6f, 0.8f, 1f), mPanel, g, false);
    }

    // ================================================================== S: Canal Docks

    static void Docks(int g)
    {
        var root = Group(districts, "District Docks");
        // flooded canal crossing the band + bridges (visual water, the channel itself stays walkable)
        float cz = 160f;
        Glow(root, "Canal Water", new Vector3(0f, 0.06f, cz), new Vector3(186f, 0.04f, 18f), water, g);
        foreach (float s in new[] { -1f, 1f })
        {
            B(root, "Canal Quay", new Vector3(s * 52f, 0.35f, cz - 9.8f), new Vector3(82f, 0.7f, 1.6f), mConcrete, g, true, true);
            B(root, "Canal Quay", new Vector3(s * 52f, 0.35f, cz + 9.8f), new Vector3(82f, 0.7f, 1.6f), mConcrete, g, true, true);
            for (float x = 16f; x < 92f; x += 9f) C(root, "Bollard", new Vector3(s * x, 0.9f, cz - 9.8f), 0.25f, 0.5f, mDarkMetal, g);
        }
        // boulevard bridge: arched girders over the canal
        foreach (float s in new[] { -1f, 1f })
        {
            B(root, "Bridge Girder", new Vector3(s * 8.3f, 2.4f, cz), new Vector3(0.5f, 0.6f, 22f), rustIron, g, false);
            for (int k = -2; k <= 2; k++) B(root, "Bridge Truss", new Vector3(s * 8.3f, 1.3f, cz + k * 4f), new Vector3(0.3f, 2.3f, 0.3f), rustIron, g, false, false, k * 20f);
            Rail(dress, Rot(new Vector3(s * 8f, 0f, cz - 11f), g), Rot(new Vector3(s * 8f, 0f, cz + 11f), g), nCyanSoft);
        }
        // container maze (stacked 1..3 high, some climbable steps)
        Material[] conts = { containerA, containerB, containerC, containerD };
        int seed = 0;
        foreach (float s in new[] { -1f, 1f })
            foreach (float z in new[] { 110f, 125f, 190f, 205f, 220f })
                for (float x = 20f; x < 92f; x += 8.5f)
                {
                    seed++;
                    if ((seed * 11) % 6 == 0) continue;                         // lanes through the maze
                    int stack = 1 + (seed * 13) % 3;
                    for (int k = 0; k < stack; k++)
                    {
                        var m = conts[(seed + k) % conts.Length];
                        B(root, "Container", new Vector3(s * x, 1.3f + k * 2.62f, z + ((seed + k) % 2) * 0.6f), new Vector3(2.5f, 2.6f, 6.2f), m, g, true, true, 90f + ((seed + k) % 3 - 1) * 4f);
                        Glow(root, "Container Tag", new Vector3(s * x, 2f + k * 2.62f, z - 1.28f), new Vector3(1.6f, 0.25f, 0.03f), k % 2 == 0 ? nCyanSoft : nAmber, g);
                    }
                }
        // gantry cranes straddling the maze (trolley animates at runtime)
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * 56f, z = 200f;
            foreach (float e in new[] { -1f, 1f })
            {
                B(root, "Crane Leg", new Vector3(x - 22f, 12f, z + e * 9f), new Vector3(1.2f, 24f, 1.2f), containerC, g);
                B(root, "Crane Leg", new Vector3(x + 22f, 12f, z + e * 9f), new Vector3(1.2f, 24f, 1.2f), containerC, g);
            }
            B(root, "Crane Beam", new Vector3(x, 24.5f, z - 9f), new Vector3(46f, 1.4f, 1.4f), containerC, g, false);
            B(root, "Crane Beam", new Vector3(x, 24.5f, z + 9f), new Vector3(46f, 1.4f, 1.4f), containerC, g, false);
            var trolley = Group(root, "Crane Trolley");
            trolley.position = Rot(new Vector3(x, 23.2f, z), g);
            trolley.rotation = Quaternion.Euler(0f, g * 90f, 0f);
            Box(trolley, "Trolley", trolley.position, new Vector3(4f, 1.6f, 19f), mDarkMetal, false, false, trolley.eulerAngles);
            Box(trolley, "Hoist Cable", trolley.position + Vector3.down * 6f, new Vector3(0.1f, 12f, 0.1f), mDarkMetal, false, false, trolley.eulerAngles);
            Box(trolley, "Hanging Container", trolley.position + Vector3.down * 13.5f, new Vector3(6.2f, 2.6f, 2.5f), containerA, false, false, trolley.eulerAngles);
            Glow(root, "Crane Cab Light", new Vector3(x + 20f, 20f, z - 9.8f), new Vector3(2f, 1.2f, 0.1f), Neon("CraneCab", new Color(1f, 0.8f, 0.4f), 1.4f), g);
            Glow(root, "Crane Beacon", new Vector3(x, 25.6f, z - 9f), Vector3.one * 0.5f, nRed, g);
        }
        // warehouses near the inner wall
        foreach (float s in new[] { -1f, 1f })
        {
            B(root, "Warehouse", new Vector3(s * 50f, 6f, 134f), new Vector3(60f, 12f, 12f), mPanel, g, true, true);
            for (int k = -2; k <= 2; k++)
            {
                Glow(root, "Rollup Door", new Vector3(s * 50f + k * 11f, 2.2f, 127.95f), new Vector3(6f, 4.4f, 0.05f), mHazard, g);
                Glow(root, "Dock Light", new Vector3(s * 50f + k * 11f, 5.2f, 127.9f), new Vector3(3f, 0.15f, 0.1f), nWhite, g);
            }
        }
        SignText(Signpost(root, new Vector3(16f, 7f, 122f), g, 180f), "第7埠頭\n물류창고", Vector3.zero, Quaternion.identity, 11f, NOMaterials.Cyan, krFont);
        shrineSpots.Add(Rot(new Vector3(-56f, 8.1f, 205f), g));
    }

    // ================================================================== W: Rail Yard

    static void RailYard(int g)
    {
        var root = Group(districts, "District RailYard");
        // parallel tracks running across the band
        for (int t = 0; t < 5; t++)
        {
            float z = 124f + t * 7f;
            Glow(root, "Track Bed", new Vector3(0f, 0.05f, z), new Vector3(186f, 0.06f, 3.4f), sleeper, g);
            foreach (float r in new[] { -0.75f, 0.75f }) Glow(root, "Rail", new Vector3(0f, 0.14f, z + r), new Vector3(186f, 0.12f, 0.12f), railSteel, g);
        }
        // train cars parked / derailed on the tracks (cover, climbable roofs)
        int seed = 0;
        foreach (float s in new[] { -1f, 1f })
            for (int t = 0; t < 5; t++)
                for (float x = 18f; x < 90f; x += 15.5f)
                {
                    seed++;
                    if ((seed * 7) % 4 == 0) continue;
                    bool derailed = seed % 9 == 0;
                    float z = 124f + t * 7f;
                    var carMat = seed % 3 == 0 ? containerB : seed % 3 == 1 ? mPanel : containerA;
                    var car = B(root, "Train Car", new Vector3(s * x, 1.95f, z + (derailed ? 1.2f : 0f)), new Vector3(14f, 3.4f, 3f), carMat, g, true, true, derailed ? 8f : 0f);
                    string[] kinds = { "monorail_trainPassenger", "monorail_trainBox", "monorail_trainCargo", "monorail_trainPassenger" };
                    var kc = SpaceKit(kinds[seed % kinds.Length], root, car.transform.position + Vector3.down * 1.7f, Quaternion.Euler(0f, g * 90f + (derailed ? 8f : 0f) + 90f + (seed % 2) * 180f, 0f),
                        new Vector3(3.1f, 3.5f, 14.2f), carMat, seed % 2 == 0 ? Lit("TrainTrimTeal", new Color(0.05f, 0.16f, 0.18f), 0.7f, 0.6f) : Lit("TrainTrimPlum", new Color(0.17f, 0.05f, 0.14f), 0.7f, 0.6f), Neon("TrainWinWarm", new Color(1f, 0.7f, 0.4f), 0.7f), true);
                    if (kc != null)
                    {
                        car.GetComponent<Renderer>().enabled = false;
                        car.name = "Train Car Collider";
                        continue;
                    }
                    for (int wdw = -5; wdw <= 5; wdw++)
                        Glow(root, "Car Window", new Vector3(s * x + wdw * 1.15f, 2.45f, z - 1.52f + (derailed ? 1.2f : 0f)), new Vector3(0.8f, 0.7f, 0.04f), (seed + wdw) % 3 == 0 ? Neon("TrainWinDark", new Color(0.2f, 0.3f, 0.4f), 0.3f) : Neon("TrainWinWarm", new Color(1f, 0.7f, 0.4f), 0.7f), g, derailed ? 8f : 0f);
                    Glow(root, "Car Stripe", new Vector3(s * x, 1.1f, z - 1.53f + (derailed ? 1.2f : 0f)), new Vector3(14f, 0.14f, 0.04f), seed % 2 == 0 ? nCyan : nMagenta, g, derailed ? 8f : 0f);
                }
        // elevated highway crossing the yard (walkable, ramps at both ends)
        float hz = 186f, hy = 10f;
        B(root, "Highway Deck", new Vector3(0f, hy - 0.4f, hz), new Vector3(150f, 0.8f, 12f), mConcrete, g, true, true);
        foreach (float x in new[] { -60f, -36f, 36f, 60f })
            B(root, "Highway Pillar", new Vector3(x, (hy - 0.8f) * 0.5f, hz), new Vector3(2.2f, hy - 0.8f, 2.2f), mConcrete, g);
        foreach (float s in new[] { -1f, 1f })
        {
            Ramp(geo, "Highway Ramp", Rot(new Vector3(s * 94f, 0f, hz), g), Rot(new Vector3(s * 75f, hy, hz), g), 10f, mConcrete);
            Rail(dress, Rot(new Vector3(-75f, hy, hz + s * 5.8f), g), Rot(new Vector3(75f, hy, hz + s * 5.8f), g), s < 0 ? nCyan : nMagenta);
            for (float x = -70f; x <= 70f; x += 20f) Glow(root, "Highway Lamp", new Vector3(x, hy + 4f, hz + s * 5.6f), new Vector3(0.5f, 0.2f, 1.4f), nWhite, g);
        }
        // the boulevard passes under the highway: gap in the deck is not needed (deck is above lane height)
        // station platform + canopy near the breach
        foreach (float s in new[] { -1f, 1f })
        {
            B(root, "Station Platform", new Vector3(s * 52f, 0.6f, 212f), new Vector3(70f, 1.2f, 8f), mConcrete, g, true, true);
            B(root, "Station Canopy", new Vector3(s * 52f, 6.4f, 212f), new Vector3(70f, 0.4f, 9f), mDarkMetal, g, false);
            for (float x = 22f; x <= 82f; x += 12f) B(root, "Canopy Post", new Vector3(s * x, 3.5f, 212f), new Vector3(0.4f, 5.8f, 0.4f), mDarkMetal, g);
            Glow(root, "Platform Edge", new Vector3(s * 52f, 1.22f, 207.9f), new Vector3(70f, 0.04f, 0.3f), mHazard, g);
            var st = Signpost(root, new Vector3(s * 52f, 5f, 207.6f), g, 180f);
            SignText(st, "操車場駅  //  STATION", Vector3.zero, Quaternion.identity, 9f, NOMaterials.Cyan, krFont);
        }
        // signal poles
        for (float x = -85f; x <= 85f; x += 34f)
        {
            C(root, "Signal Pole", new Vector3(x, 3f, 118f), 0.12f, 6f, mDarkMetal, g);
            Glow(root, "Signal Lamp", new Vector3(x, 5.8f, 117.8f), new Vector3(0.35f, 0.35f, 0.1f), (int)x % 2 == 0 ? nRed : Neon("SignalGreen", new Color(0.2f, 1f, 0.4f), 3f), g);
        }
        shrineSpots.Add(Rot(new Vector3(40f, hy + 0.1f, hz), g));
    }

    // filler mid-rises that close the band edges into street walls (drawn with the procedural window shader)
    static void BandFill(int g, Transform root)
    {
        int seed = g * 31;
        for (float z = BandIn + 8f; z < BreachZ - 10f; z += 26f)
            foreach (float s in new[] { -1f, 1f })
            {
                seed++;
                if (g != 0) continue;                               // terraces / docks / rail yard fill their own edges
                float h = 18f + (seed * 37) % 24;
                float x = s * 90f;
                var b = B(root, "Band Block", new Vector3(x, h * 0.5f, z), new Vector3(10f, h, 20f), facadeMat, g, true);
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", 700f + seed * 3.3f);
                mpb.SetFloat("_Density", 0.3f);
                b.GetComponent<Renderer>().SetPropertyBlock(mpb);
                Glow(root, "Block Trim", new Vector3(x, h + 0.2f, z), new Vector3(10.3f, 0.3f, 20.3f), seed % 2 == 0 ? nMagenta : nCyanSoft, g);
                if (seed % 3 == 0)
                {
                    var bs = Group(root, "Block Sign");
                    bs.position = Rot(new Vector3(x - s * 5.4f, h * 0.6f, z), g);
                    bs.rotation = Quaternion.Euler(0f, g * 90f + (s > 0 ? -90f : 90f), 0f);
                    SignText(bs, BladeWords[seed % BladeWords.Length], Vector3.zero, Quaternion.identity, 12f, NeonPalette[seed % NeonPalette.Length], krFont);
                }
            }
        // a row of towers just inside the outer wall so the horizon reads as city, not a fence
        for (float x = -84f; x <= 84f; x += 24f)
        {
            if (Mathf.Abs(x) < 20f) continue;
            seed++;
            float h = 30f + (seed * 53) % 40;
            var t = B(root, "Wall Tower", new Vector3(x, h * 0.5f, OuterHalf - 12f), new Vector3(16f, h, 14f), facadeMat, g, true);
            var mpb2 = new MaterialPropertyBlock();
            mpb2.SetFloat("_Seed", 900f + seed * 2.1f);
            mpb2.SetFloat("_Density", 0.35f);
            t.GetComponent<Renderer>().SetPropertyBlock(mpb2);
        }
    }

    // ================================================================== corners

    static void Corner(int g)
    {
        // NE-authored corner block: x,z in 98..236
        var root = Group(districts, "Corner " + "NESW"[g]);
        switch (g)
        {
            case 0: // substation with tesla coils
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = new Vector3(120f + (i % 3) * 30f, 0f, 125f + (i / 3) * 34f);
                    B(root, "Transformer", p + Vector3.up * 3f, new Vector3(8f, 6f, 6f), mPanel, g);
                    for (int k = 0; k < 3; k++) C(root, "Insulator", p + new Vector3(-2.5f + k * 2.5f, 7.2f, 0f), 0.3f, 2.4f, Lit("Insulator", new Color(0.6f, 0.62f, 0.66f), 0.2f, 0.9f), g);
                }
                foreach (var tp in new[] { new Vector3(150f, 0f, 200f), new Vector3(200f, 0f, 150f), new Vector3(205f, 0f, 205f) })
                {
                    C(root, "Tesla Coil", tp + Vector3.up * 7f, 1.1f, 14f, oldBrass, g, true);
                    for (int k = 0; k < 6; k++) C(root, "Coil Ring", tp + Vector3.up * (2f + k * 2f), 1.5f, 0.3f, copperPipe, g);
                    C(root, "Coil Crown", tp + Vector3.up * 15f, 2.4f, 1.4f, nCyan, g);
                    AddLight("Tesla Glow", Rot(tp + Vector3.up * 15f, g), new Color(0.3f, 0.8f, 1f), 18f, 1.6f, LightShadows.None);
                }
                break;
            case 1: // tank farm
                for (int i = 0; i < 7; i++)
                {
                    Vector3 p = new Vector3(118f + (i % 4) * 30f, 0f, 118f + (i / 4) * 56f + (i % 2) * 12f);
                    float r = 7f + (i % 3) * 1.5f;
                    C(root, "Storage Tank", p + Vector3.up * 7f, r, 14f, rustIron, g, true);
                    C(root, "Tank Roof", p + Vector3.up * 14.3f, r - 0.2f, 0.6f, oldBrass, g);
                    Glow(root, "Tank Stripe", p + new Vector3(0f, 9f, -r - 0.02f), new Vector3(r, 0.5f, 0.05f), i % 2 == 0 ? nAmber : nCyanSoft, g);
                    var t = Group(root, "Tank Label");
                    t.position = Rot(p + new Vector3(0f, 5f, -r - 0.1f), g);
                    t.rotation = Quaternion.Euler(0f, g * 90f + 180f, 0f);
                    SignText(t, $"No.{i + 1}  燃料", Vector3.zero, Quaternion.identity, 9f, NOMaterials.Amber, krFont);
                }
                break;
            case 2: // radio mast + scrap yard
                {
                    Vector3 m = new Vector3(170f, 0f, 170f);
                    for (int k = 0; k < 4; k++)
                    {
                        float y0 = k * 16f;
                        float w = 8f - k * 1.6f;
                        foreach (var c in new[] { new Vector3(-w, 0, -w), new Vector3(w, 0, -w), new Vector3(w, 0, w), new Vector3(-w, 0, w) })
                            B(root, "Mast Leg", m + c * 0.5f + Vector3.up * (y0 + 8f), new Vector3(0.6f, 16f, 0.6f), mDarkMetal, g, k == 0);
                        B(root, "Mast Brace", m + Vector3.up * (y0 + 16f), new Vector3(w, 0.4f, w), mDarkMetal, g, false);
                        Glow(root, "Mast Beacon", m + Vector3.up * (y0 + 16.4f), Vector3.one * 0.6f, nRed, g);
                    }
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 p = new Vector3(112f + (i * 37) % 120, 0.8f, 112f + (i * 53) % 120);
                        if (Vector3.Distance(p, m) < 14f) continue;
                        B(root, "Scrap Heap", p, new Vector3(4f + i % 3, 1.6f + (i % 4) * 0.8f, 3f + (i * 3) % 4), i % 2 == 0 ? rustIron : mPanel, g, true, true, i * 17f);
                    }
                }
                break;
            default: // ruined mega-block (tall shells you can see from everywhere)
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = new Vector3(122f + (i % 3) * 38f, 0f, 124f + (i / 3) * 60f);
                    float h = 36f + i * 9f;
                    var tower = B(root, "Ruined Tower", p + Vector3.up * h * 0.5f, new Vector3(22f, h, 22f), facadeMat, g, true, false, i * 7f);
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetFloat("_Seed", 400f + i * 13f);
                    mpb.SetFloat("_Density", 0.15f);
                    tower.GetComponent<Renderer>().SetPropertyBlock(mpb);
                    Glow(root, "Tower Scar", p + new Vector3(0f, h * 0.6f, -11.05f), new Vector3(8f, 3f, 0.1f), Neon("ScarRed", new Color(1f, 0.2f, 0.1f), 1.8f), g, i * 7f);
                }
                break;
        }
        int cs = g * 17;
        for (float u = 110f; u < 236f; u += 22f)
            foreach (bool alongX in new[] { true, false })
            {
                cs++;
                if (cs % 3 == 0) continue;
                float h = 30f + (cs * 29) % 46;
                Vector3 c = alongX ? new Vector3(u, h * 0.5f, 228f) : new Vector3(228f, h * 0.5f, u);
                if (c.x > 226f && c.z > 226f) continue;
                var blk = B(root, "Corner Block", c, alongX ? new Vector3(18f, h, 12f) : new Vector3(12f, h, 18f), facadeMat, g, true);
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Seed", 1200f + cs * 1.7f);
                mpb.SetFloat("_Density", 0.28f);
                blk.GetComponent<Renderer>().SetPropertyBlock(mpb);
                {
                    // neon rim around the roof edge (frame, not a slab)
                    var rim = cs % 2 == 0 ? nAmber : nCyanSoft;
                    float hx = alongX ? 9.1f : 6.1f, hz = alongX ? 6.1f : 9.1f;
                    Vector3 top = c + Vector3.up * (h * 0.5f + 0.2f);
                    Glow(root, "Corner Trim", top + new Vector3(0f, 0f, hz), new Vector3(hx * 2f, 0.25f, 0.14f), rim, g);
                    Glow(root, "Corner Trim", top - new Vector3(0f, 0f, hz), new Vector3(hx * 2f, 0.25f, 0.14f), rim, g);
                    Glow(root, "Corner Trim", top + new Vector3(hx, 0f, 0f), new Vector3(0.14f, 0.25f, hz * 2f), rim, g);
                    Glow(root, "Corner Trim", top - new Vector3(hx, 0f, 0f), new Vector3(0.14f, 0.25f, hz * 2f), rim, g);
                }
            }
        cacheSpots.Add(Rot(new Vector3(150f, 0.3f, 112f), g));
        cacheSpots.Add(Rot(new Vector3(112f, 0.3f, 190f), g));
    }

    // gameplay markers the runtime picks up by name (supply caches, charge shrines)
    static void DistrictMarkers()
    {
        var root = Group(null, "District Markers");
        for (int i = 0; i < cacheSpots.Count; i++)
        {
            var t = new GameObject($"Cache Spot {i:00}").transform;
            t.SetParent(root, false);
            t.position = cacheSpots[i];
        }
        for (int i = 0; i < shrineSpots.Count; i++)
        {
            var t = new GameObject($"Shrine Spot {i:00}").transform;
            t.SetParent(root, false);
            t.position = shrineSpots[i];
        }
    }
}
