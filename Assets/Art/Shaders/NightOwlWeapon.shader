// Re-skins stylized colormap props: neutral colors -> dark gunmetal, saturated colors -> neon accent glow.
Shader "NightOwl/Neon Retint"
{
    Properties
    {
        _MainTex ("Colormap", 2D) = "white" {}
        _Metal ("Metal Tint", Color) = (0.16,0.17,0.2,1)
        _Accent ("Accent", Color) = (0.1,0.9,1,1)
        _Accent2 ("Accent 2", Color) = (1,0.2,0.8,1)
        _Glow ("Glow", Float) = 1.2
        _Metallic ("Metallic", Range(0,1)) = 0.75
        _Smoothness ("Smoothness", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        float4 _Metal, _Accent, _Accent2;
        float _Glow, _Metallic, _Smoothness;
        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 c = tex2D(_MainTex, IN.uv_MainTex).rgb;
            float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
            float sat = mx > 0.001 ? (mx - mn) / mx : 0;
            float lum = dot(c, float3(0.3, 0.59, 0.11));
            float accent = smoothstep(0.35, 0.6, sat);
            // warm hues (red/orange/yellow) -> accent2, cool hues -> accent
            float warm = saturate((c.r - c.b) * 2);
            float3 glowCol = lerp(_Accent.rgb, _Accent2.rgb, warm);
            float bright = smoothstep(0.55, 0.85, mx);
            o.Albedo = lerp(_Metal.rgb * (0.35 + lum * 0.5), lerp(_Metal.rgb, glowCol, 0.35) * 0.6, accent);
            o.Metallic = lerp(_Metallic, 0.35, accent);
            o.Smoothness = _Smoothness;
            // only thin bright details glow; big painted panels stay dark
            float detail = smoothstep(0.8, 0.95, mx) * accent;
            o.Emission = glowCol * (accent * 0.06 + detail) * _Glow;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
