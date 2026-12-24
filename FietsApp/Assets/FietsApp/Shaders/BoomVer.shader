// Bomen verder weg (FietsApp.TreeField): per boom een vierkant dat rechtop naar de camera draait, met een plaatje van
// het model (Editor/TreeImpostorBaker). uv = hoek van het vierkant, z = soort (kolom in de atlas), w = hoogte in m.
Shader "FietsApp/BoomVer"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Plaatjes", 2D) = "white" {}
        _Cutoff("Uitsnijden onder", Range(0, 1)) = 0.4
        _Brightness("Helderheid", Range(0, 3)) = 1.3
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "DisableBatching" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_TexelSize;
            half _Cutoff, _Brightness;
        CBUFFER_END
        #include "Begroeiing.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // Zelfde uitsnede als TreeImpostorBaker: vierkant van 1,04 keer de hoogte, 2% onder de grond.
        static const float Side = 1.04, Below = 0.02, Species = 4.0;

        struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            half3 tint : TEXCOORD3;
            half fogFactor : TEXCOORD4;
            half share : TEXCOORD5;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            float3 foot = TransformObjectToWorld(input.positionOS.xyz);
            output.share = ImpostorShare(foot);
            float height = input.uv.w;
            float3 toCamera = normalize(float3(_WorldSpaceCameraPos.x - foot.x, 0.0001, _WorldSpaceCameraPos.z - foot.z));
            float3 right = normalize(cross(toCamera, float3(0, 1, 0)));
            float2 corner = input.uv.xy;
            output.positionWS = foot + right * ((corner.x - 0.5) * height * Side) + float3(0, (corner.y * Side - Below) * height, 0);
            // Dichtbij staat het echte model er; dan verdwijnt het hele vierkant.
            output.positionCS = output.share <= 0 ? float4(2, 2, 2, 1) : TransformWorldToHClip(output.positionWS);
            output.normalWS = right * (corner.x - 0.5) * 2.4 + float3(0, corner.y * 1.1, 0) + toCamera * 0.55;
            // Helft van de bomen gespiegeld, tegen herhaling.
            float across = frac(foot.x * 0.37 + foot.z * 0.71) < 0.5 ? corner.x : 1.0 - corner.x;
            output.uv = float2((input.uv.z + lerp(0.004, 0.996, across)) / Species, corner.y);
            output.tint = TreeTint(foot);
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        half4 Cut(Varyings input)
        {
            half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
            clip(texel.a - _Cutoff);
            clip(input.share - FadeNoise(input.positionCS));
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
            #pragma multi_compile_fog

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texel = Cut(input);
                half3 color = LightLeaves(texel.rgb * input.tint * _Brightness, normalize(input.normalWS), 0.6, input.positionWS);
                return half4(MixFog(color, input.fogFactor), 1);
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
            half4 Frag(Varyings input) : SV_Target { Cut(input); return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
