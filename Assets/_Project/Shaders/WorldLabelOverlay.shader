// WorldLabelOverlay.shader - world-space interact / title labels drawn IN FRONT of geometry.
//   Shader "Underlord/WorldLabelOverlay"
//   The world-label widget (title, subtitle, "[E] ..." prompt text, pill background) renders through
//   legacy TextMesh + a small quad mesh. With the stock depth-tested materials a label anchored on or
//   just behind an interactable's collider top was clipped by the object itself (or by anything between
//   the camera and the anchor). This shader is a tiny unlit transparent pass with ZTest Always + ZWrite
//   Off, so the prompt text and its pill always sit visually in front of the interactable they belong to.
//   - _TextureRgb = 1: colour comes from the texture (pill capsule texture carries its background/border colour).
//   - _TextureRgb = 0: glyph font atlas -> RGB from vertex/text colour, coverage from texture alpha (GUI/Text style).
Shader "Underlord/WorldLabelOverlay"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _TextureRgb ("Texture RGB (1 = texture colour, 0 = glyph alpha only)", Float) = 1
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
        ZTest Always
        Cull Off
        Lighting Off

        Pass
        {
            Name "Overlay"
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
