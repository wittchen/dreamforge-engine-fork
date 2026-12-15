// SPDX-License-Identifier: GPL-3.0-only
// Unlit URP shader for level geometry: texture x vertex colour, no lighting.
// Debug colours use the default white texture; textured walls use white vertex colours.
// With _ALPHATEST_ON (masked walls: column shapes used as faces) pixels with alpha < 0.5 are cut out.
// _ColorMask 0 draws depth only (LevelTextureCache.DepthOnly); _ZWrite 0 for the picture behind the level (ViewBackdropView).
// With _WALLSHADE_ON (S's walls) the eye camera draws the original's distance shade: the wall's drawn size at its depth
// picks a pair of shade steps (WallShadeView, Simulation.WallShade), dithered on the original's 256 x 256 pixel grid of its
// unshifted picture (taken from view space), and the step picks a slice of _ShadeTex (the texture darkened by that many
// palette indices, LevelTextureCache).
Shader "DreamForge/LevelUnlit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clip (masked walls)", Float) = 0
        [Enum(UnityEngine.Rendering.ColorWriteMask)] _ColorMask ("Colour mask (0: depth only)", Float) = 15
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth write", Float) = 1
        _ShadeTex ("Shade steps (wall shading)", 2DArray) = "" {}
        _ShadeFixed ("Nearest shade always (wall shading)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
        float _ShadeFixed;
        CBUFFER_END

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

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = input.uv;
            o.color = input.color;
            return o;
        }

        half4 Sample(Varyings input)
        {
            half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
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
            TEXTURE2D(_DFWallShadeTable);   // per size, then larger sizes, then unshaded textures: even lo, hi, odd lo, hi
            float4 _DFWallShadeParams;      // on (eye camera), wall scale (view_param_a), 16.16 cells per unit, table entries
            float4 _DFWallShadeFocal;       // the eye's focal lengths (projection m00, m11) before mouse look shifts the picture
            float4 _DFWallShadeForward;     // the eye's view direction on the ground (xz)

            // Simulation.WallShade.Size, Pair (through the table) and Top: the step of this pixel.
            int ShadeStep(Varyings input)
            {
                float2 d = input.positionWS.xz - _WorldSpaceCameraPos.xz;
                int depth = max((int)(max(dot(d, _DFWallShadeForward.xz), 0.0) * _DFWallShadeParams.z), 0x1680);
                int height = ((int)_DFWallShadeParams.y / (depth >> 8)) & 0xFFFF;
                int size = (height & 0xFFF8) >> 1;
                int entries = (int)_DFWallShadeParams.w;
                int entry = _ShadeFixed > 0.5 ? entries - 1 : min(size, entries - 2);
                // Column and row of the original's unshifted picture, from the eye's view space: mouse look's shift, the
                // render target's orientation and the viewport don't move the grid against the walls.
                float3 v = TransformWorldToView(input.positionWS);
                float2 p = float2(128.0 + 128.0 * _DFWallShadeFocal.x * v.x / -v.z, 128.0 - 128.0 * _DFWallShadeFocal.y * v.y / -v.z);
                int column = (int)floor(p.x), row = (int)floor(p.y);
                float4 pairs = LOAD_TEXTURE2D(_DFWallShadeTable, int2(entry, 0)) * 255.0;
                float2 pair = (column & 1) != 0 ? pairs.zw : pairs.xy;
                int top = max(0, ((256 - size) >> 1) + (size >> 3));
                return (int)round(((row - top) & 1) != 0 ? pair.y : pair.x);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                half4 t;
                #if defined(_WALLSHADE_ON)
                if (_DFWallShadeParams.x > 0.5)
                {
                    t = SAMPLE_TEXTURE2D_ARRAY(_ShadeTex, sampler_ShadeTex, input.uv, ShadeStep(input));
                    #if defined(_ALPHATEST_ON)
                    clip(t.a - 0.5h);
                    #endif
                }
                else
                    t = Sample(input);
                #else
                t = Sample(input);
                #endif
                return half4(t.rgb * input.color.rgb, 1);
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
            half Frag(Varyings input) : SV_Target { Sample(input); return 0; }
            ENDHLSL
        }
    }
}
