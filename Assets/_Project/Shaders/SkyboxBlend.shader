// AAA skybox blend hook (Rocco): Underlord/SkyboxBlend — optional day / dusk / night equirect sky
// blend for DayNightLightingRig. Default-off: nothing uses this material until DayNightLightingRig's
// skyBlendMaterial + skyDayTexture + skyDuskTexture + skyNightTexture are all assigned (the rig then
// writes _BlendDusk / _BlendNight from SkyboxBlend.Weights(TimeOfDay01) and sets RenderSettings.skybox
// to this material; the current Sky_Ashford_Dusk skybox is left untouched while any field is empty).
//
// Uniforms driven by the rig: _BlendDusk, _BlendNight (0..1, sum <= 1; day weight = 1 - dusk - night),
// _DayTex / _DuskTex / _NightTex (Cube properties: a cubemap or an equirect texture imported as a
// Cubemap / "Cube" texture — Unity samples both through the cube sampler). _Exposure / _Tint are
// optional look knobs (defaults 1 = unchanged).
//
// URP 17 (Unity 6): plain skybox pass (Queue Background, no LightMode — Unity draws RenderSettings.skybox
// with it), Core.hlsl only, no fog, no lighting; sample by the view direction (object-space vertex
// position, the skybox mesh is centred on the camera). UNITY-COMPILE-UNVERIFIED (no Editor here).
Shader "Underlord/SkyboxBlend"
{
    Properties
    {
        _DayTex ("Day Sky (Cube / equirect)", Cube) = "_Skybox" {}
        _DuskTex ("Dusk Sky (Cube / equirect)", Cube) = "_Skybox" {}
        _NightTex ("Night Sky (Cube / equirect)", Cube) = "_Skybox" {}
        _BlendDusk ("Dusk Blend (0..1)", Range(0, 1)) = 0
        _BlendNight ("Night Blend (0..1)", Range(0, 1)) = 0
        _Exposure ("Exposure", Range(0, 4)) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100
        Cull Off
        ZWrite Off

        Pass
        {
            Name "SkyboxBlend"

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _BlendDusk;
                float _BlendNight;
                float _Exposure;
            CBUFFER_END

            TEXTURE_CUBE(_DayTex);
            SAMPLER(sampler_DayTex);
            TEXTURE_CUBE(_DuskTex);
            SAMPLER(sampler_DuskTex);
            TEXTURE_CUBE(_NightTex);
            SAMPLER(sampler_NightTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The skybox mesh is centred on the camera: the object-space direction IS the view direction.
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                half dusk = saturate(_BlendDusk);
                half night = saturate(_BlendNight);
                // Weights come from SkyboxBlend.Weights (day + dusk + night = 1); if _BlendDusk +
                // _BlendNight > 1 (hand-set material) normalise them so the sky never brightens.
                half total = dusk + night;
                half norm = total > 1.0h ? (1.0h / total) : 1.0h;
                dusk *= norm;
                night *= norm;
                half day = saturate(1.0h - dusk - night);

                half3 cDay = SAMPLE_TEXTURECUBE_LOD(_DayTex, sampler_DayTex, dir, 0).rgb;
                half3 cDusk = SAMPLE_TEXTURECUBE_LOD(_DuskTex, sampler_DuskTex, dir, 0).rgb;
                half3 cNight = SAMPLE_TEXTURECUBE_LOD(_NightTex, sampler_NightTex, dir, 0).rgb;
                half3 color = cDay * day + cDusk * dusk + cNight * night;
                color *= (half)_Exposure * _Tint.rgb;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
