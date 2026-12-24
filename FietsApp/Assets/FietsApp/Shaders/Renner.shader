// Kleding en huid van de renner. De textuur wordt uitgerekend uit de plek op het lichaam in rust (uv = x, y, z in m),
// dus vouwen en weefsel zitten vast aan het lijf en bewegen met de benen mee.
Shader "FietsApp/Renner"
{
    Properties
    {
        _BaseColor("Kleur", Color) = (1, 1, 1, 1)
        _Smoothness("Gladheid", Range(0, 1)) = 0.3
        _Folds("Vouwen", Range(0, 2)) = 1
        _Weave("Weefsel", Range(0, 2)) = 1
        _Skin("Huid", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness, _Folds, _Weave, _Skin;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 rest : TEXCOORD0; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 rest : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.rest = input.rest;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float3 cell)
            {
                uint3 q = (uint3)(int3)cell * uint3(1597334673u, 3812015801u, 2798796415u);
                return ((q.x ^ q.y ^ q.z) * 1597334673u) * (1.0 / 4294967295.0);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // Hoogte (m) van de stof boven het gladde lichaam.
            float Relief(float3 p, float detail)
            {
                // Vouwen lopen dwars om het lijf: smal in de lengte, breed opzij.
                float warp = Noise3(p * 9.0) * 1.4;
                float fold = 1.0 - abs(2.0 * Noise3(float3(p.x * 7.0, p.y * 24.0 + warp, p.z * 20.0 - warp)) - 1.0);
                float height = fold * fold * 0.0022 * _Folds;
                float3 q = p * 1100.0; // ribbeltje van een millimeter of drie
                height += (sin(q.x + q.z) * sin(q.y * 1.1)) * 0.00006 * _Weave * detail;
                height += (Noise3(p * 420.0) - 0.5) * 0.00022 * _Skin * detail;
                return height;
            }

            // Buigt de normaal naar het reliëf. De richting komt uit de ruststand; dat een been intussen gedraaid is,
            // zie je aan zulke kleine oneffenheden niet. (Verschillen tussen buurpixels geven spikkels, want de
            // driehoeken zijn niet veel groter dan een pixel.)
            float3 Bump(float3 rest, float3 normalWS, float detail)
            {
                const float e = 0.0008;
                float here = Relief(rest, detail);
                float3 slope = float3(Relief(rest + float3(e, 0, 0), detail), Relief(rest + float3(0, e, 0), detail),
                    Relief(rest + float3(0, 0, e), detail)) - here;
                slope = TransformObjectToWorldDir(slope / e, false);
                return normalize(normalWS - (slope - normalWS * dot(slope, normalWS)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float distance = length(GetCameraPositionWS() - input.positionWS);
                float detail = saturate(1.5 - distance / 3.0); // het weefsel is alleen van dichtbij te zien
                float3 smoothNormal = normalize(input.normalWS);
                float3 normalWS = Bump(input.rest, smoothNormal, detail);

                half3 albedo = _BaseColor.rgb;
                float blotch = Noise3(input.rest * 26.0) * 0.6 + Noise3(input.rest * 75.0) * 0.4;
                albedo *= lerp(1.0, lerp(half3(0.9, 0.84, 0.82), half3(1.06, 1.04, 1.02), blotch), _Skin);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;

                half4 lit = UniversalFragmentPBR(inputData, surface);
                Light light = GetMainLight(inputData.shadowCoord);
                float facing = dot(smoothNormal, light.direction), rim = pow(1.0 - saturate(dot(normalWS, view)), 4.0);
                // Huid: licht dringt door en kleurt de overgang naar schaduw warm. Stof: een zachte gloed langs de rand.
                half3 bleed = half3(0.45, 0.14, 0.07) * saturate(1.0 - abs(facing - 0.02) * 3.2) * 0.35 * _Skin;
                lit.rgb += albedo * light.color * light.shadowAttenuation * bleed;
                lit.rgb += albedo * SampleSH(normalWS) * rim * 0.8 * saturate(_Weave);
                lit.rgb = MixFog(lit.rgb, inputData.fogCoord);
                return lit;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            // Voor de schaduw in hoeken en kuilen (SSAO).
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
