// EmissiveGlow.shader - UNDERLORD Leap 2 gate follow-up (Ada Gate C Major): dedicated unlit HDR glow shader for the
// emissive materials that cannot keep a working _EMISSION keyword on URP 17 Lit (Unity strips the keyword from the
// serialized material, so URP Lit emission stays inert and MaterialKeywordAudit cannot fix it).
//   Shader "Underlord/EmissiveGlow" - Unlit-style, single forward pass, no lighting, no keyword gate:
//     output = _BaseMap.rgb * _BaseColor.rgb * _EmissionColor.rgb   (HDR), distance fog mixed in.
//   - _BaseMap  : the sign painting for M_Sign_* (the same texture was their _EmissionMap); "white" when the material
//                 has no texture (Ashford_Sign_Neon, CityB_Sign_Neon, Kit_Glow_Warm, M_Grow_Glow, M_Scheme_Glow,
//                 M_House_Glass_Lit) -> the glow is _EmissionColor alone.
//   - _BaseColor: [MainColor], set to white by DayNightRigBuilder.ApplyEmissiveGlow when the shader is assigned (the
//                 old URP Lit albedo tint was the sign / neon colour; the hue now comes from the HDR _EmissionColor).
//   - _EmissionColor: [HDR], the whole glow colour / multiplier. DayNightLightingRig still scales it per renderer
//                 through a MaterialPropertyBlock (the material asset is never touched by the rig).
//   - One UnityPerMaterial CBUFFER holding every declared property, declared once in a SubShader-level HLSLINCLUDE
//     (Core.hlsl + CBUFFER, like Underlord/CharacterTone) -> SRP batcher compatible (a renderer with an MPB override falls
//     back to the standard path).
//   - No ShadowCaster / DepthOnly / DepthNormals pass on purpose: the glow surfaces are sign faces, window panes and
//     small prop accents - they do not cast shadows and do not need to appear in the depth prepasses.
//   - Fog: the same pattern as the compiled Underlord/CharacterTone shader (#pragma multi_compile_fog,
//     ComputeFogFactor(positions.positionCS.z) in the vertex stage, MixFog in the fragment stage; the pass includes
//     Lighting.hlsl, which pulls ShaderVariablesFunctions / the URP 17.7 fog helpers).
//   - _Smoothness / _Metallic are declared only so the material asset keeps its URP Lit property block (unused here).
// Assigned by Editor/DayNightRigBuilder.cs (ApplyEmissiveGlow) to the 10 emissive materials: M_Sign_Spur, M_Sign_Diner,
// M_Sign_CarWash, M_Sign_GrowRoom, Ashford_Sign_Neon, CityB_Sign_Neon, Kit_Glow_Warm, M_Grow_Glow, M_Scheme_Glow,
// M_House_Glass_Lit.
// Compiled in Unity 6000.7.1f1 / URP 17.7 (build-mac15.log: "Compiling shader "Underlord/EmissiveGlow"" -> Pass
// EmissiveGlow (vp, metal) / (fp, metal) finished, 2 variants each; [BuildScript] result=Succeeded 129.8 MB errors=0
// warnings=1; probe13 shows the Spur neon / billboards / windows glowing). First build (build-mac14.log) failed on Metal
// with "unrecognized identifier 'VertexPositionInputs'" for a pass-only Lighting.hlsl include at target 2.0 - the main
// agent restructured the pass to the CharacterTone shape (SubShader HLSLINCLUDE + Core.hlsl + CBUFFER, target 3.5).
Shader "Underlord/EmissiveGlow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (sign painting / white)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission Color (HDR)", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness (unused - palette compatibility)", Range(0, 1)) = 0.25
        _Metallic ("Metallic (unused - palette compatibility)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }
        LOD 100

        // Compiled-shape note (gate E, 2026-12-28): a pass-only `Lighting.hlsl` include with target 2.0 failed on
        // Metal ("unrecognized identifier 'VertexPositionInputs' at ShaderVariablesFunctions.hlsl(9)"). Mirrors the
        // compiled Underlord/CharacterTone structure: HLSLINCLUDE + Core.hlsl + UnityPerMaterial CBUFFER shared at
        // SubShader level, target 3.5 pass includes Lighting.hlsl (which pulls ShaderVariablesFunctions).
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Smoothness;
            half _Metallic;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "EmissiveGlow"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EmissiveGlowVertex
            #pragma fragment EmissiveGlowFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings EmissiveGlowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 EmissiveGlowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // Self-lit: base painting x base colour x HDR emission multiplier. No light, no ambient, no keyword.
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 glow = tex * _BaseColor.rgb * _EmissionColor.rgb;
                glow = MixFog(glow, input.fogFactor);
                return half4(glow, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
