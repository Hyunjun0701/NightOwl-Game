using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // Reads the authored arena (core, routes, pads, markers) out of the blockout scene.
    public class NOArena : MonoBehaviour
    {
        public static NOArena Instance { get; private set; }

        public Transform core;
        public Vector3 playerStart = new Vector3(0f, 14.6f, -32f);
        public Vector3 playerStartForward = Vector3.forward;
        public Vector3 shopPosition = new Vector3(-8f, 14.6f, -31f);
        public readonly Vector3[][] routes = new Vector3[4][];
        public readonly List<NOTurretPad> pads = new List<NOTurretPad>();

        public static int FloorMask { get; private set; }
        // map extents: 40 for the compact arena, 96 for the Sector 7 city map
        public static float MapHalf { get; private set; } = 40f;
        public static bool IsCity { get; private set; }
        public static bool IsMegacity { get; private set; }
        public static float LaneScale => IsCity ? 2f : 1f;
        public readonly List<Rect> buildings = new List<Rect>();

        void Awake()
        {
            Instance = this;
            FloorMask = ~(LayerMask.GetMask("Enemy", "Player", "DeadEnemy", "Exp", "Money", "Weapon", "Ignore Raycast", "UI") | NOLayers.FxMask | (1 << NOLayers.Horde));
            IsCity = GameObject.Find("NightOwl City") != null;
            IsMegacity = GameObject.Find("Outer Districts") != null;
            MapHalf = IsMegacity ? 240f : IsCity ? 96f : 40f;
            Discover();
            BakeNavMesh();
        }

        public static bool NavReady { get; private set; }

        void BakeNavMesh()
        {
            NavReady = false;
            // megacity: the mesh is baked in the editor (see NightOwlArenaBuilder.BakeCityNavMesh)
            var baked = FindAnyObjectByType<NOBakedNavMesh>();
            if (baked != null && baked.data != null)
            {
                NavMesh.AddNavMeshData(baked.data);
                NavReady = true;
                Debug.Log("[NightOwl] NavMesh loaded from baked asset");
                return;
            }
            // jump pads are triggers - keep them out of the walkable geometry
            foreach (var jp in FindObjectsByType<NOJumpPad>(FindObjectsInactive.Exclude)) jp.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            int mask = ~(LayerMask.GetMask("Enemy", "Player", "DeadEnemy", "Exp", "Money", "Weapon", "Ignore Raycast", "UI", "Turret", "MainCenter", "TurretPlace") | (1 << NOLayers.Horde));
            var bounds = IsCity ? new Bounds(new Vector3(0f, 12f, 0f), new Vector3(MapHalf * 2f + 6f, 30f, MapHalf * 2f + 6f))
                                : new Bounds(new Vector3(0f, 14f, 0f), new Vector3(96f, 40f, 96f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(src => src.component is Collider c && (c.isTrigger || c.GetComponentInParent<NOBlastDoorMarker>() != null || c.transform.parent != null && c.transform.parent.name.StartsWith("Blast Door")));
            // Recast only rasterises surfaces: the inside of a closed box stays "open" and gets a walkable floor.
            // Carve every solid volume (buildings, halls, containers, tanks...) with a not-walkable modifier box
            // that stops just under its top face, so rooftops stay walkable but the interiors don't.
            int carved = 0;
            int count = sources.Count;
            for (int i = 0; i < count; i++)
            {
                if (!(sources[i].component is Collider c) || c.isTrigger) continue;
                Bounds wb;
                Matrix4x4 m;
                Vector3 size;
                if (c is BoxCollider bc)
                {
                    Vector3 ls = bc.transform.lossyScale;
                    size = Vector3.Scale(bc.size, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                    Vector3 up = bc.transform.up;
                    // only upright solid volumes (not ramps / slabs / thin walls)
                    if (Vector3.Dot(up, Vector3.up) < 0.98f || size.y < 1.2f || Mathf.Min(size.x, size.z) < 0.9f) continue;
                    size.y -= 0.35f;
                    Vector3 centre = bc.transform.TransformPoint(bc.center) - Vector3.up * 0.175f;
                    m = Matrix4x4.TRS(centre, bc.transform.rotation, Vector3.one);
                }
                else if (c is MeshCollider mc && mc.convex)
                {
                    wb = mc.bounds;
                    if (wb.size.y < 1.2f || Mathf.Min(wb.size.x, wb.size.z) < 0.9f) continue;
                    size = wb.size * 0.94f;
                    size.y = wb.size.y - 0.35f;
                    m = Matrix4x4.TRS(wb.center - Vector3.up * 0.175f, Quaternion.identity, Vector3.one);
                }
                else continue;
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, transform = m, size = size, area = 1 });
                carved++;
            }
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.8f;
            settings.agentClimb = 0.4f;
            settings.agentSlope = 48f;
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data != null)
            {
                NavMesh.AddNavMeshData(data);
                NavReady = true;
            }
            Debug.Log($"[NightOwl] NavMesh baked from {sources.Count} sources ({carved} solid volumes carved): {NavReady}");
        }

        void Discover()
        {
            var all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            core = all.FirstOrDefault(t => t.name == "Steam Arc Core");
            var start = all.FirstOrDefault(t => t.name == "Player Start Marker");
            if (start != null) playerStart = start.position + Vector3.up * 0.2f;
            if (core != null)
            {
                Vector3 f = core.position - playerStart;
                f.y = 0f;
                if (f.sqrMagnitude > 0.1f) playerStartForward = f.normalized;
            }
            var shop = all.FirstOrDefault(t => t.name == "Shop Console Marker" || t.name == "Shop Console Cyber-Steam Dressing");
            if (shop != null) shopPosition = shop.position;

            // Routes
            foreach (var route in FindObjectsByType<EnemyRoute>(FindObjectsInactive.Exclude))
            {
                int gate = GateIndex(route.name);
                if (gate < 0) continue;
                var pts = new List<Vector3>();
                if (route.SpawnPoint != null) pts.Add(route.SpawnPoint.position);
                for (int i = 0; i < route.WaypointCount; i++)
                {
                    var wp = route.GetWaypoint(i);
                    if (wp == null) continue;
                    if (pts.Count > 0 && (pts[pts.Count - 1] - wp.position).sqrMagnitude < 1f) continue;
                    pts.Add(wp.position);
                }
                routes[gate] = pts.ToArray();
            }
            for (int g = 0; g < 4; g++)
            {
                if (routes[g] == null || routes[g].Length == 0) routes[g] = FallbackRoute((Gate)g);
            }

            // Turret pads
            int padLayer = LayerMask.NameToLayer("TurretPlace");
            foreach (var t in all)
            {
                if (!t.name.StartsWith("Turret Pad ") || t.name.Length > 13) continue;
                if (padLayer >= 0 && t.gameObject.layer != padLayer) continue;
                var pad = t.GetComponent<NOTurretPad>();
                if (pad == null) pad = t.gameObject.AddComponent<NOTurretPad>();
                pads.Add(pad);
            }
            pads.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            // building footprints for the minimap
            string[] districtBlocks = { "Boiler Hall", "Infill Block", "Corner Block", "Band Block", "Wall Tower", "Terrace", "Warehouse", "Highway Deck", "Station Platform", "Ruined Tower", "Transformer", "Container", "Train Car", "Storage Tank", "Smokestack" };
            foreach (var t in all)
            {
                bool block = t.name == "Building Collider";
                if (!block && IsMegacity)
                    foreach (var n in districtBlocks) if (t.name == n) { block = true; break; }
                if (!block) continue;
                var bc = t.GetComponent<Collider>();
                if (bc == null) continue;
                var b = bc.bounds;
                buildings.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
            }
        }

        static int GateIndex(string name)
        {
            if (name.StartsWith("North")) return 0;
            if (name.StartsWith("East")) return 1;
            if (name.StartsWith("South")) return 2;
            if (name.StartsWith("West")) return 3;
            return -1;
        }

        static Vector3[] FallbackRoute(Gate g)
        {
            Vector3 dir = g == Gate.North ? Vector3.forward : g == Gate.East ? Vector3.right : g == Gate.South ? Vector3.back : Vector3.left;
            return new[] { dir * 34f + Vector3.up * 0.5f, dir * 8f + Vector3.up * 13f };
        }

        public Vector3 CorePosition => core != null ? core.position : new Vector3(0f, 16f, 0f);

        public Vector3 GatePosition(Gate g) => routes[(int)g][0];
    }

    // scene component that carries the editor-baked navmesh
    public class NOBakedNavMesh : MonoBehaviour
    {
        public NavMeshData data;
    }

    public class NOBlastDoorMarker : MonoBehaviour { }

    public static class NOLayers
    {
        public static int Enemy => LayerMask.NameToLayer("Enemy");
        public static int Player => LayerMask.NameToLayer("Player");
        public static int Turret => LayerMask.NameToLayer("Turret");
        public static int DeadEnemy => LayerMask.NameToLayer("DeadEnemy");
        public static int Pickup => LayerMask.NameToLayer("Money");
        public static int IgnoreRaycast => LayerMask.NameToLayer("Ignore Raycast");
        public static int FxMask => 1 << LayerMask.NameToLayer("Ignore Raycast");
        public static int EnemyMask => (1 << LayerMask.NameToLayer("Enemy")) | (1 << Horde);
        // horde hitboxes: an unnamed layer that collides with nothing (no trigger pairs for hundreds of movers)
        public const int Horde = 16;
        // effect shapes drawn over the finished picture by NOPixel's overlay camera (Unity's own TransparentFX layer)
        public const int Overlay = 1;

        // Everything a bullet can hit (world + enemies + turrets, not the player, pickups or corpses)
        public static int ShotMask => ~(LayerMask.GetMask("Player", "DeadEnemy", "Exp", "Money", "Weapon", "Ignore Raycast", "UI", "Shop", "TurretPlace") );
    }
}
