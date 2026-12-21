// Pixel-art building facade, drawn like the cube facade kit (Tools/models/facade.py) so the towers above the kit's
// storefront floors read as the same buildings: world-space 8 px/m grid, 4 m bays x 3 m floors, the kit's three wall
// palettes (0 teal concrete, 1 beige tile, 2 navy panel), framed windows with lit pixel rooms or dark glass, sills with
// grime runs, AC units, drain pipes, floor bands, a cornice every six floors and the odd vertical neon strip.
// Per-building variety: renderer property block _Seed / _Density / _Pal (-1 = palette from the seed).
Shader "NightOwl/Facade"
{
    Properties
    {
        _Seed ("Seed", Float) = 0
        _Density ("Lit Density", Range(0,1)) = 0.45
        _Intensity ("Interior Light", Float) = 1.35
        _Pal ("Wall Palette (-1 = from seed)", Float) = -1
        _WallTint ("Wall Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5
        float _Seed, _Density, _Intensity, _Pal;
        float4 _WallTint;

        struct Input { float3 worldPos; float3 worldNormal; };

        // integer-grid hash (stable for large pixel coordinates, unlike sin-hashes)
        float H(float2 p)
        {
            float3 p3 = frac(float3(p.xyx + _Seed * 7.13) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float3 lin(float3 c)
        {
        #ifdef UNITY_COLORSPACE_GAMMA
            return c / 255.0;
        #else
            return GammaToLinearSpace(saturate(c / 255.0));
        #endif
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            const float PX = 8.0;
            float3 N = normalize(IN.worldNormal);
            float pal = _Pal >= 0 ? _Pal : floor(frac(sin(_Seed * 12.9898 + 4.1414) * 43758.5453) * 3.0);
            float3 panelC = pal < 0.5 ? float3(84, 104, 110) : pal < 1.5 ? float3(160, 142, 120) : float3(62, 62, 92);
            float3 seamC  = pal < 0.5 ? float3(58, 72, 78)   : pal < 1.5 ? float3(120, 106, 92)  : float3(40, 40, 62);
            float3 bandC  = pal < 0.5 ? float3(58, 70, 78)   : pal < 1.5 ? float3(110, 96, 86)   : float3(42, 42, 64);
            float3 trimC  = pal < 0.5 ? float3(118, 130, 134) : pal < 1.5 ? float3(196, 186, 170) : float3(112, 110, 142);
            float3 ledC   = pal < 0.5 ? float3(16, 150, 176) : pal < 1.5 ? float3(210, 96, 20)   : float3(200, 30, 130);
            float2 pnl    = pal < 0.5 ? float2(32, 24)       : pal < 1.5 ? float2(16, 12)        : float2(32, 12);
            o.Metallic = 0;
            o.Alpha = 1;
            o.Emission = 0;

            // roofs: dark grating, 1 px rib every 4 px
            if (abs(N.y) > 0.6)
            {
                float2 g = floor(IN.worldPos.xz * PX);
                float rib = (fmod(abs(g.x), 4.0) < 1.0 || fmod(abs(g.y), 16.0) < 1.0) ? 1.0 : 0.0;
                o.Albedo = lin(lerp(float3(30, 32, 40), float3(46, 48, 58), rib) + (H(g) - 0.5) * 6.0);
                o.Smoothness = 0.2;
                return;
            }
            bool xFace = abs(N.x) > abs(N.z);
            float3 R = xFace ? float3(0, 0, sign(N.x)) : float3(-sign(N.z), 0, 0);
            float2 P = floor(float2(dot(IN.worldPos, R), IN.worldPos.y) * PX + 0.001);
            float2 bay = floor(P / float2(32, 24));
            float2 l = P - bay * float2(32, 24);                 // pixel inside the bay: x 0..31, y 0..23 (up)
            float grain = (H(P) - 0.5) * 8.0;

            // wall: panels (one tone each, bright top row, dark bottom row), seams, floor band, cornice
            float2 pc = floor(P / pnl);
            float2 pl = P - pc * pnl;
            float3 col = panelC + (floor(H(pc + 11.0) * 5.0) - 2.0) * 4.0;
            if (pl.x < 1 || pl.y < 1) col = seamC;
            else if (pl.y > pnl.y - 1.5) col += 9;
            else if (pl.y < 1.5) col -= 9;
            if (l.y < 1) col = bandC;
            bool cornice = fmod(abs(bay.y), 6.0) > 4.5;
            if (cornice && l.y > 20.5) col = l.y > 22.5 ? trimC + 10 : trimC;
            else if (cornice && l.y > 19.5) col = seamC * 0.8;

            // windows: the same layout runs three floors up a bay column (0 pair, 1 wide, 2 three narrow)
            float t = floor(H(float2(bay.x, floor(bay.y / 3.0)) + 5.7) * 3.0);
            float per = t < 0.5 ? 14 : t < 1.5 ? 32 : 10;
            float off = t > 1.5 ? 3 : 4;
            float ww = t < 0.5 ? 10 : t < 1.5 ? 24 : 7;
            float cnt = t < 0.5 ? 2 : t < 1.5 ? 1 : 3;
            float wx = l.x - off;
            float wi = floor(wx / per);
            float wl = wx - wi * per;                            // pixel across the window, 0..ww-1
            const float wy0 = 7, wy1 = 19;
            bool colIn = wx >= 0 && wi < cnt && wl < ww;
            bool rowIn = l.y >= wy0 && l.y <= wy1;
            float3 emit = 0;
            float glass = 0;
            float2 wid = float2(bay.x * 4 + wi, bay.y);          // one id per window
            if (!cornice || l.y < 19.5)
            {
                // grime run under the sill (column length hashed), then the sill and its shadow
                if (colIn && l.y < wy0 - 2 && l.y > wy0 - 3 - H(float2(P.x, bay.y) + 3.3) * 6.0 && H(float2(P.x, 9.1)) < 0.55) col *= 0.86;
                if (wx >= -1 && wi < cnt && wl < ww + 1 && wl >= 0 && l.y == wy0 - 1) col = trimC + 8;
                if (colIn && l.y == wy0 - 2) col = seamC * 0.7;
                if (colIn && rowIn)
                {
                    float gx = wl - 1, gy = l.y - wy0 - 1;
                    float gw = ww - 2, gh = wy1 - wy0 - 1;
                    if (wl < 1 || wl > ww - 2 || l.y < wy0 + 1 || l.y > wy1 - 1) col = float3(54, 58, 70);   // frame
                    else
                    {
                        glass = 1;
                        bool lit = H(wid + 1.7) < _Density;
                        if (lit)
                        {
                            float hc = H(wid + 5.1);
                            float3 lc = hc < 0.62 ? float3(255, 196, 128) : hc < 0.84 ? float3(160, 206, 255) : hc < 0.93 ? float3(255, 116, 200) : float3(104, 255, 224);
                            float s = 1.0;
                            if (gy > gh - 2.5) s = 0.72;                                             // ceiling
                            if (gy > gh - 1.5 && abs(gx - floor(gw * 0.5)) < 0.6) s = 1.25;          // lamp
                            if (gy < 1.5 + floor(H(float2(wid.x * 13 + gx, wid.y)) * 2.6)) s = 0.34;   // furniture line
                            if (H(wid + 9.7) < 0.3 && gy > gh * (1.0 - H(wid + 2.2) * 0.8) && fmod(gy, 2.0) < 1.0) s *= 0.55;   // blinds
                            float who = floor(H(wid + 6.6) * (gw - 1));
                            if (H(wid + 8.8) < 0.12 && (gx == who || gx == who + 1) && gy < 6) s = 0.22;  // someone at the window
                            col = lc * 0.12;
                            emit = lin(lc) * s * _Intensity;
                        }
                        else
                        {
                            col = float3(12, 16, 28);
                            float k = floor(H(wid + 4.4) * gw);
                            if (gx - (gh - gy) == k - 2 || gx - (gh - gy) == k - 1) col = float3(40, 56, 82);   // reflection streak
                            if (gy > gh - 1.5) col *= 0.7;
                        }
                    }
                }
                // AC unit under the first window of some bays (not under wide windows)
                if (t > 0.5 && t < 1.5) { }
                else if (H(bay + 5.5) < 0.38 && l.x >= off + 1 && l.x <= off + 6 && l.y >= 2 && l.y <= 5)
                    col = l.y == 3 || l.y == 4 && fmod(l.x, 2.0) < 1 ? float3(92, 96, 108) : float3(150, 156, 168);
            }
            // drain pipe down one bay edge, joints every floor
            if (H(float2(bay.x, 2.2)) < 0.2 && l.x > 29.5)
                col = l.y == 12 ? float3(130, 134, 146) : l.x > 30.5 ? float3(70, 74, 86) : float3(100, 104, 116);
            // the odd vertical neon strip on a bay edge, all the way up
            if (H(float2(bay.x, 7.7)) < 0.07 && l.x < 1)
            {
                col = ledC * 0.4;
                emit = lin(ledC) * 2.2;
            }

            o.Albedo = lin(col + grain * (1 - glass)) * _WallTint.rgb;
            o.Smoothness = lerp(0.18, 0.6, glass);
            o.Emission = emit;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
