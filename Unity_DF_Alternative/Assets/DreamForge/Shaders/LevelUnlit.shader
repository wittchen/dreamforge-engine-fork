// SPDX-License-Identifier: GPL-3.0-only
// Unlit URP shader for level geometry: texture x vertex colour, no lighting.
// Debug colours use the default white texture; textured walls use white vertex colours.
// With _ALPHATEST_ON (masked walls: column shapes used as faces) pixels with alpha < 0.5 are cut out.
// _ColorMask 0 draws depth only (LevelTextureCache.DepthOnly); _ZWrite 0 for the picture behind the level (ViewBackdropView).
// With _WALLSHADE_ON (S's walls) the eye camera draws the original's distance shade: the wall's drawn size at its depth
// picks a pair of shade steps (WallShadeView, Simulation.WallShade) from the row of the wall cell's shade class (the map's
// class plus the frame's lights, _DFWallLightCells, Simulation.DrawList.AddLight), dithered on the original's 256 x 256 pixel grid of its
// unshifted picture (taken from view space), and the step picks a slice of _ShadeTex (the texture darkened by that many
// palette indices, LevelTextureCache); decals, sprites and P's walls are drawn from their palette indices instead, the colour the
// step gives them (_ShadeIndexed, _IndexTex, _PaletteTex, Simulation.PaletteShade); an HD picture (_ShadePicture) takes the colours
// shown and is darkened as the original's texels beneath each of its pixels, by the mean of the pair (ShadedPicture), and shows
// its own pixels with sharp edges, shaded or not (SharpPixels). _ShadeFixed picks how: -1 not at all (HD pictures only), 0 by the wall's size, 1 the nearest shade always, 2 by the
// pixel's row on that grid (decals, Simulation.RowShade.DecalRow, table _DFRowShadeTable), 3 by the sprite card's depth
// (Simulation.SpriteShade: one pair per card, from the wall pairs' even entries; _DFSpriteShade and M's _DFSpriteClass per renderer). In the eye
// a decal is also drawn 4 rows higher and behind everything but the picture behind the view (DecalPosition).
Shader "DreamForge/LevelUnlit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clip (masked walls)", Float) = 0
        [Enum(UnityEngine.Rendering.ColorWriteMask)] _ColorMask ("Colour mask (0: depth only)", Float) = 15
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth write", Float) = 1
        _ShadeTex ("Shade steps (wall shading)", 2DArray) = "" {}
        _IndexTex ("Palette index and cover (decals, sprites)", 2D) = "black" {}
        _PaletteTex ("Palette (decals, sprites)", 2D) = "black" {}
        _ShadeFixed ("Shade mode (-1 none, 0 size, 1 nearest, 2 row, 3 sprite)", Float) = 0
        _ShadeIndexed ("Shaded from palette indices", Float) = 0
        _ShadePicture ("HD picture: sharp pixels, shaded as the indices beneath", Float) = 0
        _Cover ("Cover (below 1: see-through)", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        _SpriteColumns ("Sprite columns (half width, first column, texture width)", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SharpPixels.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
        float _ShadeFixed;
        float _ShadeIndexed;
        float _ShadePicture;
        float _Cover;
        float4 _SpriteColumns;
        float4 _MainTex_TexelSize;
        CBUFFER_END
        float4 _DFWallShadeParams;      // on (eye camera), wall scale (view_param_a), 16.16 cells per unit, table entries

        // Rows the original draws decals above the walls of the same depth (Simulation.RowShade.DecalRaise; 0 with DecalRule.ShadedAsFloor).
        float _DFDecalRaise;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            float3 positionWS : TEXCOORD1;
        };

        // A decal in the eye (_WALLSHADE_ON, mode 2): _DFDecalRaise rows of the original's 256-row window higher, and behind
        // everything but the picture behind the view (pushed along its ray, so it stays where it is drawn), as the original
        // draws decals after the floor and before the walls and sprites (decal.c decal_draw_square, frame.c).
        float4 DecalPosition(float3 positionWS)
        {
            float3 v = TransformWorldToView(positionWS);
            v *= (0.85 * _ProjectionParams.z) / max(-v.z, 1e-4);
            float4 c = TransformWViewToHClip(v);
            c.y += _ProjectionParams.x * (_DFDecalRaise / 128.0) * c.w;
            return c;
        }

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            #if defined(_WALLSHADE_ON)
            if (_DFWallShadeParams.x > 0.5 && abs(_ShadeFixed - 2.0) < 0.5) o.positionCS = DecalPosition(o.positionWS);
            #endif
            o.uv = input.uv;
            o.color = input.color;
            return o;
        }

        half4 Sample(Varyings input)
        {
            half4 t;
            if (_ShadePicture > 0.5)
            {
                float2 size = _MainTex_TexelSize.zw, dx = ddx(input.uv), dy = ddy(input.uv);
                t = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, SharpPixels(input.uv, size), dx, dy);
                #if defined(_ALPHATEST_ON)
                // Beside a see-through pixel the drawn one's colour alone: what lies under the other, often black, would show as a line.
                half4 own = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, (floor(input.uv * size) + 0.5) / size, dx, dy);
                if (own.a > t.a) t.rgb = own.rgb;
                #endif
            }
            else
                t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            #if defined(_ALPHATEST_ON)
            clip(t.a - 0.5h);
            #endif
            return t;
        }
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]
            ColorMask [_ColorMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            // multi_compile: the materials switch these on at run time (LevelTextureCache, ViewBackdropView), so no material in
            // the build asks for the variants; shader_feature would leave them out of a player build.
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _WALLSHADE_ON

            #if defined(_WALLSHADE_ON)
            TEXTURE2D_ARRAY(_ShadeTex);
            SAMPLER(sampler_ShadeTex);
            #include "ShadedPicture.hlsl"   // _IndexTex, _PaletteTex
            SAMPLER(sampler_IndexTex);
            TEXTURE2D(_DFWallShadeTable);   // per size, then larger sizes, then unshaded textures: even lo, hi, odd lo, hi
            TEXTURE2D(_DFRowShadeTable);    // the decals' shade per row of the original's window (RowShade.DecalRow), in r
            float4 _DFWallShadeFocal;       // the eye's focal lengths (projection m00, m11) before mouse look shifts the picture
            float4 _DFWallShadeForward;     // the eye's view direction on the ground (xz)
            float4 _DFSpriteShade;          // per sprite card: shade add, size numerator, rounding, denominator; unset: 0, 1, 0, 1
            float _DFSpriteDither;          // the option Sprite Dithering: 1 on (swap by window column), 0 off (by picture column)
            TEXTURE2D(_DFWallLightCells);   // the shade class of each map cell in this frame, in r (WallShadeView.SetCells)
            float4 _DFWallLight;            // the map's origin x, z, cells per unit, 1 when set
            float4 _DFWallLightSize;        // the map's width and height in cells, the cells a ray crosses at most (0: any)
            float4 _DFWallFaceLight;        // added to the class by the way a wall faces: x - 1, y + 1, x + 1, y - 1 (0 in S)
            float _DFSpriteClass;           // per sprite card: its shade class (M); unset: 0

            // The shade class of the wall cell behind this pixel of a wall face (Simulation.DrawList.AddLight: the map's
            // class plus the frame's lights): the cell just beyond the face, straight into the wall away from the eye, so a
            // face seen along its length still finds its own cell. The face's own light is added (SceneFrame.FaceLight); a door
            // leaf across a passage along y, half a cell in, has none.
            int WallClass(Varyings input)
            {
                if (_DFWallLight.w < 0.5) return 0;
                float2 d = input.positionWS.xz - _WorldSpaceCameraPos.xz;
                float2 n = cross(ddy(input.positionWS), ddx(input.positionWS)).xz;
                n = dot(n, n) > 0.0 ? normalize(n) : float2(0.0, 0.0);
                float2 ahead = (dot(n, d) < 0.0 ? -n : n) * 0.01;
                float2 at = (input.positionWS.xz - _DFWallLight.xy) * _DFWallLight.z;
                int2 c = (int2)floor(at + ahead);
                // SightCast's count (P): a wall beyond so many cells is not drawn, the picture behind shows.
                if (_DFWallLightSize.z > 0.5)
                {
                    int2 eye = (int2)floor((_WorldSpaceCameraPos.xz - _DFWallLight.xy) * _DFWallLight.z);
                    if (abs(c.x - eye.x) + abs(c.y - eye.y) > (int)_DFWallLightSize.z) discard;
                }
                if (c.x < 0 || c.y < 0 || c.x >= (int)_DFWallLightSize.x || c.y >= (int)_DFWallLightSize.y) return 0;
                float lit = abs(ahead.x) > abs(ahead.y) ? (ahead.x > 0.0 ? _DFWallFaceLight.x : _DFWallFaceLight.z)
                          : abs(frac(at.y) - 0.5) < 0.25 ? 0.0 : (ahead.y > 0.0 ? _DFWallFaceLight.w : _DFWallFaceLight.y);
                return clamp((int)round(LOAD_TEXTURE2D(_DFWallLightCells, c).r * 255.0 + lit), 0, 15);
            }

            // Simulation.WallShade.Size, Pair (through the table) and Top: in x the step of this pixel, in y the other of its
            // pair, which the pixels beside it take; for decals RowShade.DecalRow (one step), for sprites SpriteShade.Size and Pair.
            int2 ShadeSteps(Varyings input)
            {
                if (_ShadeFixed < -0.5) return int2(0, 0);
                float2 d = input.positionWS.xz - _WorldSpaceCameraPos.xz;
                float along = max(dot(d, _DFWallShadeForward.xz), 0.0) * _DFWallShadeParams.z;
                int entries = (int)_DFWallShadeParams.w;
                // Column and row of the original's unshifted picture, from the eye's view space: mouse look's shift, the
                // render target's orientation and the viewport don't move the grid against the walls.
                float3 v = TransformWorldToView(input.positionWS);
                float2 p = float2(128.0 + 128.0 * _DFWallShadeFocal.x * v.x / -v.z, 128.0 - 128.0 * _DFWallShadeFocal.y * v.y / -v.z);
                int column = (int)floor(p.x), row = (int)floor(p.y);
                if (_ShadeFixed > 2.5)
                {
                    // A card stands at the sprite's projected depth (1/8 cell nearer, view_project_point), so its depth
                    // along the view is the original's for the whole card; one that SpriteOrder moves nearer still can
                    // be a step lighter (formats/sintab.md, "Sprites").
                    int depth = max((int)along, 0x5800);
                    int height = ((int)_DFWallShadeParams.y / (depth >> 8)) & 0xFFFF;
                    float4 sp = _DFSpriteShade.w > 0.5 ? _DFSpriteShade : float4(0.0, 1.0, 0.0, 1.0);
                    int size = (height * (int)sp.y + (int)sp.z) / (int)sp.w;
                    int k = ((size & 0xFFF8) >> 1) + (int)sp.x;
                    if (k > entries - 3) return int2(0, 0);   // beyond the table: unshaded
                    float2 even = LOAD_TEXTURE2D(_DFWallShadeTable, int2(k, clamp((int)_DFSpriteClass, 0, 15))).xy * 255.0;
                    // SpriteShade.Swapped
                    int pc = (int)floor(input.uv.x * _SpriteColumns.z), mid = (int)_SpriteColumns.x;
                    int drawnBefore = pc < mid ? mid - 1 - pc : pc - (int)_SpriteColumns.y;
                    bool swapped = _DFSpriteDither > 0.5 ? (column & 1) != 0 : (drawnBefore & 1) != 0;
                    float2 pairS = swapped ? even.yx : even;
                    return (int2)round((row & 1) != 0 ? pairS.yx : pairS.xy);
                }
                if (_ShadeFixed > 1.5)
                {
                    // The row it is drawn in (DecalPosition); a floor decal is cut at the horizon, a ceiling decal there
                    // too (the original's clip rows 0x84 to 0x103 and 4 to 0x83 of the page).
                    int drawn = row - (int)_DFDecalRaise;
                    bool floorDecal = input.positionWS.y < _WorldSpaceCameraPos.y;
                    if (floorDecal ? drawn < 128 : drawn > 127) discard;
                    int decal = (int)round(LOAD_TEXTURE2D(_DFRowShadeTable, int2(clamp(drawn, 0, 255), 0)).r * 255.0);
                    return int2(decal, decal);
                }
                int depthW = max((int)along, 0x1680);
                int heightW = ((int)_DFWallShadeParams.y / (depthW >> 8)) & 0xFFFF;
                int sizeW = (heightW & 0xFFF8) >> 1;
                int entry = _ShadeFixed > 0.5 ? entries - 1 : min(sizeW, entries - 2);
                float4 pairs = LOAD_TEXTURE2D(_DFWallShadeTable, int2(entry, WallClass(input))) * 255.0;
                float2 pair = (column & 1) != 0 ? pairs.zw : pairs.xy;
                int top = max(0, ((256 - sizeW) >> 1) + (sizeW >> 3));
                return (int2)round(((row - top) & 1) != 0 ? pair.yx : pair.xy);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                half4 t;
                #if defined(_WALLSHADE_ON)
                if (_DFWallShadeParams.x > 0.5 || _ShadeIndexed > 0.5)   // unshaded (the view from above) an index has step 0
                {
                    int2 steps = _DFWallShadeParams.x > 0.5 ? ShadeSteps(input) : int2(0, 0);
                    int step = steps.x;
                    if (_ShadePicture > 0.5)
                    {
                        t = Sample(input);
                        t.rgb = ShadedPicture(t.rgb, input.uv, steps, 0.5, false);
                    }
                    else if (_ShadeIndexed > 0.5)
                    {
                        // Simulation.PaletteShade.Steps: the colour of the index at that step, black where transparent
                        float2 ic = SAMPLE_TEXTURE2D(_IndexTex, sampler_IndexTex, input.uv).rg;
                        int index = (int)round(ic.x * 255.0);
                        t = half4(LOAD_TEXTURE2D(_PaletteTex, int2(index, step)).rgb * ic.y, ic.y);
                    }
                    else
                        t = SAMPLE_TEXTURE2D_ARRAY(_ShadeTex, sampler_ShadeTex, input.uv, step);
                    #if defined(_ALPHATEST_ON)
                    clip(t.a - 0.5h);
                    #endif
                }
                else
                    t = Sample(input);
                #else
                t = Sample(input);
                #endif
                return half4(t.rgb * input.color.rgb, _Cover);
            }
            ENDHLSL
        }

        // Needed when the renderer uses a depth prepass or depth priming; cuts out like the colour pass.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _WALLSHADE_ON
            half Frag(Varyings input) : SV_Target { Sample(input); return 0; }
            ENDHLSL
        }
    }
}
