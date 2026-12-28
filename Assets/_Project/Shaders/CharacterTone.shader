// CharacterTone.shader - UNDERLORD VT-01: hand-written URP forward shader for the preset characters.
//   Shader "Underlord/CharacterTone"
//   - _BaseColor is [MainColor]: CharacterModelLibrary.Paint() keeps painting the palette through a
//     MaterialPropertyBlock (_BaseColor / _Color), so every MPB call still tints the character.
//   - wrap diffuse + a back-light transmission term (Subsurface Scattering stand-in), a small Blinn specular,
//     SampleSH ambient, soft main-light shadows, Fresnel rim light, distance fog.
//   - Passes: ForwardLit (LightMode UniversalForward), ShadowCaster, DepthOnly, DepthNormals (SSAO depth-normals
//     prepass + depth prepass see the characters). One UnityPerMaterial CBUFFER shared by every pass (SRP batcher).
//   - No texture inputs, no additional-light loop (Forward+ main light + SH ambient is the whole character lighting).
//   Selected per material by Editor/VisualToneBuilder.cs (skin / cloth / hair roles; eyes, shoes, metal, plaid top ...
//   stay on URP Lit). Compiled cleanly in Unity 6000.7.1f1 (build-mac10.log: 0 shader errors); 70 materials reference it.
Shader "Underlord/CharacterTone"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.16
        _RimColor("Rim Color", Color) = (1.0, 0.851, 0.690, 1.0)
        _RimPower("Rim Power", Range(0.5, 8.0)) = 3.0
        _RimIntensity("Rim Intensity", Range(0.0, 2.0)) = 0.35
        _SssColor("SSS Color", Color) = (0.878, 0.376, 0.290, 1.0)
        _SssStrength("SSS Strength", Range(0.0, 2.0)) = 0.0
        _SssWrap("SSS Wrap", Range(0.0, 1.0)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }
        LOD 100

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
            half4 _RimColor;
            half _RimPower;
            half _RimIntensity;
            half4 _SssColor;
            half _SssStrength;
            half _SssWrap;
        CBUFFER_END
        ENDHLSL

        // ------------------------------------------------------------------------------------------------------------
        //  Forward: main light (with shadows) + SH ambient + SSS wrap/back light + small Blinn spec + Fresnel rim
        // ------------------------------------------------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CharacterToneVertex
            #pragma fragment CharacterToneFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings CharacterToneVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normals.normalWS);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 CharacterToneFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 L = mainLight.direction;
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Wrap diffuse (soft terminator, SSS stand-in) + back-light transmission term.
                half ndl = dot(N, L);
                half wrap = _SssWrap;
                half diffuse = saturate((ndl + wrap) / (1.0 + wrap));
                half back = pow(saturate(dot(-N, L)), 2.0) * _SssStrength;

                // SH ambient (scene trilight ambient, trilight gradient sky/equator/ground).
                half3 ambient = SampleSH(N);

                // Small Blinn specular driven by _Smoothness.
                half smooth = saturate(_Smoothness);
                half3 H = normalize(L + V);
                half specPower = exp2(lerp(2.0, 9.0, smooth));
                half spec = pow(saturate(dot(N, H)), specPower) * smooth * 0.5;

                // Fresnel rim: scaled by main light visibility and a little by the ambient level so it reads at dusk.
                half fresnel = pow(1.0 - saturate(dot(V, N)), _RimPower);
                half ambientLevel = dot(ambient, half3(0.2126, 0.7152, 0.0722));
                half rimMask = saturate(0.55 + 0.45 * atten + 0.25 * ambientLevel);
                half3 rim = _RimColor.rgb * (fresnel * _RimIntensity * rimMask);

                half3 albedo = _BaseColor.rgb;
                half3 lit = albedo * (mainLight.color * (diffuse * atten) + _SssColor.rgb * (back * (0.35 + 0.65 * atten)) + ambient);
                lit += mainLight.color * (spec * atten);
                lit += rim;
                lit = MixFog(lit, input.fogFactor);

                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------------------------------------------------
        //  ShadowCaster: URP shadow-caster pattern (_LightDirection / _LightPosition, ApplyShadowBias, clamping)
        // ------------------------------------------------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVertex(ShadowAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------------------------------------------------
        //  DepthOnly: URP Forward+ depth prepass
        // ------------------------------------------------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            struct DepthOnlyAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthOnlyVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthOnlyVaryings DepthOnlyVertex(DepthOnlyAttributes input)
            {
                DepthOnlyVaryings output = (DepthOnlyVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(DepthOnlyVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------------------------------------------------
        //  DepthNormals: SSAO (depth-normals source) sees the characters - world normal packed with URP's helper
        // ------------------------------------------------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct DepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthNormalsVaryings DepthNormalsVertex(DepthNormalsAttributes input)
            {
                DepthNormalsVaryings output = (DepthNormalsVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(DepthNormalsVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                return half4(PackNormalWSToTexture(normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
