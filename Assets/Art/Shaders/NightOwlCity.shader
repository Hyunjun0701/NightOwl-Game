// Distant megacity towers in the same pixel-art language as the near facades (NightOwl/Facade), at 2 px/m:
// dark panel bodies with 4 m bays x 3 m floors, two-pixel windows lit by whole office floors (not random dots),
// a cornice every eight floors, the odd neon band, and a lit trim line under the roof (box top, from object space).
Shader "NightOwl/City Tower"
{
    Properties
    {
        _BaseColor ("Body", Color) = (0.02,0.025,0.04,1)
        _WindowA ("Window Warm", Color) = (1,0.6,0.3,1)
        _WindowB ("Window Cyan", Color) = (0.3,0.9,1,1)
        _WindowC ("Window Magenta", Color) = (1,0.3,0.8,1)
        _Band ("Neon Band", Color) = (0.1,0.9,1,1)
        _Density ("Lit Density", Range(0,1)) = 0.35
        _Seed ("Seed", Float) = 0
        _Intensity ("Intensity", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float4 _BaseColor, _WindowA, _WindowB, _WindowC, _Band;
            float _Density, _Seed, _Intensity;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float top : TEXCOORD3;     // metres below the box top
                UNITY_FOG_COORDS(2)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.top = (0.5 - v.vertex.y) * length(float3(unity_ObjectToWorld[0].y, unity_ObjectToWorld[1].y, unity_ObjectToWorld[2].y));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // integer-grid hash (stable for large pixel coordinates)
            float H(float2 p)
            {
                float3 p3 = frac(float3(p.xyx + _Seed * 7.13) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                const float PX = 2.0;
                float3 n = normalize(i.wn);
                float3 body = _BaseColor.rgb;
                if (abs(n.y) > 0.8)
                {
                    float3 rc = body * 0.5;
                    UNITY_APPLY_FOG(i.fogCoord, rc);
                    return fixed4(rc, 1);
                }
                float2 uv = abs(n.x) > abs(n.z) ? i.wpos.zy : i.wpos.xy;
                float2 P = floor(uv * PX + 0.001);
                float2 bay = floor(P / float2(8, 6));
                float2 l = P - bay * float2(8, 6);              // pixel in the bay: x 0..7, y 0..5
                // panel body: one tone per 2x2-bay panel, seam rows at the floor line, faint grain
                float3 col = body * (0.85 + 0.3 * H(floor(bay / 2) + 3.0)) * (0.7 + 0.3 * saturate(n.y + 0.5));
                if (l.y < 1) col *= 0.6;
                bool cornice = fmod(abs(bay.y), 8.0) > 6.5;
                if (cornice && l.y > 3.5) col = body * 2.2;
                // windows: two 2x3 px per bay; offices light up a whole floor run (4 bays) at once
                bool win = !cornice && l.y >= 2 && l.y <= 4 && (l.x == 1 || l.x == 2 || l.x == 5 || l.x == 6);
                float run = H(float2(floor(bay.x / 4), bay.y) + 1.3);
                float lit = (run < _Density ? 1.0 : 0.0) * (H(bay + floor(l.x / 4) * 0.37) < 0.85 ? 1.0 : 0.0);
                lit = max(lit, H(bay * 1.7 + l.x) < _Density * 0.25 ? 1.0 : 0.0);
                float pick = H(float2(floor(bay.x / 4), bay.y) + 7.3);
                float3 wc = pick < 0.78 ? _WindowA.rgb : (pick < 0.94 ? _WindowB.rgb : _WindowC.rgb);
                if (win) col = lit > 0.5 ? wc * _Intensity * (0.55 + 0.45 * H(bay + 3.1)) * (l.y > 3.5 ? 0.75 : 1.0) : body * 0.45;
                // occasional neon band (one pixel row), and the lit trim under the roof
                float band = H(float2(floor(i.wpos.y / 9), 4.2)) > 0.93 && fmod(abs(P.y), 18.0) < 1 ? 1.0 : 0.0;
                col += _Band.rgb * band * 2.2;
                if (i.top > 0.5 && i.top < 1.0) col = _Band.rgb * 1.6;
                else if (i.top < 3.0) col = body * 1.6 * (l.x < 1 ? 0.6 : 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
