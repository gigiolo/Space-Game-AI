Shader "SpaceGame/WormholeGeodesicOuterLens"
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

        [Header(Exterior Lensing Envelope)]
        _OuterBlendStart ("Outer Blend Start (b / rho)", Range(1.1, 3.0)) = 1.75
        _OuterBlendEnd ("Outer Blend End (b / rho)", Range(1.4, 4.0)) = 2.80

        [Header(Relativistic Optics)]
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.08)) = 0.009
        _PhotonRingGlow ("Photon Sphere Caustic Glow", Range(0.0, 2.5)) = 0.22
        _Exposure ("Master Exposure", Range(0.1, 4.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "WormholeGeodesicOuterLensPass"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PI_CONST 3.14159265359

            struct Attributes
            {
                float4 positionOS : POSITION;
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
                float _OuterBlendStart;
                float _OuterBlendEnd;
                float _ChromaticAberration;
                float _PhotonRingGlow;
                float _Exposure;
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

            half3 SampleCubemapLensed(TEXTURECUBE_PARAM(cubeTex, cubeSamp), float3 baseDir, float3 perpDir, float caustic)
            {
                half3 col = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, baseDir, 0.0).rgb;
                float dispersion = caustic * _ChromaticAberration;
                if (dispersion > 0.0004)
                {
                    float3 dirR = normalize(baseDir + perpDir * dispersion);
                    float3 dirB = normalize(baseDir - perpDir * dispersion);
                    col.r = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, dirR, 0.0).r;
                    col.b = SAMPLE_TEXTURECUBE_LOD(cubeTex, cubeSamp, dirB, 0.0).b;
                }
                return col;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 camPos = _WorldSpaceCameraPos;
                float3 viewDir = normalize(input.positionWS - camPos);
                float3 sphereCenter = TransformObjectToWorld(float3(0.0, 0.0, 0.0));

                float3 toSphere = sphereCenter - camPos;
                float toSphereLen = length(toSphere);
                float3 axisToSphere = toSphereLen > 0.0001 ? (toSphere / toSphereLen) : viewDir;

                float cosPsi = clamp(dot(viewDir, axisToSphere), -1.0, 1.0);
                if (cosPsi <= 0.02)
                {
                    discard;
                }

                float psi = acos(cosPsi);
                float sinPsi = sqrt(max(0.0, 1.0 - cosPsi * cosPsi));
                float sinCrit = sin(clamp(_CritPsiNorm * PI_CONST, 0.001, 1.56));
                float bNorm = sinPsi / max(0.0001, sinCrit);

                // L'interno della sfera (b <= rho) è gestito in modo opaco da Wormhole_Sphere
                if (bNorm < 0.965)
                {
                    discard;
                }

                float blendEnd = max(_OuterBlendStart + 0.05, _OuterBlendEnd);
                float radialFade = 1.0 - smoothstep(_OuterBlendStart, blendEnd, bNorm);
                float angleFade = 1.0 - smoothstep(0.36 * PI_CONST, 0.47 * PI_CONST, psi);
                float alpha = saturate(radialFade * angleFade);
                if (alpha <= 0.002)
                {
                    discard;
                }

                float3 perpRaw = viewDir - axisToSphere * cosPsi;
                float perpLen = length(perpRaw);
                float3 perpDir = perpLen > 0.0001 ? (perpRaw / perpLen) : float3(0.0, 1.0, 0.0);

                float psiNorm = saturate(psi / PI_CONST);
                float4 lut = SAMPLE_TEXTURE2D_LOD(_GeodesicLUT, sampler_GeodesicLUT, float2(_CamLU, psiNorm), 0);

                float deltaPhi = max(0.0, lut.r);
                float universeMask = saturate(lut.g);
                float caustic = saturate(lut.b);
                float redshift = max(0.25, lut.a);

                half3 colA = half3(0.0, 0.0, 0.0);
                half3 colB = half3(0.0, 0.0, 0.0);

                if (universeMask > 0.002)
                {
                    float3 outDirB = normalize(axisToSphere * cos(deltaPhi) + perpDir * sin(deltaPhi));
                    colB = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseB, sampler_CubeUniverseB), outDirB, perpDir, caustic);
                }
                if (universeMask < 0.998)
                {
                    float thetaA = PI_CONST - deltaPhi;
                    float3 outDirA = normalize(axisToSphere * cos(thetaA) + perpDir * sin(thetaA));
                    colA = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseA, sampler_CubeUniverseA), outDirA, perpDir, caustic);
                }

                half3 spaceCol = lerp(colA, colB, (half)universeMask) * (half)(redshift * _Exposure);
                half photonBoost = (half)(pow(caustic, 1.7) * _PhotonRingGlow);
                half3 causticShimmer = lerp(spaceCol, half3(1.0, 0.95, 0.88), (half)0.35) * photonBoost;

                half3 finalRGB = max(spaceCol + causticShimmer, half3(0.0, 0.0, 0.0));
                return half4(finalRGB, (half)alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
