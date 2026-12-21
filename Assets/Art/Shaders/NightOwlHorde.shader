// Horde bodies (instanced, baked animation frames): flat vertex colour + fresnel rim + veins + per-instance hit
// flash, inverted-hull outline. No per-pixel point lights (noforwardadd) - hundreds of these share a street.
// Vertex alpha < 1 marks glowing parts (eyes, lamps): they emit their colour times _Glow.
Shader "NightOwl/Infected Horde"
{
    Properties
    {
        _RimColor ("Rim", Color) = (1,0.15,0.1,1)
        _RimPower ("Rim Power", Float) = 3.0
        _RimStrength ("Rim Strength", Float) = 0.9
        _VeinColor ("Veins", Color) = (1,0.1,0.05,1)
        _Veins ("Vein Amount", Range(0,1)) = 0
        _Glow ("Glow", Float) = 3.2
        _Flash ("Hit Flash", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _SelfLit ("Self Illumination", Float) = 0.3
        _OutlineColor ("Outline", Color) = (1,0.08,0.06,1)
        _OutlineWidth ("Outline Width (m)", Float) = 0.02
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard noforwardadd nolightmap nodynlightmap nodirlightmap nometa
        #pragma multi_compile_instancing
        #pragma target 3.0
        float4 _RimColor, _VeinColor;
        float _RimPower, _RimStrength, _Glossiness, _SelfLit, _Veins, _Glow;
        float _NOCharLit;   // global (NOAmbience): extra self-light on every character
        float _NORim;       // global (NOAmbience): extra rim on every character
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float, _Flash)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Input { float4 color : COLOR; float3 viewDir; float3 worldPos; };

        float hash(float3 p) { return frac(sin(dot(floor(p * 9.0), float3(12.9898, 78.233, 37.719))) * 43758.5453); }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // a hit turns the whole body white for a few frames (the value is held above 1 for them, then falls); it is
            // only held back right against the lens, where a white body would fill the view
            float flash = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Flash)) * lerp(0.6, 1.0, saturate((distance(_WorldSpaceCameraPos, IN.worldPos) - 1.5) / 3.0));
            float3 c = IN.color.rgb;
            float glow = 1.0 - IN.color.a;
            float grime = hash(IN.worldPos * 0.6) * 0.25 + hash(IN.worldPos * 1.7) * 0.15;
            c *= 1.0 - grime * (1.0 - glow);
            o.Albedo = lerp(c * (1.0 - glow * 0.9), float3(1, 0.95, 0.9), flash);
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
            float rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            float pulse = 0.6 + 0.4 * sin(_Time.y * 3 + IN.worldPos.y * 2);
            float veins = _Veins * saturate(hash(IN.worldPos * 3.1) - 0.55) * 2.5 * pulse * (1.0 - glow);
            o.Emission = (c * _SelfLit * (1.0 + _NOCharLit) + c * glow * _Glow + _RimColor.rgb * rim * _RimStrength * (1.0 + _NORim) + _VeinColor.rgb * veins) * (1.0 - flash)
                + float3(1, 0.92, 0.85) * flash * 3.0;   // white and over the bloom threshold: a hit reads even 20 m out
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
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4 _OutlineColor;
            float _OutlineWidth;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float s = length(unity_ObjectToWorld._m00_m10_m20);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float dist = distance(_WorldSpaceCameraPos, wp);
                float w = clamp(dist * 0.0016, _OutlineWidth, 0.07);
                float3 p = v.vertex.xyz + normalize(v.normal) * w / max(s, 1e-4);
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
}
