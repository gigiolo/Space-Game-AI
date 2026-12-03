Shader "SpaceGame/BlackHole/EventHorizon"
{
    Properties
    {
        _PhotonRingColor ("Photon Ring Rim Color", Color) = (3.5, 3.0, 2.4, 1.0)
        _PhotonRingPower ("Photon Ring Rim Sharpness", Range(2.0, 40.0)) = 18.0
        _PhotonRingIntensity ("Photon Ring Emission Intensity", Range(0.0, 10.0)) = 4.5
        _AbsorptionDarkness ("Singularity Core Tint", Color) = (0.0, 0.0, 0.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "EventHorizonPass"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _PhotonRingColor;
                float _PhotonRingPower;
                float _PhotonRingIntensity;
                float4 _AbsorptionDarkness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float3 normal = normalize(input.normalWS);

                // Silhouette Fresnel per simulare l'anello di fotoni sottilissimo al bordo dell'orizzonte
                float NdotV = saturate(dot(normal, viewDir));
                float photonRim = pow(1.0 - NdotV, _PhotonRingPower);

                half3 rimEmission = _PhotonRingColor.rgb * (photonRim * _PhotonRingIntensity);
                half3 finalColor = _AbsorptionDarkness.rgb + rimEmission;

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
