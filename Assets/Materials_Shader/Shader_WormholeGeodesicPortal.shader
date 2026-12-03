Shader "SpaceGame/WormholeGeodesicPortal"
{
    Properties
    {
        [Header(Relativistic Lookup and Dual Universes)]
        _GeodesicLUT ("Geodesic LUT (RGBAHalf)", 2D) = "black" {}
        _CubeUniverseA ("Universe A Cubemap (Departure)", CUBE) = "" {}
        _CubeUniverseB ("Universe B Cubemap (Arrival)", CUBE) = "" {}

        [Header(Camera and Metric State)]
        _CamLU ("Normalized Camera Axial L (LUT U)", Range(0.0, 1.0)) = 0.25
        _CritPsiNorm ("Critical Psi Normalized (psi_crit / PI)", Range(0.005, 0.5)) = 0.14
        _EdgePsiFactor ("Sphere Limb Psi Multiplier", Range(1.0, 1.35)) = 1.09

        [Header(Relativistic Optics)]
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.08)) = 0.015
        _PhotonRingGlow ("Photon Sphere Caustic Glow", Range(0.0, 2.5)) = 0.85
        _Exposure ("Master Exposure", Range(0.1, 4.0)) = 1.0
        _RimPower ("Outer Rim Power", Range(1.0, 20.0)) = 10.0
        _RimIntensity ("Outer Rim Glow", Range(0.0, 4.0)) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WormholeGeodesicPortalPass"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PI_CONST 3.14159265359

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_GeodesicLUT);
            SAMPLER(sampler_GeodesicLUT);

            TEXTURECUBE(_CubeUniverseA);
            SAMPLER(sampler_CubeUniverseA);

            TEXTURECUBE(_CubeUniverseB);
            SAMPLER(sampler_CubeUniverseB);

            CBUFFER_START(UnityPerMaterial)
                float _CamLU;
                float _CritPsiNorm;
                float _EdgePsiFactor;
                float _ChromaticAberration;
                float _PhotonRingGlow;
                float _Exposure;
                float _RimPower;
                float _RimIntensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                return output;
            }

            half3 SampleCubemapLensed(TEXTURECUBE_PARAM(cubeTex, cubeSamp), float3 baseDir, float3 perpDir, float caustic, float mipLod)
            {
                half3 col = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, baseDir, mipLod).rgb;
                float dispersion = caustic * _ChromaticAberration;
                if (dispersion > 0.0004)
                {
                    float3 dirR = normalize(baseDir + perpDir * dispersion);
                    float3 dirB = normalize(baseDir - perpDir * dispersion);
                    col.r = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, dirR, mipLod).r;
                    col.b = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, dirB, mipLod).b;
                }
                return col;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 camPos = _WorldSpaceCameraPos;
                float3 viewDir = normalize(input.positionWS - camPos);
                float3 sphereCenter = TransformObjectToWorld(float3(0.0, 0.0, 0.0));

                float3 N = normalize(input.positionWS - sphereCenter);
                float cosTheta = saturate(dot(-viewDir, N));
                float r = sqrt(max(0.0, 1.0 - cosTheta * cosTheta));

                float3 toSphere = sphereCenter - camPos;
                float toSphereLen = length(toSphere);
                float3 axisToSphere = toSphereLen > 0.0001 ? (toSphere / toSphereLen) : viewDir;

                // Direzione ortogonale strettamente perpendicolare ad axisToSphere (coerente con WormholeGeodesicSky)
                float3 perpRaw = viewDir - axisToSphere * dot(viewDir, axisToSphere);
                float perpLen = length(perpRaw);
                if (perpLen < 0.0001)
                {
                    perpRaw = N - axisToSphere * dot(N, axisToSphere);
                    perpLen = length(perpRaw);
                }
                float3 perpDir = perpLen > 0.0001 ? (perpRaw / perpLen) : float3(0.0, 1.0, 0.0);

                // Angolo ottico esatto sin(psi) = r * sin(psi_crit), scalato da _EdgePsiFactor (1.0 al momento dell'ingresso)
                float sinCrit = sin(clamp(_CritPsiNorm * PI_CONST, 0.001, 1.56));
                float psi = asin(clamp(r * sinCrit, 0.0, 0.9999)) * _EdgePsiFactor;
                float psiNorm = min(0.495, psi / PI_CONST);

                float4 lut = SAMPLE_TEXTURE2D_LOD(_GeodesicLUT, sampler_GeodesicLUT, float2(_CamLU, psiNorm), 0);

                // R = deltaPhi continuo (>= 0); G = universeMask (0 = A, 1 = B)
                float deltaPhi = max(0.0, lut.r);
                float universeMask = saturate(lut.g);
                float caustic = saturate(lut.b);
                float redshift = max(0.25, lut.a);

                float mipLod = saturate(caustic * 1.35) * 1.25;

                half3 colA = half3(0.0, 0.0, 0.0);
                half3 colB = half3(0.0, 0.0, 0.0);

                if (universeMask > 0.002)
                {
                    float3 outDirB = normalize(axisToSphere * cos(deltaPhi) + perpDir * sin(deltaPhi));
                    colB = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseB, sampler_CubeUniverseB), outDirB, perpDir, caustic, mipLod);
                }
                if (universeMask < 0.998)
                {
                    float thetaA = PI_CONST - deltaPhi;
                    float3 outDirA = normalize(axisToSphere * cos(thetaA) + perpDir * sin(thetaA));
                    colA = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseA, sampler_CubeUniverseA), outDirA, perpDir, caustic, mipLod);
                }

                half3 spaceCol = lerp(colA, colB, (half)universeMask) * (half)(redshift * _Exposure);

                half photonBoost = (half)(pow(caustic, 1.7) * _PhotonRingGlow);
                half3 causticShimmer = lerp(spaceCol, half3(1.0, 0.94, 0.84), (half)0.35) * photonBoost;

                float rimFresnel = pow(1.0 - cosTheta, _RimPower);
                half3 rimGlow = half3(0.88, 0.94, 1.0) * (half)(rimFresnel * _RimIntensity);

                half3 finalRGB = spaceCol + causticShimmer + rimGlow;
                return half4(max(finalRGB, half3(0.0, 0.0, 0.0)), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
