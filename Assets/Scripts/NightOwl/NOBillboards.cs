using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightOwl
{
    // The city's ad boards rotate their posters every few seconds with a short holo glitch,
    // so the skyline keeps moving instead of reading as static decals.
    public class NOBillboards : MonoBehaviour
    {
        readonly List<Material> boards = new List<Material>();
        readonly List<Texture> posters = new List<Texture>();
        static readonly int MainTex = Shader.PropertyToID("_MainTex"), Intensity = Shader.PropertyToID("_Intensity");

        void Start()
        {
            // runtime clones so editor play sessions never write into the material assets
            var clones = new Dictionary<Material, Material>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.name.StartsWith("Board_") || !m.HasProperty(MainTex)) continue;
                    if (!clones.TryGetValue(m, out var c))
                    {
                        c = new Material(m) { name = m.name + " (cycle)" };
                        clones[m] = c;
                        boards.Add(c);
                        var t = m.GetTexture(MainTex);
                        if (t != null && !posters.Contains(t)) posters.Add(t);
                    }
                    mats[i] = c;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            if (boards.Count > 0 && posters.Count > 1) StartCoroutine(Cycle());
        }

        IEnumerator Cycle()
        {
            int k = 0;
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(2.5f, 4.5f));
                var m = boards[Random.Range(0, boards.Count)];
                float baseI = m.GetFloat(Intensity);
                // glitch out, swap, flare back in
                for (int i = 0; i < 3; i++)
                {
                    m.SetFloat(Intensity, i % 2 == 0 ? 0.05f : baseI * 1.8f);
                    yield return new WaitForSeconds(0.05f);
                }
                k = (k + 1 + Random.Range(0, posters.Count - 1)) % posters.Count;
                m.SetTexture(MainTex, posters[k]);
                m.SetFloat(Intensity, baseI * 2.2f);
                yield return new WaitForSeconds(0.08f);
                m.SetFloat(Intensity, baseI);
            }
        }

    }
}
