using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // Co-op ping (middle mouse): mark an enemy, a chest or a spot for the whole squad.
    public class NOPing : MonoBehaviour
    {
        public static NOPing Instance { get; private set; }
        public enum Kind : byte { Spot, Enemy, Loot }

        class Mark
        {
            public Vector3 pos;
            public Kind kind;
            public float life;
            public Transform beam;
            public string who;
        }

        readonly List<Mark> marks = new List<Mark>();
        public static int Received;   // autotest: pings that arrived over the network
        public int Live => marks.Count;
        static readonly Color[] Colors = { new Color(0.4f, 0.95f, 1f), new Color(1f, 0.3f, 0.3f), new Color(1f, 0.78f, 0.3f) };
        static readonly string[] Labels = { "여기", "적!", "보급" };
        float cooldown;

        void Awake() => Instance = this;

        void Update()
        {
            float dt = Time.deltaTime;
            cooldown -= dt;
            var g = NOGame.Instance;
            if (g != null && g.Player != null && !g.Player.IsDead && NOInput.Bot == null && NOInput.Combat && Input.GetMouseButtonDown(2) && cooldown <= 0f)
            {
                cooldown = 0.6f;
                var cam = g.Player.Cam.transform;
                Vector3 pos = cam.position + cam.forward * 30f;
                Kind kind = Kind.Spot;
                if (Physics.Raycast(cam.position, cam.forward, out var hit, 150f, NOLayers.ShotMask, QueryTriggerInteraction.Collide))
                {
                    pos = hit.point;
                    if (hit.collider.GetComponentInParent<NOEnemy>() != null || hit.collider.GetComponent<NOHitbox>() != null) kind = Kind.Enemy;
                    else if (NOExploration.Instance != null && NOExploration.Instance.NearChest(hit.point)) kind = Kind.Loot;
                }
                Place(pos, kind, Net.NONetSession.Instance != null ? Net.NONetSession.Instance.LocalName : "");
                if (Net.NONetSession.Instance != null && (Net.NONetSession.IsHost || Net.NONetSession.IsClient)) Net.NONetSession.Instance.SendPing(pos, (byte)kind);
            }
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.life -= dt;
                if (m.beam != null) m.beam.localScale = new Vector3(0.12f, 6f * Mathf.Clamp01(m.life * 2f), 0.12f);
                if (m.life <= 0f)
                {
                    if (m.beam != null) Destroy(m.beam.gameObject);
                    marks.RemoveAt(i);
                }
            }
        }

        public void Place(Vector3 pos, Kind kind, string who)
        {
            // one live mark per kind keeps the HUD readable
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].kind == kind && (marks[i].pos - pos).sqrMagnitude < 9f) { if (marks[i].beam != null) Destroy(marks[i].beam.gameObject); marks.RemoveAt(i); }
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "Ping Beam";
            beam.layer = NOLayers.IgnoreRaycast;
            beam.transform.position = pos + Vector3.up * 3f;
            beam.GetComponent<Renderer>().sharedMaterial = NOMaterials.AdditiveInstance(new Color(Colors[(int)kind].r, Colors[(int)kind].g, Colors[(int)kind].b, 0.5f));
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marks.Add(new Mark { pos = pos, kind = kind, life = kind == Kind.Enemy ? 4f : 7f, beam = beam.transform, who = who });
            NOFx.Instance.Burst(pos + Vector3.up * 0.3f, Colors[(int)kind], 14);
            NOAudio.Instance.PlayUIPitched(NOSynth.Tick(), 0.7f, kind == Kind.Enemy ? 0.7f : 1.2f);
        }

        // HUD markers
        public void CollectPois(List<(Vector3 pos, string label, Color color)> into)
        {
            foreach (var m in marks)
                into.Add((m.pos + Vector3.up * 1.5f, string.IsNullOrEmpty(m.who) ? Labels[(int)m.kind] : $"{Labels[(int)m.kind]}  {m.who}", Colors[(int)m.kind]));
        }
    }
}
