// Infected skin: albedo + fresnel rim glow + pulsing vein emission + hit flash.
Shader "NightOwl/Infected"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RimColor ("Rim", Color) = (1,0.15,0.1,1)
        _RimPower ("Rim Power", Float) = 2.6
        _RimStrength ("Rim Strength", Float) = 1.6
        _VeinColor ("Veins", Color) = (1,0.1,0.05,1)
        _Flash ("Hit Flash", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.35
        _SelfLit ("Self Illumination", Float) = 0.22
        _OutlineColor ("Outline", Color) = (1,0.08,0.06,1)
        _OutlineWidth ("Outline Width (m)", Float) = 0.035
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.0
        sampler2D _MainTex;
        float4 _Color, _RimColor, _VeinColor;
        float _RimPower, _RimStrength, _Glossiness, _SelfLit;
        float _NOCharLit;   // global (NOAmbience): extra self-light on every character
        float _NORim;       // global (NOAmbience): extra rim on every character
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float, _Flash)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // a hit turns the whole body white for a few frames (the value is held above 1 for them, then falls); it is
            // only held back right against the lens, where a white body would fill the view
            float _flash = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Flash)) * lerp(0.6, 1.0, saturate((distance(_WorldSpaceCameraPos, IN.worldPos) - 1.5) / 3.0));
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = lerp(c.rgb, float3(1,0.95,0.9), _flash);
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
            float rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            // veins: dark areas of the texture pulse faintly
            float lum = dot(c.rgb, float3(0.3,0.59,0.11));
            float pulse = 0.6 + 0.4 * sin(_Time.y * 3 + IN.worldPos.y * 2);
            float veins = saturate(0.25 - lum) * 2 * pulse;
            // a little self illumination keeps the pixel-art texture readable in the night scene
            o.Emission = (c.rgb * _SelfLit * (1.0 + _NOCharLit) + _RimColor.rgb * rim * _RimStrength * (1.0 + _NORim) + _VeinColor.rgb * veins * 0.8) * (1.0 - _flash)
                + float3(1,0.92,0.85) * _flash * 3.0;   // white and over the bloom threshold: a hit reads even 20 m out
            o.Alpha = 1;
        }
        ENDCG

        // inverted-hull outline with constant world thickness (voxel cubes are unit cubes)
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
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4 _OutlineColor;
            float _OutlineWidth;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 s = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                float3 centre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float dist = distance(_WorldSpaceCameraPos, centre);
                // constant ~1 px thickness at range so the silhouette stays continuous
                float w = clamp(dist * 0.0019, _OutlineWidth, 0.09);
                float3 p = v.vertex.xyz + sign(v.vertex.xyz) * w / max(s, 1e-4);
                o.pos = UnityObjectToClipPos(float4(p, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = _OutlineColor;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(unity_FogColor.rgb * 0.5 + c.rgb * 0.25, 1));
                return c;
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
