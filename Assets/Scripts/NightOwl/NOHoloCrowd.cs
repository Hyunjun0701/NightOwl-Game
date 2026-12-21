using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // Living-city dressing: translucent holo pedestrians stroll the sidewalks between waves and glitch out
    // ("evacuated") when the infected rise. Purely cosmetic, runs on every client.
    public class NOHoloCrowd : MonoBehaviour
    {
        class Walker
        {
            public Transform t;
            public Animator anim;
            public Material mat;
            public readonly List<Vector3> path = new List<Vector3>();
            public int corner;
            public float speed, wait, fade;
            public Color color;
        }

        const int Count = 28;
        readonly List<Walker> walkers = new List<Walker>();
        float visible = 1f;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        // any brighter and the overlapping limbs plus bloom burn the tint to a white ghost
        const float Glow = 0.28f;
        static readonly Color[] Tints = { new Color(0.2f, 0.85f, 1f), new Color(1f, 0.3f, 0.8f), new Color(0.5f, 1f, 0.75f), new Color(1f, 0.7f, 0.3f) };

        void Start()
        {
            var cfg = NOConfig.Instance;
            var shader = Shader.Find("NightOwl/Hologram");
            bool own = cfg.crowdModels != null && cfg.crowdModels.Length > 0 && cfg.crowdController != null;
            var models = own ? cfg.crowdModels : cfg.teammateModels;
            var controller = own ? cfg.crowdController : cfg.teammateController;
            if (shader == null || models == null || models.Length == 0 || controller == null) { enabled = false; return; }
            var core = NOGame.Instance.Arena != null ? NOGame.Instance.Arena.CorePosition : Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                var model = models[i % models.Length];
                if (model == null) continue;
                if (!RandomStreetPoint(core, out var p)) continue;
                var go = Instantiate(model, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                go.name = "Holo Pedestrian";
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    go.transform.localScale *= Random.Range(1.65f, 1.85f) / Mathf.Max(0.1f, b.size.y);
                }
                var c = Tints[Random.Range(0, Tints.Length)];
                var mat = new Material(shader);
                mat.SetColor("_Color", c);
                mat.SetFloat("_Intensity", Glow);
                mat.SetFloat("_Scan", 140f);
                mat.SetFloat("_Flicker", 0.25f);
                mat.SetFloat("_ScrollY", -0.4f);
                foreach (var r in rs)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);
                foreach (var tr in go.GetComponentsInChildren<Transform>()) tr.gameObject.layer = NOLayers.IgnoreRaycast;
                var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.CullCompletely;
                walkers.Add(new Walker { t = go.transform, anim = anim, mat = mat, color = c, speed = Random.Range(1.1f, 1.6f), wait = Random.Range(0f, 3f) });
            }
        }

        static bool RandomStreetPoint(Vector3 core, out Vector3 p)
        {
            for (int i = 0; i < 30; i++)
            {
                var probe = new Vector3(Random.Range(-80f, 80f), 0.5f, Random.Range(-80f, 80f));
                if (!NavMesh.SamplePosition(probe, out var hit, 3f, NavMesh.AllAreas) || hit.position.y > 1.5f) continue;
                if ((hit.position - core).sqrMagnitude < 14f * 14f) continue;
                p = hit.position;
                return true;
            }
            p = Vector3.zero;
            return false;
        }

        void Update()
        {
            var g = NOGame.Instance;
            if (g == null) return;
            float dt = Time.deltaTime;
            bool calm = g.State != GameState.Wave;
            visible = Mathf.MoveTowards(visible, calm ? 1f : 0f, dt * (calm ? 0.5f : 1.6f));
            var core = g.Arena != null ? g.Arena.CorePosition : Vector3.zero;
            foreach (var w in walkers)
            {
                bool on = visible > 0.01f;
                if (w.t.gameObject.activeSelf != on) w.t.gameObject.SetActive(on);
                if (!on) continue;
                // glitch-out: stuttering flicker while fading
                float glitch = visible < 1f && Random.value < 0.3f ? 0f : 1f;
                w.mat.SetFloat("_Intensity", Glow * visible * glitch);
                if (w.wait > 0f)
                {
                    w.wait -= dt;
                    w.anim.SetFloat(SpeedId, 0f, 0.2f, dt);
                    continue;
                }
                if (w.corner >= w.path.Count)
                {
                    w.path.Clear();
                    w.corner = 0;
                    w.wait = Random.Range(1f, 4f);
                    if (RandomStreetPoint(core, out var dest) && (dest - w.t.position).sqrMagnitude < 40f * 40f)
                    {
                        var np = new NavMeshPath();
                        if (NavMesh.CalculatePath(w.t.position, dest, NavMesh.AllAreas, np) && np.status == NavMeshPathStatus.PathComplete)
                            w.path.AddRange(np.corners);
                    }
                    continue;
                }
                Vector3 to = w.path[w.corner] - w.t.position;
                to.y = 0f;
                if (to.magnitude < 0.3f) { w.corner++; continue; }
                Vector3 step = to.normalized * w.speed * dt;
                w.t.position += step;
                if (w.corner < w.path.Count) w.t.position = new Vector3(w.t.position.x, Mathf.Lerp(w.t.position.y, w.path[w.corner].y, dt * 4f), w.t.position.z);
                w.t.rotation = Quaternion.Slerp(w.t.rotation, Quaternion.LookRotation(to), dt * 6f);
                w.anim.SetFloat(SpeedId, w.speed, 0.15f, dt);
            }
        }
    }
}
