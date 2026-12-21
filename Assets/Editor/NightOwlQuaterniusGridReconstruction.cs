using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Grid-authored visual reconstruction using the Unity-specific Quaternius FBX set.
/// Assets retain their original proportions and texture density. Existing blockout
/// objects provide invisible gameplay collision only; deleted objects are ignored.
/// </summary>
public static class NightOwlQuaterniusGridReconstruction
{
    const string RootName = "NightOwl Quaternius Natural Grid Reconstruction V3";
    const string StretchedRootName = "NightOwl Quaternius Blockout Replacement V2";
    const string OverlayRootName = "NightOwl Quaternius Cyberpunk Shell V1";
    const string KitRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]/FBX (Unity)";
    const string MaterialFolder = "Assets/Art/Materials/CyberSteamDressing";

    const string FloorDark = KitRoot + "/Platforms/Platform_DarkPlates.fbx";
    const string FloorMetal = KitRoot + "/Platforms/Platform_Metal2.fbx";
    const string FloorMetalPlain = KitRoot + "/Platforms/Platform_Metal.fbx";
    const string FloorSquares = KitRoot + "/Platforms/Platform_Squares.fbx";
    const string FloorPlates = KitRoot + "/Platforms/Platform_3Plates.fbx";
    const string FloorCenter = KitRoot + "/Platforms/Platform_CenterPlate.fbx";
    const string FloorX = KitRoot + "/Platforms/Platform_X.fbx";
    const string FloorRound = KitRoot + "/Platforms/Platform_Round1.fbx";
    const string Stairs4Wide = KitRoot + "/Platforms/Platform_Stairs_4Wide.fbx";
    const string StairRails4Wide = KitRoot + "/Platforms/Platform_Rails_4Wide.fbx";
    const string Stairs4WideTall = KitRoot + "/Platforms/Platform_Stairs_4WideTall.fbx";
    const string StairRails4WideTall = KitRoot + "/Platforms/Platform_Rails_4WideTall.fbx";
    const string DoorFrame = KitRoot + "/Platforms/Door_Frame_SquareTall.fbx";
    const string DoorBlocked = KitRoot + "/Platforms/Door_Frame_Square_Blocked.fbx";
    const string WallAstra = KitRoot + "/Walls/WallAstra_Straight.fbx";
    const string WallAstraFlat = KitRoot + "/Walls/WallAstra_Straight_Flat.fbx";
    const string WallAstraWindow = KitRoot + "/Walls/WallAstra_Straight_Window.fbx";
    const string WallAstraDivided = KitRoot + "/Walls/WallAstra_Straight_Divided.fbx";
    const string WallBand = KitRoot + "/Walls/WallBand_Straight.fbx";
    const string WallBottomMetal = KitRoot + "/Walls/BottomMetal_Straight.fbx";
    const string WallTopAstra = KitRoot + "/Walls/TopAstra_Straight.fbx";
    const string WallAccent = KitRoot + "/Walls/ShortWall_AccentStrip_Straight.fbx";
    const string WallCables = KitRoot + "/Walls/TopCables_Straight_Hanging.fbx";
    const string ColumnAstra = KitRoot + "/Columns/Column_Astra.fbx";
    const string ColumnPipes = KitRoot + "/Columns/Column_Pipes.fbx";
    const string RailStraight = KitRoot + "/Props/Prop_Rail_4.fbx";
    const string PropAccess = KitRoot + "/Props/Prop_AccessPoint.fbx";
    const string PropComputer = KitRoot + "/Props/Prop_Computer.fbx";
    const string PropCable1 = KitRoot + "/Props/Prop_Cable_1.fbx";
    const string PropCable3 = KitRoot + "/Props/Prop_Cable_3.fbx";
    const string PropClamp = KitRoot + "/Props/Prop_Clamp.fbx";
    const string PropLight = KitRoot + "/Props/Prop_Light_Wide.fbx";
    const string PropVent = KitRoot + "/Props/Prop_Vent_Big.fbx";
    const string DecalLine = KitRoot + "/Decals/Decal_Line_Straight.fbx";
    const string DecalLogo = KitRoot + "/Decals/Decal_Logo.fbx";

    static readonly string[] FloorTargets =
    {
        "Lower Kill Ring Floor",
        "North Upper Machine Gallery",
        "South Upper Machine Gallery",
        "East Upper Machine Gallery",
        "West Upper Machine Gallery",
        "North Level 2 Open Landing",
        "South Level 2 Open Landing",
        "East Level 2 Open Landing",
        "West Level 2 Open Landing",
        "Upper Core Defense Platform",
        "North Level 2 Core Bridge",
        "South Level 2 Core Bridge",
        "East Level 2 Core Bridge",
        "West Level 2 Core Bridge",
        "Player High Command Deck",
        // Optional: a user-deleted catwalk is not recreated.
        "Command Deck To Core Catwalk",
    };

    static readonly string[] RampTargets =
    {
        "North Gate Ascent Ramp To Level 2",
        "South Gate Ascent Ramp To Level 2",
        "East Gate Ascent Ramp To Level 2",
        "West Gate Ascent Ramp To Level 2",
        "North Level 2 Ascent Ramp To Upper Core",
        "South Level 2 Ascent Ramp To Upper Core",
        "East Level 2 Ascent Ramp To Upper Core",
        "West Level 2 Ascent Ramp To Upper Core",
    };

    static readonly string[] WallTargets =
    {
        "North Containment Mega Wall",
        "South Containment Mega Wall",
        "East Containment Mega Wall",
        "West Containment Mega Wall",
    };

    static readonly string[] VisualHierarchyRoots =
    {
        "Arena Shell",
        "Upper Core Defense Zone",
        "Zombie Spawn Gates",
        "Turret Placement Pads",
        "Cyber-Steam Atmosphere Props",
        "Intentional Map Composition V2",
        "Cyber-Steam Design Pass",
        "NightOwl Cyber-Steam Art Dressing V1",
        "NightOwl Clean Cyber-Steam Design V1",
        "NightOwl Modular Model Dressing V1",
        "NightOwl Cable Wiring Dressing V1",
    };

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    struct Frame
    {
        public Vector3 center;
        public Quaternion rotation;
        public Vector3 size;
    }

    [MenuItem("NightOwl/10. Reconstruct Map With Quaternius Natural Grid")]
    public static void Reconstruct()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Natural Grid", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        AssetDatabase.Refresh();
        if (!CanLoad(FloorDark) || !CanLoad(WallAstra) || !CanLoad(WallBand) || !CanLoad(DoorFrame))
        {
            EditorUtility.DisplayDialog(
                "NightOwl Natural Grid",
                "Unity 전용 Quaternius FBX가 아직 임포트되지 않았습니다.\n\n예상 경로:\n" + KitRoot,
                "OK");
            return;
        }

        EnsureMaterials();
        SetOriginalVisualsEnabled(true);
        DestroyGeneratedRoots();

        Transform root = new GameObject(RootName).transform;
        BuildFloors(root);
        BuildFloorRouteMarkings(root);
        BuildRamps(root);
        BuildWalls(root);
        BuildGates(root);
        BuildCore(root);
        BuildTurretSockets(root);
        BuildCommandDeck(root);
        // Lighting and emissive route dressing stay disabled while the geometry is
        // being validated. They will return as a separate, deliberate art pass.
        NightOwlQuaterniusPreviewStyle.ApplyStyle(root);

        DisableGeneratedColliders(root);
        SetOriginalVisualsEnabled(false);
        ConfigureOriginalCollidersForReconstruction();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root.gameObject;
        Debug.Log("NightOwl: reconstructed on the Quaternius native grid with neutral geometry-validation lighting. No non-uniform model stretching was used.");
    }

    [MenuItem("NightOwl/11. Remove Quaternius Reconstruction And Restore Blockout")]
    public static void RemoveAndRestore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("NightOwl Natural Grid", "Play Mode를 종료한 뒤 실행해 주세요.", "OK");
            return;
        }

        DestroyGeneratedRoots();
        SetOriginalVisualsEnabled(true);
        RestoreOriginalColliderState();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("NightOwl: removed all Quaternius generated passes and restored surviving blockout renderers.");
    }

    static void BuildFloors(Transform root)
    {
        Transform group = Group("01 Native Grid Floors", root);

        foreach (string targetName in FloorTargets)
        {
            if (!TryFrame(targetName, out Frame frame))
                continue;

            float scale = 1f;
            float cell = 4f * scale;
            bool mainArena = targetName == "Lower Kill Ring Floor";
            int xCount = Mathf.Clamp(mainArena ? Mathf.CeilToInt(frame.size.x / cell) : Mathf.RoundToInt(frame.size.x / cell), 1, 24);
            int zCount = Mathf.Clamp(mainArena ? Mathf.CeilToInt(frame.size.z / cell) : Mathf.RoundToInt(frame.size.z / cell), 1, 24);
            float usedX = xCount * cell;
            float usedZ = zCount * cell;

            for (int x = 0; x < xCount; x++)
            {
                for (int z = 0; z < zCount; z++)
                {
                    string asset = SelectFloorAsset(targetName, x, z, xCount, zCount);
                    Vector3 local = new Vector3(
                        -usedX * 0.5f + cell * (x + 0.5f),
                        frame.size.y * 0.5f + 0.035f,
                        -usedZ * 0.5f + cell * (z + 0.5f));
                    InstantiateNatural(
                        $"{targetName} Native Panel {x + 1:00}-{z + 1:00}",
                        asset,
                        group,
                        frame.center + frame.rotation * local,
                        frame.rotation,
                        scale);
                }
            }

            AddNativeFascia(group, targetName, frame, scale);
            if (targetName.Contains("Core Bridge"))
                AddNativeBridgeRails(group, targetName, frame);
        }
    }

    static string SelectFloorAsset(string targetName, int x, int z, int xCount, int zCount)
    {
        float centerX = (xCount - 1) * 0.5f;
        float centerZ = (zCount - 1) * 0.5f;

        if (targetName == "Lower Kill Ring Floor")
        {
            float dx = Mathf.Abs(x - centerX);
            float dz = Mathf.Abs(z - centerZ);
            bool centerChamber = dx <= 2f && dz <= 2f;
            bool centerLine = dx <= 0.55f || dz <= 0.55f;
            bool laneShoulder = dx <= 1.55f || dz <= 1.55f;
            bool perimeter = x == 0 || z == 0 || x == xCount - 1 || z == zCount - 1;

            if (dx <= 0.55f && dz <= 0.55f)
                return FloorCenter;
            if (centerChamber)
                return FloorMetal;
            if (centerLine)
                return FloorMetalPlain;
            if (laneShoulder)
                return FloorPlates;
            if (perimeter)
                return FloorMetal;
            return FloorDark;
        }

        if (targetName.Contains("Core Bridge"))
            return FloorMetalPlain;
        if (targetName.Contains("Open Landing"))
        {
            bool exactCenter = Mathf.Abs(x - centerX) <= 0.55f && Mathf.Abs(z - centerZ) <= 0.55f;
            return exactCenter ? FloorCenter : FloorMetal;
        }
        if (targetName.Contains("Upper Machine Gallery"))
            return FloorDark;
        if (targetName.Contains("Core Defense"))
        {
            bool exactCenter = Mathf.Abs(x - centerX) <= 0.55f && Mathf.Abs(z - centerZ) <= 0.55f;
            bool coreAxis = Mathf.Abs(x - centerX) <= 0.55f || Mathf.Abs(z - centerZ) <= 0.55f;
            if (exactCenter) return FloorCenter;
            return coreAxis ? FloorMetalPlain : FloorDark;
        }
        if (targetName.Contains("Command"))
        {
            bool centerLane = Mathf.Abs(x - centerX) <= 0.55f;
            bool sideEdge = x == 0 || x == xCount - 1;
            if (centerLane) return FloorMetalPlain;
            return sideEdge ? FloorPlates : FloorDark;
        }
        return FloorDark;
    }

    static void BuildFloorRouteMarkings(Transform root)
    {
        if (!TryFrame("Lower Kill Ring Floor", out Frame floor))
            return;

        Transform group = Group("01B Continuous Floor Route Markings", root);
        float y = floor.center.y + floor.size.y * 0.5f + 0.018f;
        Material paint = Materials["NightOwl_Native_RoutePaint"];

        // Two continuous painted boundaries turn the central cross from a tile
        // pattern into four readable approach lanes, matching the showcase floor.
        for (int step = -9; step <= 9; step++)
        {
            float offset = step * 4f;
            InstantiateAtAuthoredOrigin($"North South Route Left {step + 10:00}", DecalLine, group, new Vector3(-4f, y, offset), Quaternion.identity, 1f, paint);
            InstantiateAtAuthoredOrigin($"North South Route Right {step + 10:00}", DecalLine, group, new Vector3(4f, y, offset), Quaternion.identity, 1f, paint);
            InstantiateAtAuthoredOrigin($"East West Route Left {step + 10:00}", DecalLine, group, new Vector3(offset, y + 0.002f, -4f), Quaternion.Euler(0f, 90f, 0f), 1f, paint);
            InstantiateAtAuthoredOrigin($"East West Route Right {step + 10:00}", DecalLine, group, new Vector3(offset, y + 0.002f, 4f), Quaternion.Euler(0f, 90f, 0f), 1f, paint);
        }
    }

    static void AddNativeFascia(Transform parent, string targetName, Frame frame, float scale)
    {
        float module = 4f * scale;
        int xCount = Mathf.Max(1, Mathf.RoundToInt(frame.size.x / module));
        int zCount = Mathf.Max(1, Mathf.RoundToInt(frame.size.z / module));
        float y = -frame.size.y * 0.5f + 0.5f * scale;

        AddNativeRun(parent, targetName + " Front Fascia", WallAccent, frame.center + frame.rotation * new Vector3(0f, y, frame.size.z * 0.5f), frame.rotation * Quaternion.Euler(0f, 90f, 0f), xCount, scale);
        AddNativeRun(parent, targetName + " Back Fascia", WallAccent, frame.center + frame.rotation * new Vector3(0f, y, -frame.size.z * 0.5f), frame.rotation * Quaternion.Euler(0f, 90f, 0f), xCount, scale);
        AddNativeRun(parent, targetName + " Left Fascia", WallAccent, frame.center + frame.rotation * new Vector3(-frame.size.x * 0.5f, y, 0f), frame.rotation, zCount, scale);
        AddNativeRun(parent, targetName + " Right Fascia", WallAccent, frame.center + frame.rotation * new Vector3(frame.size.x * 0.5f, y, 0f), frame.rotation, zCount, scale);
    }

    static void AddNativeRun(Transform parent, string name, string asset, Vector3 center, Quaternion rotation, int count, float scale)
    {
        float cell = 4f * scale;
        float used = count * cell;
        for (int i = 0; i < count; i++)
        {
            Vector3 position = center + rotation * Vector3.forward * (-used * 0.5f + cell * (i + 0.5f));
            InstantiateNatural($"{name} {i + 1:00}", asset, parent, position, rotation, scale);
        }
    }

    static void AddNativeBridgeRails(Transform parent, string targetName, Frame frame)
    {
        bool alongZ = frame.size.z >= frame.size.x;
        float runLength = alongZ ? frame.size.z : frame.size.x;
        float side = (alongZ ? frame.size.x : frame.size.z) * 0.5f - 0.15f;
        Vector3 run = frame.rotation * (alongZ ? Vector3.forward : Vector3.right);
        Vector3 across = frame.rotation * (alongZ ? Vector3.right : Vector3.forward);
        Quaternion rotation = Quaternion.LookRotation(run, frame.rotation * Vector3.up);
        int count = Mathf.Max(1, Mathf.FloorToInt(runLength / 4f));
        float used = count * 4f;

        for (int sideSign = -1; sideSign <= 1; sideSign += 2)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 center = frame.center + across * side * sideSign + run * (-used * 0.5f + 2f + i * 4f) + frame.rotation * Vector3.up * (frame.size.y * 0.5f + 1.35f);
                InstantiateNatural($"{targetName} Rail {sideSign}-{i + 1:00}", RailStraight, parent, center, rotation, 1f);
            }
        }
    }

    static void BuildRamps(Transform root)
    {
        Transform group = Group("02 Native Stairs And Sloped Walkways", root);

        foreach (string targetName in RampTargets)
        {
            if (!TryFrame(targetName, out Frame frame))
                continue;

            Vector3 slope = frame.rotation * Vector3.forward;
            if (slope.y < 0f)
                slope = -slope;

            Vector3 horizontal = Vector3.ProjectOnPlane(slope, Vector3.up);
            float horizontalLength = horizontal.magnitude * frame.size.z;
            // Both ascent tiers use the same floor language as the connected deck.
            // This removes the isolated solid stair wedges visible in the arena.
            BuildNativeSlopedPanelRun(group, targetName, frame, horizontalLength);
        }
    }

    static void BuildAuthoredWideStairRun(Transform parent, string targetName, Frame frame, Vector3 slope)
    {
        Vector3 horizontal = Vector3.ProjectOnPlane(slope, Vector3.up).normalized;
        if (horizontal.sqrMagnitude < 0.001f)
            return;

        Vector3 lowEnd = frame.center - slope.normalized * (frame.size.z * 0.5f);
        float floorY = 0f;
        if (TryFrame("Lower Kill Ring Floor", out Frame lowerFloor))
            floorY = lowerFloor.center.y + lowerFloor.size.y * 0.5f;

        Vector3 origin = new Vector3(lowEnd.x, floorY, lowEnd.z);
        Quaternion rotation = Quaternion.LookRotation(horizontal, Vector3.up);
        // The tall module is 4 m wide, 6 m long and rises 3 m. Scaling it by
        // 4/3 gives the required 8 m run / 4 m rise without the oversized
        // two-times side slabs and railings used by the previous version.
        const float scale = 4f / 3f;
        const float moduleRun = 8f;
        const float moduleRise = 4f;
        const int segmentCount = 2;

        for (int segment = 0; segment < segmentCount; segment++)
        {
            Vector3 segmentOrigin = origin + horizontal * (moduleRun * segment) + Vector3.up * (moduleRise * segment);
            InstantiateAtAuthoredOrigin($"{targetName} Authored Stair {segment + 1}", Stairs4WideTall, parent, segmentOrigin, rotation, scale);
            InstantiateAtAuthoredOrigin($"{targetName} Authored Stair Rails {segment + 1}", StairRails4WideTall, parent, segmentOrigin, rotation, scale);
        }
    }

    static void BuildNativeSlopedPanelRun(Transform parent, string targetName, Frame frame, float horizontalLength)
    {
        int lengthCount = Mathf.Max(1, Mathf.RoundToInt(frame.size.z / 4f));
        int widthCount = Mathf.Max(1, Mathf.FloorToInt(frame.size.x / 4f));
        float usedLength = lengthCount * 4f;
        float usedWidth = widthCount * 4f;

        for (int x = 0; x < widthCount; x++)
        {
            for (int z = 0; z < lengthCount; z++)
            {
                Vector3 local = new Vector3(-usedWidth * 0.5f + 2f + x * 4f, frame.size.y * 0.5f + 0.035f, -usedLength * 0.5f + 2f + z * 4f);
                InstantiateNatural($"{targetName} Sloped Panel {x + 1}-{z + 1}", FloorMetalPlain, parent, frame.center + frame.rotation * local, frame.rotation, 1f);
            }
        }

        Vector3 run = frame.rotation * Vector3.forward;
        Vector3 across = frame.rotation * Vector3.right;
        Quaternion rotation = Quaternion.LookRotation(run, frame.rotation * Vector3.up);
        int railCount = Mathf.Max(1, Mathf.FloorToInt(frame.size.z / 4f));
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < railCount; i++)
            {
                Vector3 center = frame.center + across * (frame.size.x * 0.5f - 0.15f) * side + run * (-railCount * 2f + 2f + i * 4f) + frame.rotation * Vector3.up * (frame.size.y * 0.5f + 1.35f);
                InstantiateNatural($"{targetName} Rail {side}-{i + 1}", RailStraight, parent, center, rotation, 1f);
            }
        }
    }

    static void BuildWalls(Transform root)
    {
        Transform group = Group("03 Origin-Snapped Quaternius Room Walls", root);
        const float moduleLength = 4f;
        const float storyHeight = 5f;

        foreach (string targetName in WallTargets)
        {
            if (!TryFrame(targetName, out Frame frame))
                continue;

            bool longX = frame.size.x >= frame.size.z;
            float runLength = longX ? frame.size.x : frame.size.z;
            Vector3 normal = frame.rotation * (longX ? Vector3.forward : Vector3.right);
            Vector3 inward = Vector3.Dot(normal, frame.center) >= 0f ? -normal : normal;
            Vector3 up = frame.rotation * Vector3.up;
            Vector3 run = Vector3.Cross(up, inward).normalized;
            Quaternion rotation = Quaternion.LookRotation(run, up);
            int runCount = Mathf.Max(1, Mathf.FloorToInt(runLength / moduleLength));
            int storyCount = Mathf.Clamp(Mathf.FloorToInt(frame.size.y / storyHeight), 1, 5);
            float usedRun = runCount * moduleLength;
            Vector3 baseOrigin = frame.center - up * (frame.size.y * 0.5f);

            for (int story = 0; story < storyCount; story++)
            {
                for (int i = 0; i < runCount; i++)
                {
                    float offset = -usedRun * 0.5f + moduleLength * (i + 0.5f);
                    bool gateOpening = story == 0 && Mathf.Abs(offset) < 4.1f;
                    if (gateOpening)
                        continue;

                    string asset;
                    if ((i + story * 2) % 11 == 5)
                        asset = WallAstraWindow;
                    else if (i % 6 == 0)
                        asset = WallAstraDivided;
                    else
                        asset = WallAstraFlat;

                    // These Quaternius parts share one authored origin. WallAstra
                    // occupies Y 0-3, TopAstra occupies Y 3-5 and BottomMetal is
                    // the floor trim. They must receive the exact same transform.
                    Vector3 origin = baseOrigin + run * offset + up * (story * storyHeight);
                    InstantiateAtAuthoredOrigin($"{targetName} Story {story + 1:00} Wall {i + 1:00}", asset, group, origin, rotation, 1f);
                    InstantiateAtAuthoredOrigin($"{targetName} Story {story + 1:00} Bottom {i + 1:00}", WallBottomMetal, group, origin, rotation, 1f);
                    InstantiateAtAuthoredOrigin($"{targetName} Story {story + 1:00} Top {i + 1:00}", WallTopAstra, group, origin, rotation, 1f);

                    if (i % 4 == 0)
                    {
                        // Column_Astra uses the same 3 m vertical grid but its
                        // origin is the bay center, so shift it onto the wall face.
                        InstantiateAtAuthoredOrigin(
                            $"{targetName} Story {story + 1:00} Vertical Frame {i + 1:00}",
                            ColumnAstra,
                            group,
                            origin + inward * 1.82f,
                            rotation,
                            1f);
                    }
                }
            }
        }
    }

    static void BuildGates(Transform root)
    {
        Transform group = Group("04 Native Breach Gates", root);
        AddGate(group, "North", Quaternion.Euler(0f, 180f, 0f));
        AddGate(group, "South", Quaternion.identity);
        AddGate(group, "East", Quaternion.Euler(0f, -90f, 0f));
        AddGate(group, "West", Quaternion.Euler(0f, 90f, 0f));
    }

    static void AddGate(Transform parent, string direction, Quaternion rotation)
    {
        GameObject source = Find("Spawn Gate " + direction);
        if (source == null)
            return;

        Vector3 center = source.transform.position + Vector3.up * 1.05f;
        float scale = 1.45f;
        InstantiateNatural($"Gate {direction} Native Tall Frame", DoorFrame, parent, center, rotation, scale);
        InstantiateNatural($"Gate {direction} Native Mechanical Door", DoorBlocked, parent, center + rotation * Vector3.forward * 0.3f, rotation, scale * 0.88f);
        InstantiateNatural($"Gate {direction} Access Terminal", PropAccess, parent, center + rotation * new Vector3(4.2f, -1f, -0.55f), rotation, 1.15f);
        InstantiateNatural($"Gate {direction} Vent", PropVent, parent, center + rotation * new Vector3(0f, 4.25f, -0.42f), rotation, 1.3f);
        // Breach-field glow and spill lighting are intentionally postponed until
        // the gate module placement has passed the neutral-light geometry review.
    }

    static void BuildCore(Transform root)
    {
        GameObject source = Find("Steam Arc Core");
        if (source == null)
            return;

        Transform group = Group("05 Native Core Reactor", root);
        Vector3 core = source.transform.position;
        InstantiateNatural("Core Native Round Machine Deck", FloorRound, group, core - Vector3.up * 3.2f, Quaternion.identity, 2.25f);
        InstantiateNatural("Core Native Central Pipe Spine", ColumnPipes, group, core - Vector3.up * 1.2f, Quaternion.identity, 1.45f);

        for (int i = 0; i < 8; i++)
        {
            Quaternion rotation = Quaternion.Euler(0f, i * 45f, 0f);
            Vector3 pylon = core + rotation * Vector3.forward * 5.1f - Vector3.up * 1.5f;
            InstantiateNatural($"Core Native Pylon {i + 1}", i % 2 == 0 ? ColumnAstra : ColumnPipes, group, pylon, rotation, 1.15f);
            InstantiateNatural($"Core Native Clamp {i + 1}", PropClamp, group, core + rotation * Vector3.forward * 3.1f + Vector3.up * 0.8f, rotation, 1.2f);
        }

        CreateGlowCylinder("Core Cyan Containment Field", group, core, new Vector3(2.2f, 3.8f, 2.2f), Materials["NightOwl_Native_Hologram"]);
        CreateGlowCylinder("Core Magenta Energy Ring", group, core - Vector3.up * 2.9f, new Vector3(4.1f, 0.07f, 4.1f), Materials["NightOwl_Native_Magenta"]);
        CreateGlowCylinder("Core Cyan Upper Ring", group, core + Vector3.up * 2.9f, new Vector3(4.1f, 0.07f, 4.1f), Materials["NightOwl_Native_Cyan"]);
    }

    static void BuildTurretSockets(Transform root)
    {
        Transform group = Group("06 Native Turret Sockets", root);
        for (int index = 1; index <= 32; index++)
        {
            GameObject pad = Find($"Turret Pad {index:00}");
            if (pad == null)
                continue;

            Bounds bounds = GetWorldBounds(pad);
            Vector3 center = new Vector3(bounds.center.x, bounds.max.y + 0.08f, bounds.center.z);
            Quaternion rotation = Quaternion.Euler(0f, index * 31f, 0f);
            InstantiateNatural($"Turret {index:00} Native Round Socket", FloorRound, group, center, rotation, 0.92f);
            InstantiateNatural($"Turret {index:00} Native Cable", index % 2 == 0 ? PropCable1 : PropCable3, group, center + rotation * new Vector3(1.1f, 0.2f, -1.05f), rotation, 0.85f);
            InstantiateNatural($"Turret {index:00} Native Service Light", PropLight, group, center + rotation * new Vector3(0f, 0.28f, 1.25f), rotation, 0.9f);
        }
    }

    static void BuildCommandDeck(Transform root)
    {
        if (!TryFrame("Player High Command Deck", out Frame deck))
            return;

        Transform group = Group("07 Native Command Deck", root);
        Vector3 top = deck.center + deck.rotation * Vector3.up * (deck.size.y * 0.5f);
        Vector3 forward = deck.rotation * Vector3.forward;
        Vector3 right = deck.rotation * Vector3.right;

        for (int side = -1; side <= 1; side += 2)
            InstantiateNatural($"Command Native Computer {side}", PropComputer, group, top + right * 5.5f * side - forward * 4f + Vector3.up * 1f, deck.rotation, 1.35f);

        AddNativeRun(group, "Command Rear Astra Wall", WallAstraWindow, top - forward * (deck.size.z * 0.48f) + Vector3.up * 1.5f, deck.rotation * Quaternion.Euler(0f, 90f, 0f), Mathf.Max(1, Mathf.FloorToInt(deck.size.x / 4f)), 1f);
        AddNativeRun(group, "Command Rear Cable Crown", WallCables, top - forward * (deck.size.z * 0.46f) + Vector3.up * 4.1f, deck.rotation * Quaternion.Euler(0f, 90f, 0f), Mathf.Max(1, Mathf.FloorToInt(deck.size.x / 8f)), 2f);
        CreateGlowPanel("Command Cyan Tactical Glass", group, top - forward * (deck.size.z * 0.43f) + Vector3.up * 2.1f, deck.rotation, new Vector3(9f, 1.25f, 0.035f), Materials["NightOwl_Native_Hologram"]);
    }

    static void BuildIntegratedNeon(Transform root)
    {
        Transform group = Group("08 Native Decals And Integrated Neon", root);
        string[] targets = { "North Upper Machine Gallery", "South Upper Machine Gallery", "East Upper Machine Gallery", "West Upper Machine Gallery", "Player High Command Deck" };

        for (int i = 0; i < targets.Length; i++)
        {
            if (!TryFrame(targets[i], out Frame frame))
                continue;

            Vector3 top = frame.center + frame.rotation * Vector3.up * (frame.size.y * 0.5f + 0.08f);
            Quaternion rotation = frame.rotation * (frame.size.x > frame.size.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
            InstantiateNatural(targets[i] + " Native Cyan Route Decal", DecalLine, group, top, rotation, 1f, Materials["NightOwl_Native_Cyan"]);
            InstantiateNatural(targets[i] + " Native Magenta Logo", DecalLogo, group, top + frame.rotation * Vector3.right * 2.2f, frame.rotation, 1f, Materials["NightOwl_Native_Magenta"]);
        }
    }

    static GameObject InstantiateNatural(string name, string path, Transform parent, Vector3 center, Quaternion rotation, float uniformScale, Material overrideMaterial = null)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius Unity asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(center, rotation);
        instance.transform.localScale = Vector3.one * uniformScale;

        Bounds local = GetLocalBounds(instance);
        instance.transform.position = center - rotation * (local.center * uniformScale);

        if (overrideMaterial != null)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = overrideMaterial;
        }
        return instance;
    }

    static GameObject InstantiateAtAuthoredOrigin(string name, string path, Transform parent, Vector3 origin, Quaternion rotation, float uniformScale, Material overrideMaterial = null)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius authored-origin asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(origin, rotation);
        instance.transform.localScale = Vector3.one * uniformScale;
        if (overrideMaterial != null)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = overrideMaterial;
        }
        return instance;
    }

    static GameObject InstantiateNaturalFlushXFace(string name, string path, Transform parent, Vector3 desiredFaceCenter, Quaternion rotation, float uniformScale, Vector3 inward)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Missing Quaternius Unity wall asset: " + path);
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            instance = Object.Instantiate(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.SetPositionAndRotation(desiredFaceCenter, rotation);
        instance.transform.localScale = Vector3.one * uniformScale;

        Bounds local = GetLocalBounds(instance);
        bool positiveXFacesInward = Vector3.Dot(rotation * Vector3.right, inward) >= 0f;
        float faceX = positiveXFacesInward ? local.max.x : local.min.x;
        Vector3 localFaceCenter = new Vector3(faceX, local.center.y, local.center.z);
        instance.transform.position = desiredFaceCenter - rotation * (localFaceCenter * uniformScale);
        return instance;
    }

    static bool TryFrame(string name, out Frame frame)
    {
        frame = default;
        GameObject target = Find(name);
        if (target == null)
            return false;

        MeshFilter filter = target.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            Bounds mesh = filter.sharedMesh.bounds;
            Vector3 lossy = target.transform.lossyScale;
            frame.center = target.transform.TransformPoint(mesh.center);
            frame.rotation = target.transform.rotation;
            frame.size = Vector3.Scale(mesh.size, new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
            return true;
        }

        Bounds world = GetWorldBounds(target);
        frame.center = world.center;
        frame.rotation = target.transform.rotation;
        frame.size = world.size;
        return true;
    }

    static Bounds GetLocalBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(Vector3.zero, Vector3.one);

        Matrix4x4 rootInverse = root.transform.worldToLocalMatrix;
        Bounds result = new Bounds();
        bool initialized = false;
        foreach (Renderer renderer in renderers)
        {
            Bounds local = renderer.localBounds;
            Matrix4x4 matrix = rootInverse * renderer.localToWorldMatrix;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
                if (!initialized)
                {
                    result = new Bounds(point, Vector3.zero);
                    initialized = true;
                }
                else result.Encapsulate(point);
            }
        }
        return result;
    }

    static Bounds GetWorldBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(target.transform.position, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    static GameObject Find(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject gameObject in Resources.FindObjectsOfTypeAll<GameObject>())
            if (gameObject.name == name && gameObject.scene.IsValid() && gameObject.scene == scene)
                return gameObject;
        return null;
    }

    static void SetOriginalVisualsEnabled(bool enabled)
    {
        foreach (string rootName in VisualHierarchyRoots)
        {
            GameObject root = Find(rootName);
            if (root == null) continue;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = enabled;
                EditorUtility.SetDirty(renderer);
            }
        }
    }

    static void ConfigureOriginalCollidersForReconstruction()
    {
        HashSet<string> structuralNames = new HashSet<string>(FloorTargets);
        foreach (string name in RampTargets) structuralNames.Add(name);
        foreach (string name in WallTargets) structuralNames.Add(name);

        GameObject arena = Find("Arena Shell");
        if (arena != null)
        {
            foreach (Collider collider in arena.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = structuralNames.Contains(collider.gameObject.name);
                EditorUtility.SetDirty(collider);
            }
        }

        // The old gate was assembled from colliding glow planes, labels, ribs and pipes.
        // Spawning/pathing uses route markers, so these decorative colliders must not remain invisible.
        SetHierarchyCollidersEnabled("Zombie Spawn Gates", false);

        GameObject core = Find("Upper Core Defense Zone");
        if (core != null)
        {
            foreach (Collider collider in core.GetComponentsInChildren<Collider>(true))
            {
                bool gameplayTrigger = collider.gameObject.name == "Steam Arc Core" || collider.gameObject.name == "Core Shield Volume Blockout";
                collider.enabled = gameplayTrigger;
                EditorUtility.SetDirty(collider);
            }
        }

        GameObject pads = Find("Turret Placement Pads");
        if (pads != null)
        {
            int exactPadNameLength = "Turret Pad 00".Length;
            foreach (Collider collider in pads.GetComponentsInChildren<Collider>(true))
            {
                string objectName = collider.gameObject.name;
                collider.enabled = objectName.StartsWith("Turret Pad ") && objectName.Length == exactPadNameLength;
                EditorUtility.SetDirty(collider);
            }
        }

        SetHierarchyCollidersEnabled("Cyber-Steam Atmosphere Props", false);
        SetHierarchyCollidersEnabled("Intentional Map Composition V2", false);
        SetHierarchyCollidersEnabled("Cyber-Steam Design Pass", false);
        SetHierarchyCollidersEnabled("NightOwl Cyber-Steam Art Dressing V1", false);
        SetHierarchyCollidersEnabled("NightOwl Clean Cyber-Steam Design V1", false);
        SetHierarchyCollidersEnabled("NightOwl Modular Model Dressing V1", false);
        SetHierarchyCollidersEnabled("NightOwl Cable Wiring Dressing V1", false);
    }

    static void RestoreOriginalColliderState()
    {
        SetHierarchyCollidersEnabled("Arena Shell", true);
        SetHierarchyCollidersEnabled("Upper Core Defense Zone", true);
        SetHierarchyCollidersEnabled("Zombie Spawn Gates", true);
        SetHierarchyCollidersEnabled("Turret Placement Pads", true);
        SetHierarchyCollidersEnabled("Cyber-Steam Atmosphere Props", true);
        SetHierarchyCollidersEnabled("Intentional Map Composition V2", true);
        SetHierarchyCollidersEnabled("Cyber-Steam Design Pass", true);
        SetHierarchyCollidersEnabled("NightOwl Cyber-Steam Art Dressing V1", true);
        SetHierarchyCollidersEnabled("NightOwl Clean Cyber-Steam Design V1", true);
        SetHierarchyCollidersEnabled("NightOwl Modular Model Dressing V1", true);
        SetHierarchyCollidersEnabled("NightOwl Cable Wiring Dressing V1", true);
    }

    static void SetHierarchyCollidersEnabled(string rootName, bool enabled)
    {
        GameObject root = Find(rootName);
        if (root == null) return;
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = enabled;
            EditorUtility.SetDirty(collider);
        }
    }

    static void DestroyGeneratedRoots()
    {
        DestroyNamed(RootName);
        DestroyNamed(StretchedRootName);
        DestroyNamed(OverlayRootName);
    }

    static void DestroyNamed(string name)
    {
        GameObject target = Find(name);
        if (target != null) Object.DestroyImmediate(target);
    }

    static void DisableGeneratedColliders(Transform root)
    {
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
    }

    static Transform Group(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent);
        return group;
    }

    static bool CanLoad(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
    }

    static void CreateGlowPanel(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = name;
        panel.transform.SetParent(parent);
        panel.transform.SetPositionAndRotation(position, rotation);
        panel.transform.localScale = scale;
        panel.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(panel.GetComponent<Collider>());
    }

    static void CreateGlowCylinder(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent);
        cylinder.transform.position = position;
        cylinder.transform.localScale = scale;
        cylinder.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
    }

    static void EnsureMaterials()
    {
        EnsureFolder("Assets", "Art");
        EnsureFolder("Assets/Art", "Materials");
        EnsureFolder("Assets/Art/Materials", "CyberSteamDressing");
        Materials["NightOwl_Native_Cyan"] = Material("NightOwl_Native_Cyan", new Color(0.025f, 0.8f, 1f), new Color(0.08f, 4.8f, 6f));
        Materials["NightOwl_Native_Magenta"] = Material("NightOwl_Native_Magenta", new Color(0.9f, 0.025f, 0.68f), new Color(4.8f, 0.06f, 3.6f));
        Materials["NightOwl_Native_Red"] = Material("NightOwl_Native_Red", new Color(1f, 0.015f, 0.008f), new Color(5.5f, 0.035f, 0.012f));
        Materials["NightOwl_Native_Hologram"] = Material("NightOwl_Native_Hologram", new Color(0.04f, 0.62f, 1f, 0.4f), new Color(0.1f, 3.6f, 5.2f));
        Materials["NightOwl_Native_RoutePaint"] = OpaqueMaterial("NightOwl_Native_RoutePaint", new Color(0.92f, 0.48f, 0.055f));
    }

    static Material OpaqueMaterial(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_Color", color);
        material.SetFloat("_Metallic", 0.12f);
        material.SetFloat("_Glossiness", 0.28f);
        material.DisableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", Color.black);
        material.renderQueue = -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material Material(string name, Color color, Color emission)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_Color", color);
        material.SetFloat("_Metallic", 0.05f);
        material.SetFloat("_Glossiness", 0.35f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", emission);
        if (name.Contains("Hologram"))
        {
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", 5);
            material.SetInt("_DstBlend", 10);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
    }
}
