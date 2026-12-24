// SPDX-License-Identifier: GPL-3.0-only
// An HD picture of the 2D screens drawn by OnGUI (HdArt.Draw): as GUI.DrawTexture draws it, but enlarged with sharp pixels.
// Lies in a Resources folder, since no scene or material asset names it.
Shader "DreamForge/HdPicture"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "../../SharpPixels.hlsl"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(appdata_img input)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord;
                return o;
            }

            fixed4 Frag(Varyings input) : SV_Target { return tex2D(_MainTex, SharpPixels(input.uv, _MainTex_TexelSize.zw)); }
            ENDHLSL
        }
    }
}
