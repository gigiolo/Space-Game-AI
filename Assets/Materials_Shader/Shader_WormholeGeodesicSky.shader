Shader "SpaceGame/WormholeGeodesicSky"
{
    Properties
    {
        [Header(Relativistic Lookup and Dual Universes)]
        _GeodesicLUT ("Geodesic LUT (RGBAHalf)", 2D) = "black" {}
        _CubeUniverseA ("Universe A Cubemap (Departure)", CUBE) = "" {}
        _CubeUniverseB ("Universe B Cubemap (Arrival)", CUBE) = "" {}

        [Header(Wormhole Frame and Camera State)]
        _WormholeForwardWS ("Wormhole Forward Axis WS", Vector) = (0, 0, 1, 0)
        _CamLU ("Normalized Camera Axial L (LUT U)", Range(0.0, 1.0)) = 0.5
        _PortalCollapseScale ("Back Portal Collapse Scale", Range(0.0, 1.0)) = 1.0

        [Header(Relativistic Optics)]
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.08)) = 0.009
        _PhotonRingGlow ("Photon Sphere Caustic Glow", Range(0.0, 2.5)) = 0.22
        _Exposure ("Master Exposure", Range(0.1, 4.0)) = 1.0
        _DitherStrength ("Anti-Banding Dither", Range(0.0, 1.0)) = 0.65
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+500"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Cull Front
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "WormholeGeodesicSkyPass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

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
                float4 _WormholeForwardWS;
                float _CamLU;
                float _PortalCollapseScale;
                float _ChromaticAberration;
                float _PhotonRingGlow;
                float _Exposure;
                half _DitherStrength;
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

            half GetBayerDither4x4(uint2 pixelPos)
            {
                const half bayer[16] = {
                     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
                };
                uint index = (pixelPos.y & 3) * 4 + (pixelPos.x & 3);
                return bayer[index] - 0.5;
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

                float3 rayDir = normalize(input.positionWS - _WorldSpaceCameraPos);
                float3 fwd = length(_WormholeForwardWS.xyz) > 0.0001
                    ? normalize(_WormholeForwardWS.xyz)
                    : float3(0.0, 0.0, 1.0);

                float cosPsi = clamp(dot(rayDir, fwd), -1.0, 1.0);
                float3 perpRaw = rayDir - fwd * cosPsi;
                float perpLen = length(perpRaw);
                float3 perpDir = perpLen > 0.0001 ? (perpRaw / perpLen) : float3(0.0, 1.0, 0.0);

                float collapseScale = saturate(_PortalCollapseScale);

                half3 finalRGB;
                if (collapseScale <= 0.0001)
                {
                    finalRGB = SAMPLE_TEXTURECUBE_LOD(_CubeUniverseB, sampler_CubeUniverseB, rayDir, 0.0).rgb * (half)_Exposure;
                }
                else
                {
                    float psi = atan2(perpLen, cosPsi);
                    float alpha = atan2(perpLen, -cosPsi);
                    float psiLut = psi;
                    float collapseConeMask = 1.0;

                    if (collapseScale < 0.9999)
                    {
                        float alphaScaled = alpha / collapseScale;
                        if (alphaScaled >= 0.35 * PI_CONST)
                        {
                            collapseConeMask = 0.0;
                        }
                        else
                        {
                            psiLut = PI_CONST - alphaScaled;
                            collapseConeMask = 1.0 - smoothstep(0.25 * PI_CONST, 0.35 * PI_CONST, alphaScaled);
                        }
                    }

                    if (collapseConeMask <= 0.0001)
                    {
                        finalRGB = SAMPLE_TEXTURECUBE_LOD(_CubeUniverseB, sampler_CubeUniverseB, rayDir, 0.0).rgb * (half)_Exposure;
                    }
                    else
                    {
                        float psiNorm = saturate(psiLut / PI_CONST);
                        float4 lut = SAMPLE_TEXTURE2D_LOD(_GeodesicLUT, sampler_GeodesicLUT, float2(_CamLU, psiNorm), 0);

                        // R = deltaPhi continuo (>= 0, senza discontinuità tra Universo A/B); G = universeMask (0 = A, 1 = B)
                        float deltaPhi = max(0.0, lut.r);
                        float universeMask = lerp(1.0, saturate(lut.g), collapseConeMask);
                        float caustic = saturate(lut.b) * collapseConeMask;
                        float redshift = lerp(1.0, max(0.25, lut.a), collapseConeMask);

                        float mipLod = 0.0;

                        half3 colA = half3(0.0, 0.0, 0.0);
                        half3 colB = half3(0.0, 0.0, 0.0);

                        if (universeMask > 0.002)
                        {
                            float defl = (deltaPhi - psiLut) * collapseScale * collapseConeMask;
                            float thetaB = psi + defl;
                            float3 outDirB = normalize(fwd * cos(thetaB) + perpDir * sin(thetaB));
                            colB = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseB, sampler_CubeUniverseB), outDirB, perpDir, caustic, mipLod);
                        }
                        if (universeMask < 0.998)
                        {
                            float thetaA = PI_CONST - deltaPhi;
                            float3 outDirA = normalize(fwd * cos(thetaA) + perpDir * sin(thetaA));
                            colA = SampleCubemapLensed(TEXTURECUBE_ARGS(_CubeUniverseA, sampler_CubeUniverseA), outDirA, perpDir, caustic, mipLod);
                        }

                        // Evita sparkle sub-pixel quando il diametro angolare scende sotto ~0.15°
                        float subPixelFade = collapseScale < 0.06 ? smoothstep(0.0, 0.06, collapseScale) : 1.0;
                        half3 portalRGB = lerp(colA, colB, (half)universeMask) * (half)(redshift * _Exposure);
                        half photonBoost = (half)(pow(caustic, 1.8) * _PhotonRingGlow * 0.45 * subPixelFade);
                        portalRGB += lerp(portalRGB, half3(1.0, 0.94, 0.84), (half)0.35) * photonBoost;

                        if (subPixelFade < 0.999)
                        {
                            half3 unlensedB = SAMPLE_TEXTURECUBE_LOD(_CubeUniverseB, sampler_CubeUniverseB, rayDir, 0.0).rgb * (half)_Exposure;
                            finalRGB = lerp(unlensedB, portalRGB, (half)subPixelFade);
                        }
                        else
                        {
                            finalRGB = portalRGB;
                        }
                    }
                }

                uint2 pixelPos = uint2(input.positionCS.xy);
                half dither = GetBayerDither4x4(pixelPos) * (_DitherStrength / (half)255.0);
                finalRGB += dither;

                return half4(max(finalRGB, half3(0.0, 0.0, 0.0)), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
