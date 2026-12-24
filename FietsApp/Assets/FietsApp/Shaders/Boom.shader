// Bomen en struiken dichtbij (FietsApp.TreeField): takken en bladtrossen met uitgesneden randen, tweezijdig, wuivend.
// Vertexkleur (TreeMeshes): r = hoeveel daglicht er komt, g = hoe ver het punt meewaait, b = verschil per tak.
Shader "FietsApp/Boom"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Atlas", 2D) = "white" {}
        _Cutoff("Uitsnijden onder", Range(0, 1)) = 0.35
        _Brightness("Helderheid", Range(0, 3)) = 1.3
        _Wind("Wind (m)", Range(0, 1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_TexelSize;
            half _Cutoff, _Brightness;
            float _Wind;
        CBUFFER_END
        #include "Begroeiing.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            half3 tint : TEXCOORD3;
            half daylight : TEXCOORD4;
            half fogFactor : TEXCOORD5;
            half share : TEXCOORD6;
        };

        float3 FootOf() { return TransformObjectToWorld(float3(0, 0, 0)); }

        float3 Sway(float3 positionWS, float3 foot, half4 color)
        {
            float phase = dot(foot.xz, float2(0.13, 0.17)) + color.b * 4.0;
            float gust = sin(_Time.y * 0.9 + phase) + 0.4 * sin(_Time.y * 2.7 + phase * 2.3);
            return positionWS + float3(0.8, 0.12 * sin(_Time.y * 3.1 + phase * 3.0), 0.6) * gust * _Wind * color.g;
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            float3 foot = FootOf();
            output.positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), foot, input.color);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv;
            output.tint = TreeTint(foot) * lerp(0.88, 1.12, input.color.b);
            output.daylight = input.color.r;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            output.share = ImpostorShare(foot);
            return output;
        }

        half4 Cut(Varyings input)
        {
            // Iets scherper dan normaal, zodat losse twijgen op 20 tot 60 m zichtbaar blijven.
            half4 texel = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv, -0.8);
            clip(texel.a - _Cutoff);
            clip(FadeNoise(input.positionCS) - input.share - 0.001);
            return texel;
        }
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texel = Cut(input);
                half3 color = LightLeaves(texel.rgb * input.tint * _Brightness, normalize(input.normalWS), input.daylight, input.positionWS);
                return half4(MixFog(color, input.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = Vert(input);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, _LightDirection, _LightDirection)));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half Frag(Varyings input) : SV_Target { Cut(input); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings input) : SV_Target { Cut(input); return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }

        Pass
        {
            // Alleen voor Editor/TreeImpostorBaker: de kale kleur, voor het plaatje van verre bomen.
            Name "Plaatje"
            Tags { "LightMode" = "Plaatje" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BakeVert
            #pragma fragment BakeFrag

            Varyings BakeVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = mul(UNITY_MATRIX_VP, mul(UNITY_MATRIX_M, float4(input.positionOS.xyz, 1)));
                output.uv = input.uv;
                output.tint = lerp(0.88, 1.12, input.color.b);
                output.daylight = input.color.r;
                return output;
            }

            half4 BakeFrag(Varyings input) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(texel.a - _Cutoff);
                return half4(texel.rgb * input.tint * lerp(0.45, 1.0, input.daylight), 1);
            }
            ENDHLSL
        }
    }
}
