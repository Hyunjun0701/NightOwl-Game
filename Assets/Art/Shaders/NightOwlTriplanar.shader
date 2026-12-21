// World-space triplanar PBR surface for arena geometry of any size/rotation.
// Adds wet puddles and optional emissive panel seams.
Shader "NightOwl/Triplanar PBR"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal (GL)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        _RoughMap ("Roughness", 2D) = "gray" {}
        _MetalMap ("Metalness", 2D) = "black" {}
        _Metallic ("Metallic Mult", Range(0,1)) = 1
        _MetallicBase ("Metallic Base", Range(0,1)) = 0
        _Smoothness ("Smoothness Mult", Range(0,2)) = 1
        _Tiling ("World Units Per Tile", Float) = 3
        _Wetness ("Puddle Amount", Range(0,1)) = 0.35
        _PuddleScale ("Puddle Scale", Float) = 0.08
        _SeamColor ("Seam Emission", Color) = (0,0,0,0)
        _SeamSpacing ("Seam Spacing (m)", Float) = 4
        _SeamWidth ("Seam Width", Range(0.001,0.2)) = 0.02
        _EmissionColor ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _MainTex, _BumpMap, _RoughMap, _MetalMap;
        float4 _Color, _SeamColor, _EmissionColor;
        float _BumpScale, _Metallic, _MetallicBase, _Smoothness, _Tiling, _Wetness, _PuddleScale, _SeamSpacing, _SeamWidth;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1,0)), u.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), u.x), u.y);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 wn = WorldNormalVector(IN, float3(0,0,1));
            float3 blend = pow(abs(wn), 6);
            blend /= (blend.x + blend.y + blend.z);
            float3 p = IN.worldPos / _Tiling;
            float2 uvX = p.zy, uvY = p.xz, uvZ = p.xy;

            float4 cX = tex2D(_MainTex, uvX), cY = tex2D(_MainTex, uvY), cZ = tex2D(_MainTex, uvZ);
            float4 albedo = cX * blend.x + cY * blend.y + cZ * blend.z;

            float rX = tex2D(_RoughMap, uvX).r, rY = tex2D(_RoughMap, uvY).r, rZ = tex2D(_RoughMap, uvZ).r;
            float rough = rX * blend.x + rY * blend.y + rZ * blend.z;
            float mX = tex2D(_MetalMap, uvX).r, mY = tex2D(_MetalMap, uvY).r, mZ = tex2D(_MetalMap, uvZ).r;
            float metal = mX * blend.x + mY * blend.y + mZ * blend.z;

            // whiteout-blended triplanar normals in world space
            float3 tX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
            float3 tY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
            float3 tZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
            tX = float3(tX.xy + wn.zy, abs(tX.z) * wn.x);
            tY = float3(tY.xy + wn.xz, abs(tY.z) * wn.y);
            tZ = float3(tZ.xy + wn.xy, abs(tZ.z) * wn.z);
            float3 nWorld = normalize(tX.zyx * blend.x + tY.xzy * blend.y + tZ.xyz * blend.z);

            // puddles on upward faces
            float up = saturate(wn.y * 2 - 1);
            float n = noise(IN.worldPos.xz * _PuddleScale * 10) * 0.6 + noise(IN.worldPos.xz * _PuddleScale * 37) * 0.4;
            float puddle = saturate((n - (1 - _Wetness)) * 6) * up;
            nWorld = normalize(lerp(nWorld, wn, puddle));

            float3 wT = WorldNormalVector(IN, float3(1,0,0));
            float3 wB = WorldNormalVector(IN, float3(0,1,0));
            float3 wN = WorldNormalVector(IN, float3(0,0,1));
            o.Normal = normalize(float3(dot(nWorld, wT), dot(nWorld, wB), dot(nWorld, wN)));

            o.Albedo = albedo.rgb * _Color.rgb * lerp(1, 0.55, puddle);
            o.Metallic = saturate(_MetallicBase + metal * _Metallic);
            o.Smoothness = saturate(lerp((1 - rough) * _Smoothness, 0.96, puddle));

            // emissive seams on a world grid
            float3 g = abs(frac(IN.worldPos / _SeamSpacing + 0.5) - 0.5) * _SeamSpacing;
            float seamAxis = blend.x * min(g.z, g.y) + blend.y * min(g.x, g.z) + blend.z * min(g.x, g.y);
            float seam = 1 - smoothstep(_SeamWidth * 0.5, _SeamWidth, seamAxis);
            o.Emission = _SeamColor.rgb * seam + _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
