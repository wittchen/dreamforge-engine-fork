// SPDX-License-Identifier: GPL-3.0-only
// The HD picture of the floor's or the ceiling's tile over the picture behind the view (HdFloorView): for every screen pixel
// the place on the tile by the original's row tables (Simulation.HdFloorPlane.At), darkened by the original's shade step of
// its row as the walls' HD pictures are, from the original tile's palette indices beneath it (ShadedPicture). The texture
// coordinates of the mesh are the column from the window's left and the row from the plane's edge of the window (the bottom
// for the floor, the top for the ceiling), below 0 beyond it.
// Lies in a Resources folder, since no scene or material asset names it.
Shader "DreamForge/HdFloor"
{
    Properties
    {
        _MainTex ("HD tile", 2D) = "white" {}
        _IndexTex ("Palette indices of the original tile", 2D) = "black" {}
        _PaletteTex ("Colours of the shade steps, and the file's palette", 2D) = "black" {}
        _RowSteps ("Shade step per row from the window's edge", 2D) = "black" {}
        _Lines ("Left edge u, v and step per column u, v, times the rows from the horizon", Vector) = (0, 0, 0, 0)
        _Place ("Party on the tile u, v, row of the horizon", Vector) = (0, 0, 133, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background+1" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../SharpPixels.hlsl"
            #include "../../ShadedPicture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_RowSteps);

            CBUFFER_START(UnityPerMaterial)
            float4 _Lines;
            float4 _Place;
            float4 _MainTex_TexelSize;
            float4 _IndexTex_TexelSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 window : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 window : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.window = input.window;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // HdFloorPlane.At; the horizon lies beyond the plane's last row (HdFloorPlane.TryFit)
                float depth = 1.0 / (_Place.z - input.window.y);
                float2 place = _Place.xy + depth * (_Lines.xy + input.window.x * _Lines.zw);
                // u runs down the picture's rows, a texture's coordinate up; the texture repeats.
                float2 uv = float2(place.y, -place.x);
                // Of a smaller drawn tile no more than two of the original's texels are averaged: the original reads single
                // ones, and the mean of a whole tile would be one colour in the distance.
                float2 dx = ddx(uv), dy = ddy(uv);
                float most = 2.0 * _IndexTex_TexelSize.x;
                dx *= min(1.0, most / max(length(dx), 1e-9));
                dy *= min(1.0, most / max(length(dy), 1e-9));
                half3 colour = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, SharpPixels(uv, _MainTex_TexelSize.zw), dx, dy).rgb;
                // the row's step holds at its middle; beyond the window's edge the edge row's (ViewBackdrop.DrawBeyond)
                float row = clamp(input.window.y - 0.5, 0.0, 127.0);
                int i = (int)row;
                float2 steps = 255.0 * float2(LOAD_TEXTURE2D(_RowSteps, int2(i, 0)).r, LOAD_TEXTURE2D(_RowSteps, int2(min(i + 1, 127), 0)).r);
                return half4(ShadedPicture(colour, uv, (int2)round(steps), row - i, true), 1.0);
            }
            ENDHLSL
        }
    }
}
