using UnityEngine;

namespace NightOwl
{
    // Grav-lift: launches the player on a ballistic arc to a target point.
    [RequireComponent(typeof(Collider))]
    public class NOJumpPad : MonoBehaviour
    {
        public Vector3 target;
        public float apex = 5f;
        float cooldown;
        readonly Renderer[] liftRings = new Renderer[3];
        bool ringsShown = true;
        static Material ringBright, ringSoft;

        void Start()
        {
            // stacked dashed rings instead of a holo cylinder: the hologram's rim glow ignores _Intensity, so the beam
            // came out of the pixel pass as a solid orange drum seen from across the plaza
            ringBright ??= NOMaterials.Emissive(new Color(1f, 0.55f, 0.08f), 2f);
            ringSoft ??= NOMaterials.Emissive(new Color(1f, 0.55f, 0.08f), 1.2f);
            for (int k = 0; k < 3; k++)
            {
                // this trigger sits 0.8 m above the pad
                var ring = NOMaterials.Ring(transform, Vector3.up * (0.7f + k * 0.6f - 0.8f), 0.85f - k * 0.12f, 0.03f, k == 0 ? ringBright : ringSoft, 20, 0.5f);
                ring.gameObject.layer = NOLayers.IgnoreRaycast;
                liftRings[k] = ring.GetComponentInChildren<Renderer>();
                liftRings[k].gameObject.layer = NOLayers.IgnoreRaycast;
            }
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            // the stacked lift rings sit at 0.7-1.9 m: standing at the pad they ringed the eye as big glowing slabs
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 d = cam.transform.position - transform.position;
            bool show = new Vector2(d.x, d.z).sqrMagnitude > 2.2f * 2.2f || d.y > 2.5f;
            if (show == ringsShown) return;
            ringsShown = show;
            foreach (var r in liftRings) r.enabled = show;
        }

        void OnTriggerStay(Collider other)
        {
            if (cooldown > 0f) return;
            var player = other.GetComponentInParent<NOPlayer>();
            if (player == null || player.IsDead) return;
            cooldown = 1f;
            NOQuests.AddLife("lifts");
            player.Launch(BallisticVelocity(player.transform.position, target, apex, 24f));
            NOAudio.Instance.PlayUI(NOConfig.Instance.jumpPad != null ? NOConfig.Instance.jumpPad : NOConfig.Instance.waveStart, 0.5f);
            NOFx.Instance.Burst(transform.position, new Color(1f, 0.6f, 0.2f), 30);
        }

        public static Vector3 BallisticVelocity(Vector3 from, Vector3 to, float apexAbove, float gravity)
        {
            float top = Mathf.Max(from.y, to.y) + apexAbove;
            float up = Mathf.Sqrt(2f * gravity * (top - from.y));
            float tUp = up / gravity;
            float tDown = Mathf.Sqrt(2f * (top - to.y) / gravity);
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            Vector3 v = flat / (tUp + tDown);
            v.y = up;
            return v;
        }
    }
}
