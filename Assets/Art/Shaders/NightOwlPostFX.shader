Shader "Hidden/NightOwl/PostFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    sampler2D _SourceTex;
    float4 _Threshold;      // x: threshold, y: knee, z: clamp
    float _BloomIntensity;
    float _Exposure;
    float _Vignette;
    float _Chromatic;
    float _Grain;
    float _Saturation;
    float _Contrast;
    float4 _Lift;
    float4 _Gain;
    float _DamagePulse;
    float4 _DamageColor;
    float _Time01;
    float _PixelMode;
    float _Levels;
    // colour-vision assist (daltonisation): a 3x3 matrix, identity when off
    float4 _CB0, _CB1, _CB2;
    half3 ColorAssist(half3 c) { return half3(dot(_CB0.xyz, c), dot(_CB1.xyz, c), dot(_CB2.xyz, c)); }
    float _Dither;
    float _Outline;
    float _OutlineDepth;
    float _OutlineFar;
    float4 _OutlineColor;
    // pixel-art palette: 32^3 lookup into the shared night-city palette (NOPalette)
    sampler3D _PaletteLUT;
    float _Palette;
    float _PaletteSpread;
    float _Crease;
    sampler2D _CameraDepthTexture;
    float4 _CameraDepthTexture_TexelSize;
    // world-space effects (SSAO, wet-street reflections, height fog)
    float4x4 _Proj, _InvProj, _CamToWorld;
    float _AO, _AORadius, _SSR, _SSRMaxDist;
    float4 _FogColor;    // rgb, a = strength
    float4 _FogParams;   // x density, y base height, z falloff, w max
    float4 _HazeColor;
    float4 _HazeParams;  // x start distance, y range, z strength, w share of the scene colour kept
    float _WorldFx;

    float3 ViewPos(float2 uv)
    {
        float eye = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
        float4 r = mul(_InvProj, float4(uv * 2 - 1, 1, 1));
        float3 ray = r.xyz / r.w;
        return ray * (eye / -ray.z);
    }

    float2 ProjectUV(float3 vp)
    {
        float4 c = mul(_Proj, float4(vp, 1));
        return c.xy / c.w * 0.5 + 0.5;
    }

    // normal-oriented SSAO from depth only (8 taps on a rotated disc)
    float AmbientOcclusion(float2 uv, float3 vp, float3 n)
    {
        float2 px = _CameraDepthTexture_TexelSize.xy;
        float radiusPx = clamp(_AORadius * _ScreenParams.y * 0.9 / max(-vp.z, 0.5), 2.0, 26.0);
        float rot = frac(sin(dot(floor(uv * _ScreenParams.xy), float2(12.9898, 78.233))) * 43758.5453) * 6.2831;
        float occ = 0;
        [unroll] for (int k = 0; k < 8; k++)
        {
            float a = rot + k * 2.3999;
            float rr = (k + 1) / 8.0;
            float2 o = float2(cos(a), sin(a)) * radiusPx * rr * px;
            float3 sp = ViewPos(uv + o);
            float3 v = sp - vp;
            float dist = length(v);
            float w = saturate(1.0 - dist / (_AORadius * 2.5));
            occ += saturate(dot(n, v / max(dist, 1e-3)) - 0.12) * w;
        }
        return saturate(1.0 - occ / 8.0 * 2.2);
    }

    // screen-space reflections on upward-facing (wet) surfaces
    half3 Reflection(float2 uv, float3 vp, float3 n, out float amount)
    {
        amount = 0;
        float3 v = normalize(vp);
        float3 r = reflect(v, n);
        if (r.z > -0.02 && dot(r, v) < -0.2) return 0;
        float3 p = vp;
        float stepLen = 0.35;
        [loop] for (int k = 0; k < 20; k++)
        {
            p += r * stepLen;
            stepLen *= 1.22;
            float2 suv = ProjectUV(p);
            if (any(suv < 0) || any(suv > 1)) break;
            float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(suv, 0, 0)));
            float diff = -p.z - scene;
            if (diff > 0.02 && diff < 1.2 + stepLen)
            {
                float2 e = saturate(min(suv, 1 - suv) * 8.0);
                float travel = length(p - vp);
                amount = e.x * e.y * saturate(1.0 - travel / _SSRMaxDist) * (1.0 - k / 20.0);
                // a wet street smears what it mirrors: a sharp tap copied every lit window as a dot and the whole
                // ground turned into speckle, so the reflection is the 3x3 average around the hit
                float2 o = _MainTex_TexelSize.xy * 2.0;
                half3 refl = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                        refl += tex2Dlod(_SourceTex, float4(suv + float2(x, y) * o, 0, 0)).rgb;
                return refl / 9.0;
            }
        }
        return 0;
    }

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    half3 Box4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb +
                  tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }

    half3 Prefilter(half3 c)
    {
        c = min(c, _Threshold.z);
        half br = max(c.r, max(c.g, c.b));
        half soft = br - _Threshold.x + _Threshold.y;
        soft = clamp(soft, 0, 2 * _Threshold.y);
        soft = soft * soft / (4 * _Threshold.y + 1e-5);
        half contrib = max(soft, br - _Threshold.x) / max(br, 1e-5);
        return c * contrib;
    }

    half4 fragPrefilter(v2f i) : SV_Target { return half4(Prefilter(Box4(i.uv, 1)), 1); }
    half4 fragDown(v2f i) : SV_Target { return half4(Box4(i.uv, 1), 1); }
    half4 fragUp(v2f i) : SV_Target { return half4(Box4(i.uv, 0.5), 1); }

    float3 ACES(float3 x)
    {
        const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

    half4 fragComposite(v2f i) : SV_Target
    {
        float2 uv = i.uv;
        float2 d = uv - 0.5;
        float r2 = dot(d, d);
        float ca = _Chromatic * r2;
        half3 col;
        col.r = tex2D(_SourceTex, uv - d * ca).r;
        col.g = tex2D(_SourceTex, uv).g;
        col.b = tex2D(_SourceTex, uv + d * ca).b;

        if (_WorldFx > 0.5)
        {
            float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
            float lin01 = Linear01Depth(raw);
            // derivatives stay outside the per-pixel branches
            float3 vp = ViewPos(uv);
            float3 n = normalize(cross(ddy(vp), ddx(vp)) + float3(0, 0, 1e-6));
            if (dot(n, vp) > 0) n = -n;
            // skip the sky and the first-person viewmodel (it lives inside the first metre)
            if (lin01 < 0.995 && -vp.z > 1.2)
            {
                float3 nw = mul((float3x3)_CamToWorld, n);
                float3 wp = mul(_CamToWorld, float4(vp, 1)).xyz;
                // contact shadows
                float ao = AmbientOcclusion(uv, vp, n);
                float aoFade = saturate(1.0 - (-vp.z - 45.0) / 35.0);   // depth precision drops far away
                col *= lerp(1.0, ao, _AO * aoFade);
                // wet streets: neon reflected in the ground plane (fresnel-weighted)
                if (_SSR > 0 && nw.y > 0.85 && -vp.z < _SSRMaxDist * 1.5)
                {
                    float amt;
                    half3 refl = Reflection(uv, vp, n, amt);
                    float fres = 0.25 + 0.75 * pow(1.0 - saturate(dot(-normalize(vp), n)), 4.0);
                    col = lerp(col, col * 0.55 + refl, saturate(amt * fres * _SSR));
                }
                // low-lying height fog that picks up the city glow
                float dist = length(vp);
                float hf = exp(-max(0.0, wp.y - _FogParams.y) * _FogParams.z);
                float fog = (1.0 - exp(-dist * _FogParams.x * hf)) * _FogParams.w;
                col = lerp(col, _FogColor.rgb, saturate(fog) * _FogColor.a);
                // stage separation: past the fight's reach the city steps back into a dark haze (its lights keep a share),
                // so whoever stands inside that reach reads against it
                float haze = saturate((dist - _HazeParams.x) / _HazeParams.y) * _HazeParams.z;
                col = lerp(col, _HazeColor.rgb + col * _HazeParams.w, haze);
            }
        }

        half3 bloom = tex2D(_BloomTex, uv).rgb;
        col += bloom * _BloomIntensity;
        col *= _Exposure;

        // grade: lift / gain, then tonemap
        col = col * _Gain.rgb + _Lift.rgb;
        col = ACES(col);
        half luma = dot(col, half3(0.2126, 0.7152, 0.0722));
        col = lerp(luma.xxx, col, _Saturation);
        col = saturate((col - 0.5) * _Contrast + 0.5);

        // vignette + damage pulse
        float vig = saturate(1 - r2 * _Vignette);
        col *= vig * vig;
        // damage: a red frame hugging the screen edges only (the centre stays readable)
        float edge = smoothstep(0.1, 0.45, r2);
        col = lerp(col, _DamageColor.rgb, edge * _DamagePulse * 0.75);

        if (_PixelMode > 0.5)
        {
            // silhouette outlines from depth discontinuities
            float2 px = _CameraDepthTexture_TexelSize.xy;
            float dc = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            float dl = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(px.x, 0)));
            float dr = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(px.x, 0)));
            float du = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(0, px.y)));
            float dd = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(0, px.y)));
            // only the nearer side of a depth step gets the line (crisp 1px outlines)
            float farthest = max(max(dl, dr), max(du, dd));
            float edge = saturate(((farthest - dc) / max(dc, 0.1) - _OutlineDepth) * 8.0);
            edge *= saturate(1.0 - (dc - _OutlineFar) / 60.0);

            // creases: inverse depth is linear across a flat face, so its laplacian is ~0 there;
            // negative = convex ridge (lit pixel rim), positive = concave valley (shaded seam)
            float ic = 1.0 / max(dc, 1e-3);
            float lap = ((1.0 / max(dl, 1e-3) + 1.0 / max(dr, 1e-3) + 1.0 / max(du, 1e-3) + 1.0 / max(dd, 1e-3)) * 0.25 - ic) / ic;
            float creaseFade = saturate(1.0 - (dc - 35.0) / 35.0) * (1.0 - edge) * _Crease;
            float ridge = saturate((-lap - 0.0015) * 300.0) * creaseFade;
            float valley = saturate((lap - 0.0015) * 300.0) * creaseFade;
            col = col * (1.0 + ridge * 0.55) + ridge * 0.035;
            col *= 1.0 - valley * 0.35;
            col = lerp(col, _OutlineColor.rgb, edge * _Outline);

            // ordered (Bayer 4x4) dither, then snap to the shared palette (or plain per-channel levels)
            int2 ip = int2(fmod(uv * _ScreenParams.xy, 4.0));
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float threshold = (bayer[ip.y * 4 + ip.x] + 0.5) / 16.0 - 0.5;
            col = saturate(ColorAssist(col));
            half3 levels = floor(col * _Levels + threshold * _Dither + 0.5) / _Levels;
            float3 lutUV = (floor(saturate(col + threshold * _PaletteSpread) * 31.0 + 0.5) + 0.5) / 32.0;
            half3 snapped = tex3D(_PaletteLUT, lutUV).rgb;
            col = lerp(levels, snapped, _Palette);
            return half4(col, 1);
        }

        // film grain
        float n = Hash(uv * _ScreenParams.xy + _Time01 * 97.0) - 0.5;
        col += n * _Grain;
        return half4(ColorAssist(col), 1);
    }
    float _Scanlines;
    float4 _LowRes;

    // point-sampled upscale of the low-res frame with a subtle CRT scanline + vignette
    half4 fragUpscale(v2f i) : SV_Target
    {
        float2 texel = floor(i.uv * _LowRes.xy) + 0.5;
        half3 col = tex2D(_MainTex, texel / _LowRes.xy).rgb;
        float row = frac(i.uv.y * _LowRes.y);
        col *= 1.0 - _Scanlines * smoothstep(0.55, 1.0, row);
        float2 d = i.uv - 0.5;
        col *= saturate(1.0 - dot(d, d) * 0.35);
        return half4(col, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            #pragma target 3.5
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUpscale
            ENDCG }
    }
}
