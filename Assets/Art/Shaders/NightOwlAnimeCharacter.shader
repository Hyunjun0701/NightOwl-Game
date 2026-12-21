// Drawn-character skin for the operatives (VRoid bodies): the painted texture carries the look, shaded in two flat
// tones from a key that sits over the camera's shoulder (so the lit side always faces the player), the class colour
// as an edge light, and an ink outline. Scene lights only tint it: lit like the street, the faces went grey.
// Cut-out alpha covers hair cards, lashes and brows; thin cloth and hair are drawn two-sided (_Cull 0).
Shader "NightOwl/Anime Character"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _ShadeColor ("Shade", Color) = (0.62,0.56,0.8,1)
        _RimColor ("Rim", Color) = (0,1,1,1)
        _RimPower ("Rim Power", Float) = 3.4
        _RimStrength ("Rim Strength", Float) = 0.7
        _SelfLit ("Self Illumination", Float) = 0.5
        _SceneLit ("Share of scene light", Range(0,1)) = 0.3
        _OutlineColor ("Outline", Color) = (0.015,0.012,0.03,1)
        _OutlineWidth ("Outline Width (m)", Float) = 0.004
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull [_Cull]
        CGPROGRAM
        // cut out by hand, not with alphatest: an opaque surface shader writes alpha 1, which the class cards need
        // (they show the body through a transparent render texture; with alphatest the body left no alpha at all)
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        float4 _Color, _ShadeColor, _RimColor;
        float _RimPower, _RimStrength, _SelfLit, _SceneLit, _Cutoff;
        float _NOCharLit;   // global (NOAmbience): extra self-light on every character
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; float3 worldNormal; fixed facing : VFACE; INTERNAL_DATA };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            clip(c.a - _Cutoff);
            // the inside of a skirt or a hair card faces the other way
            o.Normal = float3(0, 0, IN.facing >= 0 ? 1 : -1);
            float3 n = normalize(WorldNormalVector(IN, o.Normal));
            float3 eye = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float3 key = normalize(float3(0, 0.8, 0) + eye * 0.7 + cross(float3(0, 1, 0), eye) * 0.35);
            float lit = smoothstep(-0.02, 0.02, dot(n, key) - 0.05);
            float3 tone = c.rgb * lerp(_ShadeColor.rgb, float3(1, 1, 1), lit);
            o.Albedo = tone * _SceneLit;
            o.Smoothness = 0.1;
            o.Metallic = 0;
            float rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            o.Emission = tone * _SelfLit * (1.0 + _NOCharLit * 0.25) + _RimColor.rgb * rim * _RimStrength;
            o.Alpha = 1;
        }
        ENDCG

        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Color, _OutlineColor;
            float _OutlineWidth, _Cutoff;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert(appdata v)
            {
                v2f o;
                float s = length(unity_ObjectToWorld._m00_m10_m20);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                // a constant width on screen past a few metres, never thinner than the set width up close
                float w = clamp(distance(_WorldSpaceCameraPos, wp) * 0.0016, _OutlineWidth, 0.07);
                float3 p = v.vertex.xyz + normalize(v.normal) * w / max(s, 1e-4);
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a * _Color.a - _Cutoff);
                fixed4 c = _OutlineColor;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(unity_FogColor.rgb * 0.5 + c.rgb * 0.25, 1));
                return c;
            }
            ENDCG
        }
    }
    FallBack "Transparent/Cutout/Diffuse"
}
