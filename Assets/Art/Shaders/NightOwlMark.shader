// The mark of a blow landing (NOVfx.Mark), drawn on a quad turned to the camera over the finished picture, at the
// screen's own resolution: a star of needles, brush strokes swept through it along the quad's x, impact dashes
// standing off it and, for a kill, thin circles opening out. The star, the dashes and the circles are white, the
// strokes and their drops _Tint; everything has a hairline of black round it and edges a pixel soft.
//   _Mark   x how far through its life (0..1)   y the seed of this drawing of it (it is redrawn as it is held)
//           z 1 = a kill   w the seed of the strokes, which keep their place from drawing to drawing
Shader "NightOwl/Mark"
{
    Properties
    {
        _Tint ("Stroke colour", Color) = (1,1,1,1)
        _Mark ("Progress, Seed, Kill, Stroke seed", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Tint, _Mark;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // value noise along x that repeats every `wrap` cells
            float noise(float x, float row, float wrap)
            {
                float i = floor(x), f = x - i;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash(float2(i - wrap * floor(i / wrap), row)), hash(float2(i + 1.0 - wrap * floor((i + 1.0) / wrap), row)), f);
            }

            // pixels from the edge of the shape whose inside is d > 0
            float pixels(float d) { return d / max(length(float2(ddx(d), ddy(d))), 1e-6); }

            float4 frag(v2f i) : SV_Target
            {
                float2 q = i.uv * 2.0 - 1.0;
                float r = length(q) + 1e-5, turn = atan2(q.y, q.x) / 6.2831853 + 0.5;
                float k = _Mark.x, seed = _Mark.y, kill = _Mark.z, held = _Mark.w;
                float fold = smoothstep(0.55, 1.0, k);
                float reach = lerp(0.4, 0.36, kill);

                // the star: needles of uneven length round a small heart, two or three of them long
                float n = lerp(10.0, 12.0, kill);
                float t = turn * n, cell = floor(t), f = t - cell;
                cell -= n * floor(cell / n);
                float lean = 0.35 + 0.3 * hash(float2(cell + 31.0, seed));
                float tri = f < lean ? f / lean : (1.0 - f) / (1.0 - lean);
                float tip = reach * (0.45 + 0.55 * hash(float2(cell, seed)) + 0.4 * step(0.8, hash(float2(cell + 5.0, seed))));
                float heart = reach * 0.2;
                float white = (heart + (tip - heart) * pow(tri, 1.35)) * (1.0 - fold) - r;

                // impact dashes standing off the star, moving out
                float m = lerp(12.0, 18.0, kill);
                t = turn * m + hash(float2(seed, 7.0));
                cell = floor(t);
                f = t - cell;
                cell -= m * floor(cell / m);
                float h1 = hash(float2(cell, seed + 11.0)), h2 = hash(float2(cell, seed + 13.0)), h3 = hash(float2(cell, seed + 17.0));
                float u = saturate((r - reach * (1.3 + 0.35 * h1) - 0.14 * k) / (0.08 + 0.22 * h2 * h2));
                float dash = (0.007 + 0.008 * h3) * pow(sin(u * 3.14159265), 0.7) * (1.0 - 0.8 * fold) * step(0.45, h1);
                white = max(white, dash - abs(f - 0.5) * (6.2831853 / m) * r);

                // a kill: thin circles opening out, each off-centre, their line swelling and trailing off
                float open = 1.0 - pow(1.0 - saturate(k / 0.75), 3.0);
                for (int c = 0; c < 4; c++)
                {
                    float2 at = q - (float2(hash(float2(held + c, 21.0)), hash(float2(held + c, 23.0))) - 0.5) * 0.22;
                    float ang = atan2(at.y, at.x) / 6.2831853 + 0.5;
                    float wobble = 1.0 + 0.03 * (noise(ang * 5.0 + seed + c, c * 3.0, 5.0) - 0.5);
                    float weight = noise(ang * 4.0 + seed * 2.0 + c * 7.0, 1.0 + c, 4.0);
                    float size = c == 0 ? 0.42 : c == 1 ? 0.58 : c == 2 ? 0.7 : 0.86, pen = c == 0 ? 0.009 : c == 1 ? 0.005 : c == 2 ? 0.011 : 0.006;
                    float thick = pen * (0.4 + 1.2 * weight) * saturate((weight - 0.38) * 4.0) * (1.0 - k * k) * kill;
                    white = max(white, thick - abs(length(at) - size * (0.3 + 0.7 * open) * wobble));
                }

                // brush strokes swept in through the star along x, thickest a third of the way along, a little bowed
                float tinted = -1.0;
                float swept = saturate(k / 0.1);
                for (int s = 0; s < 3; s++)
                {
                    float side = s - 1.0, a = side * (0.16 + 0.1 * hash(float2(s + 1.0, held + 9.0)));
                    float ca = cos(a), sa = sin(a);
                    float along = q.x * ca + q.y * sa;
                    float across = -q.x * sa + q.y * ca - side * 0.11 - (hash(float2(s + 2.0, held + 4.0)) - 0.5) * 0.05 - 0.12 * along * along;
                    float x = along / (0.95 - 0.2 * abs(side));
                    float width = (0.05 - 0.02 * abs(side)) * 1.3 * pow(saturate(1.0 - x), 0.5) * pow(saturate(1.0 + x), 1.8)
                        * (1.0 - 0.9 * fold) * saturate((2.0 * swept - 0.85 - x) / 0.15);
                    tinted = max(tinted, width - abs(across));
                }
                // and the drops they throw
                float thrown = 0.6 + 0.5 * saturate(k / 0.3);
                for (int d = 0; d < 9; d++)
                {
                    float2 at = float2(0.25 + 0.75 * hash(float2(d + 1.0, held + 31.0)), (hash(float2(d + 3.0, held + 33.0)) - 0.5) * 0.5) * thrown;
                    float size = hash(float2(d + 5.0, held + 35.0));
                    tinted = max(tinted, (0.008 + 0.022 * size * size) * (1.0 - fold) - length(q - at));
                }

                float unit = max(length(ddx(q)), 1e-6);
                // the slope says nothing in the middle of the star: nowhere there is nearer the edge than the heart is wide
                float pw = max(pixels(white), (heart * (1.0 - fold) - r) / unit), pt = pixels(tinted);
                // a jump in a field (between one dash and the next) is no edge: only what is within two pixels of one counts
                float aw = saturate(pw + 0.5) * step(-2.0 * unit, white), at2 = saturate(pt + 0.5) * step(-2.0 * unit, tinted);
                float3 rgb = lerp(_Tint.rgb * saturate(pt - 0.9) * at2, saturate(pw - 1.0), aw);
                return float4(rgb, aw + at2 * (1.0 - aw));
            }
            ENDCG
        }
    }
}
