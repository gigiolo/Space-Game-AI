Shader "SpaceGame/InterstellarWormhole"
{
    Properties
    {
        [Header(Space Texture)]
        _SpaceTex ("Target Universe Texture (SpaceEngine)", 2D) = "black" {}
        _Color ("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _Exposure ("Exposure Brightness", Range(0.1, 5.0)) = 1.0

        [Header(Internal Lens Distortion)]
        _DistortionStrength ("Lens Distortion Strength", Range(0.0, 5.0)) = 1.4
        _DistortionPower ("Lens Radial Power", Range(0.5, 5.0)) = 2.0

        [Header(Internal Einstein Rosen Ring)]
        _EinsteinRingRadius ("Ring Radial Position", Range(0.3, 0.98)) = 0.82
        _EinsteinRingWidth ("Ring Width Sharpness", Range(0.01, 0.35)) = 0.08
        _EinsteinRingPower ("Ring Distortion Boost", Range(0.0, 8.0)) = 3.2
        _EinsteinRingGlow ("Ring Lensing Luminance Boost", Range(0.0, 3.0)) = 1.4

        [Header(Throat Rim Photon Horizon)]
        _RimPower ("Rim Sharpness Falloff", Range(1.0, 15.0)) = 6.0
        _RimIntensity ("Rim Glow Intensity", Range(0.0, 5.0)) = 1.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WormholePass"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PI_CONST 3.14159265359f

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            TEXTURE2D(_SpaceTex);
            SAMPLER(sampler_SpaceTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _SpaceTex_ST;
                float _Exposure;
                float _DistortionStrength;
                float _DistortionPower;
                float _EinsteinRingRadius;
                float _EinsteinRingWidth;
                float _EinsteinRingPower;
                float _EinsteinRingGlow;
                float _RimPower;
                float _RimIntensity;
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
                // 1. Vettore vista dalla camera alla superficie della sfera
                float3 cameraPos = _WorldSpaceCameraPos;
                float3 viewDir = normalize(input.positionWS - cameraPos);

                // 2. Normale geometrica perfetta dal centro della sfera
                float3 sphereCenter = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 N = normalize(input.positionWS - sphereCenter);

                // 3. Calcolo dell'angolo di visuale e distanza radiale apparente [0 = centro, 1 = bordo]
                float cosTheta = saturate(dot(-viewDir, N));
                float r = sqrt(max(0.0, 1.0 - cosTheta * cosTheta));

                // 4. Vettore radiale ortogonale sul piano apparente della sfera
                float3 radialDir = N - viewDir * dot(N, viewDir);
                float radLen = length(radialDir);
                radialDir = (radLen > 0.0001) ? (radialDir / radLen) : float3(0.0, 1.0, 0.0);

                // 5. Curvatura base della lente
                float baseDeflection = pow(r, _DistortionPower) * _DistortionStrength;

                // 6. Profilo dell'Anello di Einstein-Rosen interno
                float ringDist = abs(r - _EinsteinRingRadius);
                float ringProfile = exp(-pow(ringDist / max(0.001, _EinsteinRingWidth), 2.0));

                // 7. Amplificazione della deviazione angolare lungo l'anello di Einstein
                float totalDeflection = baseDeflection + (ringProfile * _EinsteinRingPower);
                float3 deflectedRay = normalize(viewDir * cos(totalDeflection) + radialDir * sin(totalDeflection));

                // 8. Campionamento sferico equirettangolare della texture spaziale
                float u = atan2(deflectedRay.z, deflectedRay.x) / (2.0 * PI_CONST) + 0.5;
                float v = asin(clamp(deflectedRay.y, -1.0, 1.0)) / PI_CONST + 0.5;

                half4 spaceColor = SAMPLE_TEXTURE2D(_SpaceTex, sampler_SpaceTex, float2(u, v));

                // 9. Amplificazione luminosa della lente lungo l'anello di Einstein (lensing magnification)
                half3 ringLensingGlow = spaceColor.rgb * (ringProfile * _EinsteinRingGlow);

                // 10. Bagliore del bordo estremo della gola (Photon sphere)
                float rimFresnel = pow(1.0 - cosTheta, _RimPower);
                half3 rimGlow = half3(rimFresnel, rimFresnel, rimFresnel) * _RimIntensity;

                // 11. Colore finale
                half3 finalRGB = (spaceColor.rgb + ringLensingGlow + rimGlow) * _Color.rgb * _Exposure;

                return half4(finalRGB, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
