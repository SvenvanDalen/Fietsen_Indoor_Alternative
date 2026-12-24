// Asfaltweg: textuur in meters, met belijning, banden- en slijtsporen en rafelige randen, alles uit de plek op de weg
// (uv.x = m vanaf het midden, uv.y = m langs de route; zie RouteView.AddStrip).
Shader "FietsApp/Weg"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Asfalt", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap("Asfalt normaal", 2D) = "bump" {}
        _BaseColor("Kleur", Color) = (1, 1, 1, 1)
        _TileSize("Tegelmaat (m)", Float) = 3
        _Smoothness("Gladheid", Range(0, 1)) = 0.2
        _HalfWidth("Halve wegbreedte (m)", Float) = 3
        _LineColor("Belijning", Color) = (0.82, 0.82, 0.79, 1)
        _LineWear("Slijtage van de belijning", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _LineColor;
            float _TileSize, _HalfWidth;
            half _Smoothness, _LineWear;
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Met gehele getallen: precies hetzelfde voor buurcellen, ook ver van de oorsprong.
            float Hash(float2 cell)
            {
                uint2 q = (uint2)(int2)cell * uint2(1597334673u, 3812015801u);
                return ((q.x ^ q.y) * 1597334673u) * (1.0 / 4294967295.0);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // Dekking van een streep rond center met halve breedte half; breder dan een pixel vaag, dus zonder kartels.
            float Stripe(float x, float center, float halfWidth)
            {
                float blur = max(fwidth(x), 0.008);
                return saturate((halfWidth - abs(x - center)) / blur + 0.5) * saturate(halfWidth * 2.0 / blur);
            }

            // Onderbroken streep: line_ meter verf, daarna gap meter niets.
            float Dash(float along, float line_, float gap)
            {
                float period = line_ + gap, blur = max(fwidth(along), 0.02);
                float p = abs(frac(along / period) * period - period * 0.5);
                float crisp = saturate((p - gap * 0.5) / blur + 0.5);
                return lerp(crisp, line_ / period, saturate(blur / period * 2.0 - 0.5)); // ver weg: gemiddelde
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float x = input.uv.x, along = input.uv.y;
                float distance = length(GetCameraPositionWS() - input.positionWS);
                float2 uv = input.uv / _TileSize;
                half3 near = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 broad = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * 0.13 + 0.37).rgb;
                half3 albedo = lerp(near, broad, 0.25 + 0.35 * saturate(distance / 60.0)) * _BaseColor.rgb;

                // Oud en nieuw asfalt, donkerdere rijsporen, en stof en gruis langs de rand.
                float patches = ValueNoise(float2(x * 0.35, along * 0.06)) * 0.6 + ValueNoise(float2(x * 1.3, along * 0.5)) * 0.4;
                albedo *= lerp(0.9, 1.08, patches);
                float track = exp(-pow((abs(x) - _HalfWidth * 0.5) / 0.42, 2.0));
                albedo *= 1.0 - 0.1 * track;
                float edge = abs(x) + (ValueNoise(float2(along * 1.7, x)) - 0.5) * 0.3;
                albedo = lerp(albedo, half3(0.24, 0.22, 0.18), smoothstep(_HalfWidth - 0.22, _HalfWidth + 0.1, edge) * 0.7);

                // Franse bergweg: midden 3 m streep en 10 m niets, randen 3 m streep en 3,5 m niets.
                float paint = Stripe(x, 0.0, 0.05) * Dash(along, 3.0, 10.0);
                paint = max(paint, Stripe(abs(x), _HalfWidth - 0.4, 0.05) * Dash(along + 1.5, 3.0, 3.5));
                float wear = ValueNoise(input.uv * float2(9.0, 5.0)) * 0.6 + ValueNoise(input.uv * float2(31.0, 23.0)) * 0.4;
                paint *= lerp(1.0, smoothstep(0.15, 0.6, wear + 0.15), _LineWear);
                albedo = lerp(albedo, _LineColor.rgb * lerp(0.8, 1.0, near.g * 2.0), paint * 0.92);

                float3 normalWS = normalize(input.normalWS);
                UNITY_BRANCH if (distance < 40.0)
                {
                    half2 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uv)).xy;
                    normalWS = normalize(normalWS + float3(bump.x, 0, bump.y) * (1.0 - distance / 40.0));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness + 0.12 * track;
                surface.occlusion = 1;
                surface.alpha = 1;

                half4 lit = UniversalFragmentPBR(inputData, surface);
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
