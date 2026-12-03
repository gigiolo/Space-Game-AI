Shader "Aetheris/IridiumApertureBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Outer Color", Color) = (2.5, 0.4, 3.5, 1.0)
        [HDR] _CoreColor ("Beam Core Color", Color) = (5.0, 4.0, 6.0, 1.0)
        _Intensity ("Beam Intensity", Range(0.0, 5.0)) = 1.0
        _FalloffPower ("Longitudinal Falloff", Range(0.5, 5.0)) = 2.0
    }

    SubShader
    {
        Tags 
        { 
            "Queue" = "Transparent+50" 
            "RenderType" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        Blend One One // Additive
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
                float4 _CoreColor;
                float _Intensity;
                float _FalloffPower;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.x across beam [-1, 1], uv.y along beam [0, 1]
                float radial = saturate(1.0 - abs(input.uv.x * 2.0 - 1.0));
                float lengthwise = saturate(1.0 - input.uv.y);
                float beamShape = pow(radial, 2.0) * pow(lengthwise, _FalloffPower);

                float3 color = lerp(_BeamColor.rgb, _CoreColor.rgb, pow(radial, 4.0));
                float3 finalGlow = color * (beamShape * _Intensity * input.color.a);

                return half4(finalGlow, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
