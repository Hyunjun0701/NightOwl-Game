// PBR for the Quaternius modular kit: BaseColor + Normal + ORM (R=AO, G=Roughness, B=Metallic) + Emissive mask.
Shader "NightOwl/Kit PBR"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Base Color", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _ORM ("ORM", 2D) = "white" {}
        _EmissionMap ("Emissive Mask", 2D) = "black" {}
        _EmissionColor ("Emission Color", Color) = (0,0,0,0)
        _Metallic ("Metallic Mult", Range(0,1)) = 1
        _Smoothness ("Smoothness Mult", Range(0,2)) = 1
        _AO ("AO Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _BumpMap, _ORM, _EmissionMap;
        float4 _Color, _EmissionColor;
        float _Metallic, _Smoothness, _AO;
        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float3 orm = tex2D(_ORM, IN.uv_MainTex).rgb;
            o.Albedo = c.rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Occlusion = lerp(1, orm.r, _AO);
            o.Smoothness = saturate((1 - orm.g) * _Smoothness);
            o.Metallic = saturate(orm.b * _Metallic);
            o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
