Shader "Aetheris/IridiumCorePlasma"
{
    Properties
    {
        [Header(Plasma Core Colors (HDR))]
        [HDR] _CoreColor ("Core Body Color", Color) = (3.6, 0.75, 4.8, 1.0)
        [HDR] _RimGlowColor ("Rim Corona Color", Color) = (4.8, 1.0, 6.4, 1.0)
        _RimPower ("Rim Fresnel Power", Range(0.5, 6.0)) = 2.0
        _EmissionBoost ("Base Emission Boost", Range(1.0, 10.0)) = 3.4

        [Header(Absorption Flash)]
        _AbsorptionFlash ("Absorption Flash Intensity", Range(0.0, 5.0)) = 0.0
        [HDR] _FlashColor ("Flash Glare Color", Color) = (6.5, 2.2, 8.5, 1.0)
    }

    SubShader
    {
        Tags 
        { 
            "Queue" = "Geometry+10" 
            "RenderType" = "Opaque" 
            "RenderPipeline" = "UniversalPipeline" 
        }

        ZWrite On
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 viewDirWS    : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _RimGlowColor;
                float _RimPower;
                float _EmissionBoost;
                float _AbsorptionFlash;
                float4 _FlashColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, float4(1,0,0,1));

                output.positionCS = vertexInput.positionCS;
                output.normalWS = normalInput.normalWS;
                output.viewDirWS = GetWorldSpaceViewDir(vertexInput.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                float NdotV = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - NdotV, _RimPower);

                // Corpo centrale e corona mantengono entrambi il ricco e brillante colore viola dell'iridio (come il bordo del varco)
                float3 corePurple = lerp(_CoreColor.rgb, _RimGlowColor.rgb, fresnel);
                float3 totalPlasma = corePurple * _EmissionBoost;

                // Micro-flash solo durante l'assorbimento effettivo di un frammento
                if (_AbsorptionFlash > 0.001)
                {
                    totalPlasma += _FlashColor.rgb * _AbsorptionFlash;
                }

                return half4(totalPlasma, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
