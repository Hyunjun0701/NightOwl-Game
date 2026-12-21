using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NightOwl
{
    // Hundreds of small HUD sprites (threat chevrons, radar blips) as ONE graphic: a single mesh rebuild per frame
    // instead of a canvas rebuild over hundreds of moving Image components.
    // Positions are canvas units relative to the rect centre; rotation in degrees around the quad pivot.
    public class NOQuadBatch : MaskableGraphic
    {
        public Texture tex;
        public Vector2 quadPivot = new Vector2(0.5f, 0.5f);

        struct Quad
        {
            public Vector2 p;
            public float size, rot;
            public Color32 c;
        }

        readonly List<Quad> quads = new List<Quad>(256);

        public override Texture mainTexture => tex != null ? tex : s_WhiteTexture;
        public int Count => quads.Count;

        public static NOQuadBatch Create(RectTransform parent, string name, Texture tex, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var b = go.AddComponent<NOQuadBatch>();
            b.tex = tex;
            b.quadPivot = pivot;
            b.raycastTarget = false;
            return b;
        }

        public void Begin() => quads.Clear();

        public void Add(Vector2 centreRelative, float size, float rotDeg, Color c) =>
            quads.Add(new Quad { p = centreRelative, size = size, rot = rotDeg, c = c });

        public void End() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 centre = rectTransform.rect.center;
            UIVertex v = UIVertex.simpleVert;
            for (int i = 0; i < quads.Count; i++)
            {
                var q = quads[i];
                float s = q.size;
                float x0 = -quadPivot.x * s, x1 = (1f - quadPivot.x) * s;
                float y0 = -quadPivot.y * s, y1 = (1f - quadPivot.y) * s;
                float rad = q.rot * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                Vector3 o = centre + q.p;
                int b = vh.currentVertCount;
                v.color = q.c;
                v.position = o + Rot(x0, y0, cs, sn); v.uv0 = new Vector4(0f, 0f); vh.AddVert(v);
                v.position = o + Rot(x0, y1, cs, sn); v.uv0 = new Vector4(0f, 1f); vh.AddVert(v);
                v.position = o + Rot(x1, y1, cs, sn); v.uv0 = new Vector4(1f, 1f); vh.AddVert(v);
                v.position = o + Rot(x1, y0, cs, sn); v.uv0 = new Vector4(1f, 0f); vh.AddVert(v);
                vh.AddTriangle(b, b + 1, b + 2);
                vh.AddTriangle(b, b + 2, b + 3);
            }
        }

        static Vector3 Rot(float x, float y, float cs, float sn) => new Vector3(x * cs - y * sn, x * sn + y * cs, 0f);
    }
}
