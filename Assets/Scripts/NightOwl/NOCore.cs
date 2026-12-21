using UnityEngine;

namespace NightOwl
{
    // The Steam Arc Core the player defends.
    public class NOCore : MonoBehaviour
    {
        public float MaxHealth { get; private set; } = 2500f;
        public float Health { get; private set; }
        public float Health01 => Health / MaxHealth;
        public bool Destroyed { get; private set; }
        public float LastHitTime { get; private set; } = -99f;
        public Vector3 AttackPoint => transform.position + Vector3.down * 3f;

        Light pulseLight;
        Transform ringA, ringB;
        Renderer coreRenderer;
        MaterialPropertyBlock mpb;
        float hitFlash;
        float alarmCooldown;

        void Awake()
        {
            Health = MaxHealth;
            foreach (var c in GetComponents<Collider>()) c.isTrigger = true;
            foreach (var mb in GetComponents<MonoBehaviour>())
            {
                if (mb != this && (mb.GetType().Name == "MainCenter" || mb.GetType().Name == "HpManager")) mb.enabled = false;
            }
            coreRenderer = GetComponent<Renderer>();
            mpb = new MaterialPropertyBlock();
            BuildVisuals();
        }

        void BuildVisuals()
        {
            var root = new GameObject("Core Runtime FX").transform;
            root.position = transform.position;
            var lightGo = new GameObject("Core Pulse Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = Vector3.up * 1.5f;
            pulseLight = lightGo.AddComponent<Light>();
            pulseLight.type = LightType.Point;
            pulseLight.color = NOMaterials.Cyan;
            pulseLight.range = 18f;
            pulseLight.intensity = 2f;
            pulseLight.shadows = LightShadows.None;

            // kept well under the pixel pass's bloom threshold: at full strength the reactor washed half the plaza
            // (and any view of it from the dais) into one flat cyan block
            var cyan = NOMaterials.Emissive(NOMaterials.Cyan, 3f);
            var magenta = NOMaterials.Emissive(NOMaterials.Magenta, 2.5f);
            ringA = BuildRing(root, 3.4f, 0.12f, cyan, 0.5f);
            ringB = BuildRing(root, 4.2f, 0.08f, magenta, -1.2f);

            // vertical energy column
            var column = NOMaterials.Part(PrimitiveType.Cylinder, root, Vector3.up * 6f, new Vector3(1.1f, 9f, 1.1f), NOMaterials.Additive(new Color(0.05f, 0.3f, 0.35f, 0.16f)));
            column.name = "Core Energy Column";
            column.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var inner = NOMaterials.Part(PrimitiveType.Cylinder, root, Vector3.up * 6f, new Vector3(0.35f, 9f, 0.35f), NOMaterials.Emissive(new Color(0.5f, 1f, 1f), 3f));
            inner.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Transform BuildRing(Transform parent, float radius, float thickness, Material mat, float tilt)
        {
            var ring = new GameObject("Core Ring").transform;
            ring.SetParent(parent, false);
            ring.localPosition = Vector3.up * tilt;
            int segs = 28;
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                var seg = NOMaterials.Part(PrimitiveType.Cube, ring, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius),
                    new Vector3(thickness, thickness, radius * Mathf.PI * 2f / segs * 0.8f), mat, new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
                seg.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return ring;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 3f);
            alarmCooldown -= dt;
            float danger = 1f - Health01;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (2f + danger * 6f));
            // a hit used to spike the 18 m light to 4.5 and bloom the glass white, so every bite from the horde flooded
            // the whole plaza orange; the warning now reads as a red pulse on the reactor itself
            pulseLight.intensity = 0.9f + pulse * 0.6f + hitFlash * 1.1f;
            pulseLight.color = Color.Lerp(NOMaterials.Cyan, NOMaterials.Red, Mathf.Max(hitFlash, danger * 0.8f));
            if (ringA != null) ringA.Rotate(0f, dt * 30f, 0f);
            if (ringB != null) ringB.Rotate(0f, -dt * 45f, 0f);
            if (coreRenderer != null)
            {
                coreRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", Color.Lerp(NOMaterials.Cyan * 2f, NOMaterials.Red * 2.2f, hitFlash));
                coreRenderer.SetPropertyBlock(mpb);
            }
        }

        public void TakeDamage(float amount, Vector3 from)
        {
            if (Destroyed || NOArena.IsMegacity) return;   // survival: the reactor is just scenery
            var game = NOGame.Instance;
            if (game.State == GameState.Victory) return;
            Health = Mathf.Max(0f, Health - amount);
            hitFlash = 1f;
            LastHitTime = Time.time;
            NOAudio.Instance.PlayAt(NOConfig.Pick(NOConfig.Instance.coreHits) ?? NOConfig.Instance.coreHit, transform.position, 0.5f, Random.Range(0.9f, 1.1f), 1f, 60f);
            if (alarmCooldown <= 0f)
            {
                alarmCooldown = 15f;
                NOUI.Instance.CoreAlert();
            }
            if (Health <= 0f)
            {
                Destroyed = true;
                NOCombat.Explode(transform.position, 10f, 0f, false);
                NOFx.Instance.Explosion(transform.position + Vector3.up * 2f, 14f);
                game.OnCoreDestroyed();
            }
        }

        // client: mirror the host's core health
        public void SetHealth01(float v) => Health = Mathf.Clamp01(v) * MaxHealth;

        public void Repair(float fraction)
        {
            if (Destroyed) return;
            Health = Mathf.Min(MaxHealth, Health + MaxHealth * fraction);
        }

        public void AddMax(float amount)
        {
            MaxHealth += amount;
            Health += amount;
        }
    }
}
