// Draaiende spaken: vanaf een paar meter per seconde zie je geen losse spaken meer maar een waas, dichter bij de naaf.
Shader "FietsApp/Spaken"
{
    Properties
    {
        _BaseColor("Kleur", Color) = (0.1, 0.1, 0.1, 1)
        _Density("Dekking maal straal (m)", Float) = 0.02
        _Strength("Hoe sterk de waas er is", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Density;
                half _Strength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 wheel : TEXCOORD0; float3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.wheel = input.positionOS.yz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                Light light = GetMainLight();
                half3 color = _BaseColor.rgb * (SampleSH(normal) + light.color * (0.25 + 0.4 * saturate(dot(normal, light.direction))));
                half alpha = saturate(_Density / max(length(input.wheel), 0.01)) * _Strength;
                return half4(MixFog(color, input.fog), min(alpha, 0.6));
            }
            ENDHLSL
        }
    }
}
