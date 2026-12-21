// Procedural night sky for the megacity: zenith-to-horizon gradient, warm/magenta city glow on the
// horizon, slow cloud layer lit from below by the neon, a haloed moon and twinkle-free stars.
Shader "NightOwl/Night Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.012,0.014,0.03,1)
        _Mid ("Mid Sky", Color) = (0.04,0.035,0.08,1)
        _Horizon ("Horizon Glow", Color) = (0.32,0.13,0.2,1)
        _HorizonWarm ("Horizon Warm", Color) = (0.5,0.24,0.12,1)
        _CloudLit ("Cloud Underlight", Color) = (0.42,0.2,0.32,1)
        _CloudDark ("Cloud Body", Color) = (0.03,0.028,0.05,1)
        _MoonDir ("Moon Direction", Vector) = (-0.35,0.42,0.84,0)
        _MoonColor ("Moon", Color) = (0.95,0.9,0.8,1)
        _StarDensity ("Stars", Range(0,1)) = 0.5
        _CloudSpeed ("Cloud Speed", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Zenith, _Mid, _Horizon, _HorizonWarm, _CloudLit, _CloudDark, _MoonDir, _MoonColor;
            float _StarDensity, _CloudSpeed;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float fbm(float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                // gradient: horizon glow (city light pollution) -> mid -> zenith
                float up = saturate(h);
                float3 col = lerp(_Mid.rgb, _Zenith.rgb, smoothstep(0.12, 0.75, up));
                float glow = exp(-max(h, 0) * 9.0);
                float az = atan2(d.x, d.z);
                float warm = 0.5 + 0.5 * sin(az * 2.0 + 0.7);
                col += lerp(_Horizon.rgb, _HorizonWarm.rgb, warm) * glow * 0.9;
                col = lerp(col, _Horizon.rgb * 0.35, saturate(-h * 6.0));   // below the horizon: murky glow

                // stars (only high up, cut by clouds later)
                float2 sp = d.xz / max(0.15, h) * 90.0;
                float star = step(1.0 - 0.012 * _StarDensity, hash21(floor(sp))) * smoothstep(0.25, 0.6, up);
                float2 fs = frac(sp) - 0.5;
                star *= saturate(1.0 - length(fs) * 3.0);

                // moon with halo
                float3 md = normalize(_MoonDir.xyz);
                float mdot = dot(d, md);
                float disc = smoothstep(0.9993, 0.9996, mdot);
                float crater = fbm(d.xy * 400.0) * 0.25;
                float halo = pow(saturate(mdot), 220.0) * 0.35 + pow(saturate(mdot), 18.0) * 0.06;
                col += _MoonColor.rgb * (disc * (0.85 - crater) + halo);

                // clouds: planar projection, lit from below by the city
                float2 cp = d.xz / max(0.06, h + 0.05) * 1.6 + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                float c = fbm(cp);
                float cov = smoothstep(0.48, 0.8, c) * smoothstep(0.0, 0.18, h) * (1.0 - smoothstep(0.55, 0.95, up));
                float under = saturate(1.0 - up * 2.2);
                float3 cloud = lerp(_CloudDark.rgb, _CloudLit.rgb, under * (0.45 + 0.55 * smoothstep(0.5, 0.85, c)));
                cloud += _MoonColor.rgb * pow(saturate(mdot), 30.0) * 0.25 * smoothstep(0.6, 0.9, c);
                col = lerp(col + star, cloud, cov * 0.92);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
