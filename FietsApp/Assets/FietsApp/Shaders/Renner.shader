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
        _Kit("Naden, rits en zakken", Range(0, 1)) = 0
        _SpineStart("Onderkant rug, lengte in w", Vector) = (0, 1.1, -0.27, 0.53)
        _SpineUp("Richting van de rug", Vector) = (0, 0.49, 0.87, 0)
        _SpineBack("Richting naar de rugkant", Vector) = (0, 0.87, -0.49, 0)
        _HeadCenter("Midden van het hoofd", Vector) = (0, 1.46, 0.3, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness, _Folds, _Weave, _Skin, _Kit;
            float4 _SpineStart, _SpineUp, _SpineBack, _HeadCenter;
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 rest : TEXCOORD0; half4 open : COLOR; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 rest : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half open : TEXCOORD4; // hoe vrij de plek ligt (1) of juist in een hoek
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.rest = input.rest;
                output.open = input.open.r;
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

            // Lijn van halve breedte w rond d = 0, met een rand van een pixel (1 op de lijn).
            float Line(float d, float w, float pixel) { return 1.0 - smoothstep(w, w + max(pixel, 0.0006), abs(d)); }

            // Stiksels van het tenue op romp en heupen: rits, zakken, zoom, zijnaden en de naad van de broek.
            // x: hoe sterk er een naad is, y: ribbels van rits en elastiek.
            float2 Seams(float3 p, float pixel)
            {
                float3 r = p - _SpineStart.xyz;
                float f = dot(r, _SpineUp.xyz) / _SpineStart.w, back = dot(r, _SpineBack.xyz), x = abs(r.x);
                float body = step(x, 0.15) * step(-0.25, f) * step(f, 0.99), jersey = step(0.1, f);
                float zip = Line(r.x, 0.0035, pixel) * step(back, 0.0) * jersey;
                float pocket = step(0.03, back) * jersey;
                float opening = pocket * Line(f - 0.335 + x * 0.12, 0.003, pixel / _SpineStart.w) * step(x, 0.1);
                float sides = pocket * step(f, 0.335 - x * 0.12) * (Line(x - 0.034, 0.0012, pixel) + Line(x - 0.1, 0.0012, pixel));
                float hem = jersey * Line(f - 0.135, 0.002, pixel / _SpineStart.w);
                float panel = step(0.14, f) * step(f, 0.72) * Line(back - 0.004, 0.0012, pixel) * step(0.05, x);
                float bib = (1.0 - jersey) * (Line(r.x, 0.0012, pixel) + Line(x - 0.062, 0.0012, pixel)) * step(0.0, back);
                float elastic = jersey * step(f, 0.135) * (0.5 + 0.5 * sin(r.x * 1800.0));
                float teeth = zip * (0.5 + 0.5 * sin(f * _SpineStart.w * 2600.0));
                return body * float2(saturate(zip + opening + sides + hem + panel + bib), (elastic + teeth) * saturate(1.5 - pixel * 700.0));
            }

            // Waar de stof plooit: een gebogen renner staat strak over zijn rug, met dwarse plooien op de buik en bij de oksels.
            float Slack(float3 p)
            {
                if (_Kit <= 0.0) return 1.0;
                float3 r = p - _SpineStart.xyz;
                float f = dot(r, _SpineUp.xyz) / _SpineStart.w, back = dot(r, _SpineBack.xyz), x = abs(r.x);
                float body = smoothstep(0.17, 0.13, x) * smoothstep(-0.1, 0.05, f) * smoothstep(1.0, 0.9, f);
                float belly = smoothstep(0.03, -0.05, back) * smoothstep(0.8, 0.45, f);
                float armpit = smoothstep(0.13, 0.03, length(float3(x - 0.14, (f - 0.8) * _SpineStart.w, back + 0.02)));
                return lerp(1.1, 0.45 + 1.7 * belly, body) + 1.4 * armpit;
            }

            // Hoogte (m) van de stof boven het gladde lichaam.
            float Relief(float3 p, float detail, float pixel)
            {
                // Vouwen lopen dwars om het lijf: smal in de lengte, breed opzij.
                float warp = Noise3(p * 9.0) * 1.4;
                float fold = 2.0 * Noise3(float3(p.x * 7.0, p.y * 24.0 + warp, p.z * 20.0 - warp)) - 1.0;
                float small = 2.0 * Noise3(float3(p.x * 17.0 + warp, p.y * 52.0, p.z * 46.0 + warp)) - 1.0;
                float height = (exp(-5.0 * fold * fold) * 0.0026 + exp(-6.0 * small * small) * 0.0007) * _Folds * Slack(p); // ronde ruggen, geen scherpe knik
                height += (Noise3(p * float3(60.0, 30.0, 30.0)) - 0.5) * 0.0006 * _Skin; // spieren en pezen onder de huid
                float3 q = p * 1100.0; // ribbeltje van een millimeter of drie
                height += (sin(q.x + q.z) * sin(q.y * 1.1)) * 0.00006 * _Weave * detail;
                height += (Noise3(p * 420.0) - 0.5) * 0.0001 * _Skin * detail;
                if (_Kit > 0.0)
                {
                    float2 seams = Seams(p, pixel);
                    height += (seams.y * 0.0003 - seams.x * 0.0008) * _Kit;
                }
                return height;
            }

            // Buigt de normaal naar het reliëf. De richting komt uit de ruststand; dat een been intussen gedraaid is,
            // zie je aan zulke kleine oneffenheden niet. (Verschillen tussen buurpixels geven spikkels, want de
            // driehoeken zijn niet veel groter dan een pixel.)
            float3 Bump(float3 rest, float3 normalWS, float detail, float pixel)
            {
                const float e = 0.0008;
                float here = Relief(rest, detail, pixel);
                float3 slope = float3(Relief(rest + float3(e, 0, 0), detail, pixel), Relief(rest + float3(0, e, 0), detail, pixel),
                    Relief(rest + float3(0, 0, e), detail, pixel)) - here;
                slope = TransformObjectToWorldDir(slope / e, false);
                return normalize(normalWS - (slope - normalWS * dot(slope, normalWS)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float distance = length(GetCameraPositionWS() - input.positionWS);
                float detail = saturate(1.5 - distance / 3.0); // het weefsel is alleen van dichtbij te zien
                float3 smoothNormal = normalize(input.normalWS);
                float pixel = length(fwidth(input.rest)) * 0.7;
                float3 normalWS = Bump(input.rest, smoothNormal, detail, pixel);

                half3 albedo = _BaseColor.rgb;
                float blotch = Noise3(input.rest * 26.0) * 0.6 + Noise3(input.rest * 75.0) * 0.4;
                albedo *= lerp(1.0, lerp(half3(0.9, 0.84, 0.82), half3(1.06, 1.04, 1.02), blotch), _Skin);
                float open = lerp(1.0, input.open, 0.85);
                // Huid: rood waar het bloed zit, gloeiend in de plooien, en ongelijk glimmend van het zweet.
                albedo *= lerp(half3(1, 1, 1), lerp(half3(1.0, 0.86, 0.82), half3(0.98, 0.99, 0.97), smoothstep(0.3, 0.7, Noise3(input.rest * 9.0))), _Skin);
                float sweat = lerp(1.0, 0.75 + 0.6 * Noise3(input.rest * 34.0), _Skin);
                if (_Kit > 0.0) albedo *= 1.0 - 0.45 * _Kit * Seams(input.rest, pixel).x;
                if (_Skin > 0.0)
                {
                    // Gezicht: rodere lippen, neus en wangen van de inspanning, en een baardschaduw langs kaak en bovenlip.
                    float3 h = input.rest - _HeadCenter.xyz;
                    float lips = 1.0 - smoothstep(0.7, 1.1, length((h - float3(0.0, -0.057, 0.093)) / float3(0.022, 0.0105, 0.012)));
                    float cheek = 1.0 - smoothstep(0.2, 1.0, length((float3(abs(h.x), h.yz) - float3(0.042, -0.024, 0.07)) / 0.034));
                    float nose = 1.0 - smoothstep(0.3, 1.0, length((h - float3(0.0, -0.026, 0.106)) / 0.02));
                    float beard = smoothstep(0.1, 0.13, length(h)) * smoothstep(-0.03, -0.05, h.y) * smoothstep(-0.125, -0.1, h.y) * smoothstep(-0.01, 0.02, h.z);
                    beard = saturate(beard + smoothstep(1.3, 0.8, length((h - float3(0.0, -0.046, 0.094)) / float3(0.024, 0.008, 0.02))));
                    albedo *= lerp(half3(1, 1, 1), half3(0.8, 0.77, 0.77), beard * (0.65 + 0.35 * Noise3(input.rest * 900.0)) * (1.0 - lips));
                    albedo *= lerp(half3(1, 1, 1), half3(1.02, 0.8, 0.78), saturate(cheek * 0.6 + nose * 0.5));
                    albedo *= lerp(half3(1, 1, 1), half3(0.86, 0.55, 0.54), lips);
                }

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
                surface.smoothness = saturate(_Smoothness * sweat);
                surface.occlusion = open;
                surface.alpha = 1;

                surface.albedo *= lerp(lerp(half3(1, 1, 1), half3(1.0, 0.75, 0.68), _Skin), 1.0, open) * lerp(0.72, 1.0, open);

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
