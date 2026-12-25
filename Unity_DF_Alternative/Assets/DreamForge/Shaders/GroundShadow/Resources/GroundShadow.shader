// SPDX-License-Identifier: GPL-3.0-only
// The soft shadows on the ground under what stands on it (GroundShadowView, Simulation.GroundShadow): one plane on the floor in
// front of the eye, whose pixels take the darkest of the shadows over them, so that two over each other are no darker than one.
// It only takes a part of the light the floor is drawn with: it follows the shade, the distance, what the party sees in the
// dark and the option Brightness, and never lightens anything. Drawn after floor, decals and walls, which hide it where they stand before
// it, and before the sprites, which cover it. The mesh's coordinates are cells from the eye, x to the right and z in front.
// Lies in a Resources folder, since no scene or material asset names it.
Shader "DreamForge/GroundShadow"
{
    Properties
    {
        _Look ("Reach, fade", Vector) = (1, 1, 0, 0)
        _Count ("How many shadows", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+1" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend DstColor Zero, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MOST 64     // Simulation.GroundShadow.Most

            // not in UnityPerMaterial: the SRP batcher takes only what is a property from there, which an array cannot be
            float4 _Look;
            float _Count;
            float4 _Spots[MOST];    // the foot's edge: middle x, z, half its length; one over the seam round it
            float _Strengths[MOST]; // how much darker the ground is there

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 cells : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.cells = input.positionOS.xz;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float dark = 0.0;
                int count = min((int)_Count, MOST);
                for (int i = 0; i < count; i++)
                {
                    float2 d = input.cells - _Spots[i].xy;
                    d = float2(max(abs(d.x) - _Spots[i].z, 0.0), d.y) * _Spots[i].w;
                    dark = max(dark, _Strengths[i] * (1.0 - smoothstep(0.0, 1.0, length(d))));    // length: from the foot's edge as a part of its seam
                }
                dark *= saturate((_Look.x - input.cells.y) / _Look.y);
                return half4((1.0 - dark).xxx, 1.0);
            }
            ENDHLSL
        }
    }
}
