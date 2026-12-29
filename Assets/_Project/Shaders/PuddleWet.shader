// VT-02 (Rocco): rain puddles on a dusk street — procedural ripples + planar reflection + caustics.
// URP 17 (Unity 6) unlit transparent shader; single pass, no lighting (Core.hlsl + DistanceFog.hlsl).
//   _ReflectionTex : planar mirror RT rendered by Underlord.Gameplay.PlanarReflectionSurface
//                    (sampled with the MAIN camera's screen-space UV + ripple distortion).
//   ripple noise   : 2-octave value noise + 2 layers of expanding rain-drop rings (no textures).
//   caustics       : two scrolling ridged-noise layers multiplied -> bright cyan network.
//   Fresnel        : view vs world up (0,1,0); puddle darker in the middle, more mirror at grazing.
//   _EdgeSoftness  : soft radial alpha edge mask — alpha fades smoothly to 0 as the UV distance from
//                    the quad centre approaches 1 (quad edge midpoint: 0 at the edge; corners ~1.414
//                    are fully transparent). Range 0.01..1, default 0.35: full opacity out to radius
//                    0.65, fading 0.65 -> 1.0 (no hard square edge on the puddle quad; 1.0 would
//                    fade from the centre). Existing materials without the property get the default.
//   _FogAmount     : 0..1 multiplier on URP distance fog (default 1 = full fog). Fog keywords come
//                    from multi_compile_fog; the blend itself is URP 17's BlendDistanceFog(color,
//                    positionCS) (DistanceFog.hlsl — MixFog/ComputeFogFactor are the deprecated
//                    two-stage API in Fog.deprecated.hlsl and are not used here). Fogged RGB only;
//                    the alpha (edge mask) is unchanged. With fog disabled keywords it is a no-op.
//   _Wetness       : 0..1 puddle dampness from AtmosphereMoodRunner (WeatherMood.EffectiveWetness,
//                    MPB override per renderer). Scales the final alpha by Lerp(0.35, 1.0, _Wetness):
//                    drier puddles get fainter, wetter ones keep the full look. Default 1 = exactly the
//                    previous alpha (existing materials without the property render unchanged).
Shader "Underlord/PuddleWet"
{
    Properties
    {
        [NoScaleOffset] _ReflectionTex ("Planar Reflection (RT)", 2D) = "black" {}
        _Tint ("Puddle Tint", Color) = (0.125, 0.141, 0.180, 1)            // #20242E
        _CausticsColor ("Caustics Colour", Color) = (0.749, 0.910, 0.878, 1) // #BFE8E0
        _BaseColor ("Base Color (unused)", Color) = (1, 1, 1, 1)
        _Alpha ("Base Opacity", Range(0, 1)) = 0.55
        _DistortStrength ("Ripple Distort Strength", Range(0, 0.08)) = 0.012
        _RippleSpeed ("Ripple Speed", Range(0, 3)) = 0.35
        _CausticsStrength ("Caustics Strength", Range(0, 2)) = 0.55
        _CausticsScale ("Caustics Scale", Range(0.5, 40)) = 6.0
        _CausticsSpeed ("Caustics Speed", Range(0, 2)) = 0.25
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.5
        _FresnelBoost ("Fresnel Boost", Range(0, 4)) = 1.2
        _EdgeSoftness ("Edge Softness", Range(0.01, 1)) = 0.35
        _FogAmount ("Fog Amount", Range(0, 1)) = 1
        _Wetness ("Wetness", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "PuddleWet"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _CausticsColor;
                float4 _BaseColor;
                float _Alpha;
                float _DistortStrength;
                float _RippleSpeed;
                float _CausticsStrength;
                float _CausticsScale;
                float _CausticsSpeed;
                float _FresnelPower;
                float _FresnelBoost;
                float _EdgeSoftness;
                float _FogAmount;
                float _Wetness;
            CBUFFER_END

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uv = input.uv;
                // Screen-space position for sampling the planar reflection (the mirror camera uses the
                // same projection as this camera, so a point on the plane lands on the same screen UV).
                // positionNDC comes from GetVertexPositionInputs (Core.hlsl): the classic projective
                // screen position (clip.xy * 0.5 + clip.w with _ProjectionParams.x handling); the
                // fragment divides xy by w. URP 17 marks the old ComputeScreenPos helper deprecated.
                output.screenPos = pos.positionNDC;
                return output;
            }

            // ---------------------------------------------------------------- procedural noise

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Two-octave value noise (0..1).
            float Fbm2(float2 p)
            {
                float n = ValueNoise(p) * 0.65;
                n += ValueNoise(p * 2.03 + float2(17.1, 9.2)) * 0.35;
                return n;
            }

            // One layer of expanding rain-drop rings on a jittered cell grid (0..1, thin ring fading out).
            float RainRings(float2 p, float t)
            {
                float2 cell = floor(p);
                float2 local = frac(p) - 0.5;
                float h = Hash21(cell);
                float2 center = (float2(Hash21(cell + 3.1), Hash21(cell + 7.7)) - 0.5) * 0.55;
                float radius = frac(t * 0.5 + h) * 0.48;
                float dist = length(local - center);
                float ring = 1.0 - smoothstep(0.0, 0.07, abs(dist - radius));
                float life = 1.0 - frac(t * 0.5 + h);
                return ring * life * life;
            }

            // Two scrolling ridged-noise layers multiplied -> an animated caustic network (0..1).
            float CausticNetwork(float2 uv, float t)
            {
                float2 flow = float2(t, t * 0.63);
                float a = 1.0 - abs(2.0 * ValueNoise(uv + flow) - 1.0);
                float b = 1.0 - abs(2.0 * ValueNoise(uv * 1.37 + float2(4.7, 2.3) - flow * 1.31) - 1.0);
                float c = a * b;
                return c * c;
            }

            // ---------------------------------------------------------------- fragment

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float rippleT = t * _RippleSpeed;

                // 1) Procedural ripples: scrolling noise + rain rings -> reflection UV distortion.
                float n1 = Fbm2(input.uv * 5.0 + float2(rippleT, rippleT * 0.6));
                float n2 = Fbm2(input.uv.yx * 7.0 - float2(rippleT * 0.8, rippleT * 0.5) + 13.7);
                float rings = RainRings(input.uv * 3.5 + 2.7, rippleT * 2.0)
                            + 0.7 * RainRings(input.uv * 5.5 + 9.3, rippleT * 1.7 + 0.41);
                float2 distort = (float2(n1, n2) - 0.5) * _DistortStrength + rings * (_DistortStrength * 0.6);

                // 2) Planar reflection: screen-space sample of the mirror RT, offset by the ripples.
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float2 reflectionUV = clamp(screenUV + distort, float2(0.001, 0.001), float2(0.999, 0.999));
                float3 refl = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, reflectionUV).rgb;
                if (dot(refl, 1.0) < 0.001)
                {
                    refl = _Tint.rgb; // no mirror RT yet / black: fall back to the puddle tint
                }

                // 3) Fresnel against world up (puddles lie flat): 0 looking down, 1 at grazing angles.
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float ndotv = saturate(viewDir.y);
                float fres = pow(1.0 - ndotv, _FresnelPower);

                // Puddle darker/tinted in the middle, more mirror-like at grazing angles.
                float3 color = refl * (0.65 + 0.35 * fres) + _Tint.rgb * (0.35 * (1.0 - fres));

                // 4) Water caustics: shimmering cyan network inside the puddle.
                float caustic = CausticNetwork(input.uv * _CausticsScale, t * _CausticsSpeed);
                color += _CausticsColor.rgb * (caustic * _CausticsStrength * (0.4 + 0.6 * fres));

                // 5) Alpha: base opacity in the middle, closing to opaque mirror at grazing angles.
                float alpha = saturate(_Alpha + (1.0 - _Alpha) * fres * _FresnelBoost);

                // 6) Soft radial edge mask: fade the alpha to 0 toward the quad edges (UV distance from
                //    the centre: 0 centre, 1 edge midpoints, ~1.414 corners) so the puddle has no hard
                //    square silhouette. _EdgeSoftness = width of the fade band (default 0.35 -> full
                //    opacity inside radius 0.65, 0 at the edge).
                float soft = clamp(_EdgeSoftness, 0.001, 1.0);
                float2 centred = (input.uv - 0.5) * 2.0;
                float edgeDist = length(centred);
                float edgeMask = 1.0 - smoothstep(1.0 - soft, 1.0, edgeDist);
                alpha *= edgeMask;

                // 6b) Wetness (AtmosphereMoodRunner MPB, default 1): drier puddles fade out, wetter keep the
                //     full look. alpha *= lerp(0.35, 1.0, _Wetness) - at _Wetness = 1 this is a no-op.
                alpha *= lerp(0.35, 1.0, saturate(_Wetness));

                // 7) URP distance fog (keywords from multi_compile_fog; BlendDistanceFog reads
                //    SV_POSITION). _FogAmount 0..1 lerps between unfogged and fully fogged RGB; the
                //    alpha is untouched. No-op when no fog keyword is enabled.
                float3 fogged = BlendDistanceFog(color, input.positionCS);
                color = lerp(color, fogged, saturate(_FogAmount));

                return half4(color, alpha) * _BaseColor; // _BaseColor is white (unused hook)
            }
            ENDHLSL
        }
    }
    FallBack Off
}
