// Additive hologram / neon billboard with scanlines, flicker and edge glow.
Shader "NightOwl/Hologram"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0.2,0.9,1,1)
        _Intensity ("Intensity", Float) = 2
        _Scan ("Scanline Density", Float) = 180
        _Flicker ("Flicker", Range(0,1)) = 0.15
        _ScrollY ("Scroll Speed", Float) = 0.05
        // billboards with lettering set Back: seen from behind they showed mirror-written ads over whatever stood in front
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Intensity, _Scan, _Flicker, _ScrollY;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                float scan = 0.75 + 0.25 * sin((i.uv.y + _Time.y * _ScrollY) * _Scan);
                float flick = 1 - _Flicker * step(0.92, frac(sin(floor(_Time.y * 12) * 91.7) * 43758.5));
                float edge = 1 - min(min(i.uv.x, 1 - i.uv.x), min(i.uv.y, 1 - i.uv.y)) * 12;
                // edge glow follows _Intensity below 1: on the holo crowd's character atlases it summed to a white ghost
                float3 col = tex.rgb * _Color.rgb * _Intensity * scan * flick + _Color.rgb * saturate(edge) * 0.6 * saturate(_Intensity);
                col *= tex.a;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0,0,0,0));
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
