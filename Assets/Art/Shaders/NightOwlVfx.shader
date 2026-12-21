// Stylised effect meshes (NOVfx): rings, domes, crowns, crescents and flashes drawn as hard-edged shapes of light
// that are eaten away by noise instead of fading. One material; every piece sets its look through a property block:
//   _Shape  0 band (mesh UV: u along / around, v across / up; vertex alpha = how much body the shape has there)
//           1 ring (quad, read as polar)   2 star (quad)   3 glow (quad)
//           4 blot (quad, laid on the ground): a splash folded down its middle, _Core when it lands, _Tint once it
//             has cooled, a line of _Core round it; erosion dries it up from the edge
//   _Tint   the body colour (HDR)          _Core  the hot inside (HDR)
//   _Cut    x erosion 0..1 (0 whole, 1 gone)   y ring's inner radius 0..1   z how far in the hot core starts
//           w opacity (0 = pure light, 1 = covers what is behind)
//   _Grain  x, y noise cells along u / v (x whole: closed shapes have no seam)   z, w its drift per second of age
//   _Age    x seconds since the piece appeared   y seed   z how much of the piece shows where the world hides it
//           (0 none; a ring lying on the ground keeps half: steps and slopes swallowed most of it)
//           w 1 = inked (bands and rings): a black line along its edges and it covers what is behind it
Shader "NightOwl/Vfx"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Core ("Core", Color) = (1,1,1,1)
        _Cut ("Erosion, Inner radius, Core depth, Opacity", Vector) = (0,0,0.15,0.5)
        _Grain ("Noise cells u v, drift u v", Vector) = (4,4,0,0)
        _Age ("Age, Seed", Vector) = (0,0,0,0)
        _Shape ("Shape", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        CGINCLUDE
            #include "UnityCG.cginc"
            float4 _Tint, _Core, _Cut, _Grain, _Age;
            float _Shape;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float body : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.body = v.color.a;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // value noise that repeats every `wrap` cells along x
            float noise(float2 p, float wrap)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - wrap * floor(i.x / wrap), x1 = (i.x + 1.0) - wrap * floor((i.x + 1.0) / wrap);
                float a = hash(float2(x0, i.y)), b = hash(float2(x1, i.y)), c = hash(float2(x0, i.y + 1.0)), d = hash(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // how far inside the blot `q` is: a lobed pool, the runs thrown out of it and the drops round it, the
            // same on both sides of its middle
            static const float BlotPool = 0.3;
            float blotField(float2 q)
            {
                float2 s = float2(abs(q.x), q.y);
                float seed = _Age.y, th = atan2(s.y, s.x + 1e-6) / 3.14159265;
                float pool = BlotPool + 0.22 * noise(float2(th * 3.0 + seed * 7.0, seed * 3.0), 64.0);
                float t = (th + 0.5) * 5.0, cell = floor(t), f = t - cell;
                float h = hash(float2(cell, seed + 5.0)), lean = 0.25 + 0.5 * hash(float2(cell + 17.0, seed));
                float tri = saturate(f < lean ? f / lean : (1.0 - f) / (1.0 - lean));
                float d = pool + max(0.0, 0.35 + 0.6 * h - pool) * tri * tri * tri * step(0.35, h) - length(s);
                for (int k = 0; k < 6; k++)
                {
                    float ang = (hash(float2(k + 1.0, seed + 9.0)) - 0.5) * 3.14159265;
                    float2 at = float2(cos(ang), sin(ang)) * (0.55 + 0.38 * hash(float2(k + 3.0, seed + 2.0)));
                    d = max(d, 0.035 + 0.06 * hash(float2(k + 7.0, seed + 4.0)) - length(s - at));
                }
                return d - _Cut.x * (0.5 + 0.6 * noise(s * 9.0 + float2(seed, seed * 2.0), 64.0));
            }

            // the blot; `qx`, `qy` are one pixel to the right and one down in q: its line is measured in pixels
            float4 blot(float2 q, float2 qx, float2 qy)
            {
                float d = blotField(q);
                float px = d / max(length(float2(blotField(q + qx) - d, blotField(q + qy) - d)), 1e-5);
                // the slope says nothing in the middle of the pool: nowhere is nearer the edge than the pool is wide
                px = max(px, (BlotPool - length(q) - _Cut.x * 1.1) / max(max(length(qx), length(qy)), 1e-5));
                float a = step(0.0, d);
                return float4((px < 1.2 ? _Core.rgb : lerp(_Core.rgb, _Tint.rgb, saturate(_Age.x / 1.2))) * a, a);
            }

            // the shapes of light: bands, rings, the four-point star, the glow
            float4 soft(v2f i)
            {
                float cut = _Cut.x;
                float2 q = i.uv * 2.0 - 1.0;
                float r = length(q);
                if (_Shape > 2.5)
                {
                    // glow: a soft disc that only dims
                    float g = saturate(1.0 - r);
                    g = g * g * (1.0 - cut);
                    return float4(lerp(_Tint.rgb, _Core.rgb, saturate(g * 2.0 - 0.5)) * g, g * _Cut.w);
                }
                if (_Shape > 1.5)
                {
                    // star: four long points round a heart; erosion pulls the points in
                    float s = saturate(1.0 - r) / (1.0 + 26.0 * abs(q.x * q.y)) + saturate(1.0 - r * 2.8) * 0.6;
                    float at = 0.05 + cut * 0.85;
                    float a = smoothstep(at, at + 0.05, s);
                    float hot = smoothstep(at + _Cut.z, at + _Cut.z + 0.05, s);
                    return float4(lerp(_Tint.rgb, _Core.rgb, hot) * a, a * _Cut.w);
                }
                float body = i.body;
                float2 g2 = i.uv;
                if (_Shape > 0.5)
                {
                    // ring: the band between the inner radius and the quad's rim, fullest along its outer edge
                    float inner = _Cut.y;
                    float across = saturate((r - inner) / max(1e-3, 1.0 - inner));
                    float soft = fwidth(r) * 1.5 + 1e-4;
                    body = smoothstep(inner - soft, inner + soft, r) * (1.0 - smoothstep(1.0 - soft * 2.0, 1.0, r)) * (0.5 + 0.5 * across);
                    g2 = float2(atan2(q.y, q.x) / 6.2831853 + 0.5, across);
                }
                float2 p = float2(g2.x * _Grain.x + _Grain.z * _Age.x + _Age.y * 7.0, g2.y * _Grain.y + _Grain.w * _Age.x + _Age.y * 3.0);
                float wrap = max(1.0, _Grain.x);
                float n = noise(p, wrap) * 0.7 + noise(p * 2.0 + 5.0, wrap * 2.0) * 0.3;
                float m = body * (0.3 + 0.7 * n);
                float a = smoothstep(cut, cut + 0.05, m) * step(1e-3, body);
                float hot = smoothstep(cut + _Cut.z, cut + _Cut.z + 0.05, m);
                float3 rgb = lerp(_Tint.rgb, _Core.rgb, hot);
                float opacity = _Cut.w;
                if (_Age.w > 0.5)
                {
                    // inked: black within a pixel and a half of the band's own edges and of where it is eaten away
                    float edge = min((m - cut) / max(fwidth(m), 1e-5), min(g2.y, 1.0 - g2.y) / max(fwidth(g2.y), 1e-5));
                    rgb *= step(1.5, edge);
                    opacity = 1.0;
                }
                return float4(rgb * a, a * opacity);
            }

            float4 shade(v2f i)
            {
                float2 q = i.uv * 2.0 - 1.0;
                float2 qx = ddx(q), qy = ddy(q);
                float4 o;
                if (_Shape > 3.5) o = blot(q, qx, qy);
                else o = soft(i);
                return o;
            }

            float4 frag(v2f i) : SV_Target { return shade(i); }

            float4 fragHidden(v2f i) : SV_Target
            {
                clip(_Age.z - 0.01);
                return shade(i) * _Age.z;
            }
        ENDCG
        // the part the world hides
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragHidden
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            ENDCG
        }
    }
}
