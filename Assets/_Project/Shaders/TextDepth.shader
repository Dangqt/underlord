// TextDepth.shader - depth-tested world-space legacy TextMesh label shader (Shader "Underlord/TextDepth").
//   Same unlit transparent pass as Underlord/WorldLabelOverlay (glyph font atlas: RGB from the TextMesh vertex
//   colour, coverage from texture alpha; _TextureRgb = 0) but with ZTest LEqual instead of ZTest Always.
//   The stock LegacyRuntime font material is ZTest Always + Cull Off, so a label drawn on one side of a plate
//   bled through the plate (mirrored) and through trees / buildings in front of it. Street-name blades, STOP /
//   BUS / PHONE plates, gate signs and scheme-building labels assign this material to their TextMesh
//   MeshRenderer instead: every label is proud on the side it reads from, back faces are culled (a label can
//   never show mirrored from behind) and opaque geometry occludes it (ZTest LEqual).
Shader "Underlord/TextDepth"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _TextureRgb ("Texture RGB (1 = texture colour, 0 = glyph alpha only)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Back
        Lighting Off

        Pass
        {
            Name "TextDepth"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _TextureRgb;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half3 rgb = input.color.rgb * _Color.rgb;
                rgb = lerp(rgb, t.rgb * rgb, saturate(_TextureRgb));
                half a = t.a * input.color.a * _Color.a;
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
