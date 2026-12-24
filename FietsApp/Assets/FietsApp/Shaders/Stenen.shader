// Gestapelde of gelegde stenen, uitgerekend uit de plek (uv in meters: x langs de rij, y dwars op de rijen):
// kasseien op de weg en keermuren langs de weg. Elke steen heeft een eigen maat, kleur en bolling.
Shader "FietsApp/Stenen"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Korrel", 2D) = "gray" {}
        _ColorA("Steenkleur 1", Color) = (0.3, 0.29, 0.28, 1)
        _ColorB("Steenkleur 2", Color) = (0.42, 0.39, 0.35, 1)
        _JointColor("Voeg", Color) = (0.13, 0.115, 0.09, 1)
        _StoneSize("Steenmaat (m, langs de rij en rijhoogte)", Vector) = (0.19, 0.14, 0, 0)
        _Joint("Voegbreedte (m)", Float) = 0.016
        _Bulge("Bolling (m)", Float) = 0.014
        _Smoothness("Gladheid", Range(0, 1)) = 0.3
        _EdgeAt("Vuile rand vanaf (m uit het midden, 0 = geen)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _JointColor;
                float4 _StoneSize;
                float _Joint, _Bulge, _EdgeAt;
                half _Smoothness;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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

            // De steen onder uv: x = hoe hoog het oppervlak daar is (0 voeg, 1 midden), yz = nummer van de steen.
            float3 Stone(float2 uv)
            {
                float2 p = uv / _StoneSize.xy;
                p.y += (ValueNoise(uv * 1.3) - 0.5) * 0.2; // rijen liggen nooit kaarsrecht
                float row = floor(p.y);
                float x = p.x + Hash(float2(row, 17)) * 7.0;
                float column = floor(x);
                // Voegen verspringen per steen, dus de ene steen is langer dan de andere.
                float start = (Hash(float2(column, row)) - 0.5) * 0.45, end = 1.0 + (Hash(float2(column + 1, row)) - 0.5) * 0.45;
                float f = x - column;
                if (f < start) { column -= 1; end = start + 1.0; f += 1.0; start = (Hash(float2(column, row)) - 0.5) * 0.45; }
                else if (f > end) { column += 1; start = end - 1.0; f -= 1.0; end = 1.0 + (Hash(float2(column + 1, row)) - 0.5) * 0.45; }
                float2 toEdge = float2(min(f - start, end - f) * _StoneSize.x, min(frac(p.y), 1.0 - frac(p.y)) * _StoneSize.y);
                // Afgeronde hoeken: afstand tot de rand van een rechthoek met straal r.
                float r = min(_StoneSize.x, _StoneSize.y) * 0.3;
                float2 inside = max(r - toEdge, 0.0);
                float edge = r - length(inside);
                float height = smoothstep(_Joint * 0.5, _Joint * 0.5 + r, edge);
                return float3(height, column, row);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 normalWS = normalize(input.normalWS);
                float pixel = sqrt(length(ddx(uv)) * length(ddy(uv)));
                float detail = 1.0 - smoothstep(0.12, 0.5, pixel / _StoneSize.y); // te ver om losse stenen te zien: gemiddelde

                half3 grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * 0.6).rgb;
                float shade = ValueNoise(uv * float2(0.5, 0.35)) * 0.6 + ValueNoise(uv * 2.1) * 0.4;
                half3 albedo = lerp(_ColorA.rgb, _ColorB.rgb, shade);
                half3 average = lerp(albedo, _JointColor.rgb, 0.22);
                float gloss = _Smoothness;

                // Assen van de uv in de wereld; ook in het verre deel uitrekenen, want ddx mag niet in een vertakking.
                float3 dpx = ddx(input.positionWS), dpy = ddy(input.positionWS);
                float2 dux = ddx(uv), duy = ddy(uv);
                float3 across = cross(dpy, normalWS), along = cross(normalWS, dpx);
                float3 axisX = across * dux.x + along * duy.x, axisY = across * dux.y + along * duy.y;
                float scale = rsqrt(max(max(dot(axisX, axisX), dot(axisY, axisY)), 1e-20));

                UNITY_BRANCH if (detail > 0.0)
                {
                    const float e = 0.004;
                    float3 stone = Stone(uv);
                    float2 slope = float2(Stone(uv + float2(e, 0)).x, Stone(uv + float2(0, e)).x) - stone.x;
                    slope = clamp(slope * _Bulge / e, -1.2, 1.2);
                    // Elke steen ligt een tikje scheef.
                    float2 tilt = float2(Hash(stone.yz + 31.0), Hash(stone.yz + 77.0)) - 0.5;
                    slope += tilt * 0.16 * stone.x;
                    float side = dot(cross(dpx, dpy), normalWS) < 0.0 ? -1.0 : 1.0;
                    normalWS = normalize(normalWS - side * (axisX * slope.x + axisY * slope.y) * scale * detail);

                    float pick = Hash(stone.yz);
                    half3 rock = lerp(_ColorA.rgb, _ColorB.rgb, saturate(pick * 0.75 + shade * 0.4)) * lerp(0.8, 1.15, Hash(stone.yz + 5.0));
                    rock *= lerp(0.75, 1.2, grain.g * 1.6);
                    float solid = smoothstep(0.02, 0.35, stone.x);
                    albedo = lerp(average, lerp(_JointColor.rgb, rock, solid), detail);
                    gloss *= lerp(1.0, solid, detail);
                }
                else albedo = average;

                if (_EdgeAt > 0.0)
                {
                    float edge = abs(uv.x) + (ValueNoise(uv * float2(1.0, 1.7)) - 0.5) * 0.5;
                    albedo = lerp(albedo, _JointColor.rgb * 1.5, smoothstep(_EdgeAt - 0.5, _EdgeAt + 0.1, edge) * 0.8);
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
                surface.smoothness = gloss;
                surface.occlusion = 1;
                surface.alpha = 1;

                half4 lit = UniversalFragmentPBR(inputData, surface);
                lit.rgb = MixFog(lit.rgb, inputData.fogCoord);
                return lit;
            }
            ENDHLSL
        }

        UsePass "FietsApp/Weg/SHADOWCASTER"
        UsePass "FietsApp/Weg/DEPTHONLY"
        UsePass "FietsApp/Weg/DEPTHNORMALS"
    }
}
