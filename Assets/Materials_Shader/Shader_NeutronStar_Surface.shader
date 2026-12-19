Shader "SpaceGame/NeutronStar/Surface"
{
    Properties
    {
        [Header(Ultra Hot Degenerate Surface Palette)]
        [HDR] _CoreColor ("Core Blinding White-Cyan (HDR)", Color) = (4.2, 4.8, 5.8, 1.0)
        [HDR] _PhotosphereColor ("Surface Electric Cyan-Blue (HDR)", Color) = (1.3, 2.5, 4.8, 1.0)
        [HDR] _CrustDarkColor ("Magnetic Crust Troughs (Deep Cobalt)", Color) = (0.08, 0.14, 0.42, 1.0)
        [HDR] _FissureColor ("Plasma Fissure Arcs (Violet-Cyan)", Color) = (1.8, 2.9, 5.6, 1.0)
        [HDR] _LimbColor ("Fresnel Atmosphere Rim (Electric Blue)", Color) = (1.6, 2.8, 6.0, 1.0)

        [Header(Magnetic Polar Hotspots and Aurora)]
        _MagneticAxisOS ("Magnetic Axis (Object Space Unit Dir)", Vector) = (-0.469, 0.883, 0.0, 0.0)
        [HDR] _PolarHotspotColor ("Polar Hotspot Core (X-Ray White)", Color) = (5.5, 6.2, 7.5, 1.0)
        [HDR] _AuroraColor ("Polar Aurora Ring (Violet-Cyan)", Color) = (2.2, 1.1, 4.8, 1.0)
        _PolarSpotSize ("Polar Hotspot Angular Sharpness", Range(6.0, 48.0)) = 22.0
        _PolarSpotIntensity ("Polar Hotspot Intensity", Range(0.0, 6.0)) = 3.2
        _AuroraIntensity ("Polar Aurora Intensity", Range(0.0, 4.0)) = 1.6

        [Header(Crust Granulation and Starquake Activity)]
        _GranulationScale ("Primary Crust Cell Scale", Float) = 20.0
        _MicroScale ("Micro Plasma Detail Scale", Float) = 78.0
        _FissureSharpness ("Magnetic Fissure Sharpness", Range(1.0, 8.0)) = 3.8
        _CrustRelief ("Surface Relief Strength", Range(0.0, 2.0)) = 0.75
        _BoilingSpeed ("Plasma Pulse / Boiling Speed", Range(0.0, 4.0)) = 1.1
        _DriftSpeed ("Surface Plasma Shear Speed", Range(0.0, 1.0)) = 0.18
        _StarquakeFlicker ("Magnetic Flicker Amplitude", Range(0.0, 0.5)) = 0.12

        [Header(Optics and Distance Adaptation)]
        _LimbBrighteningPower ("Rim Brightening Power", Range(1.0, 8.0)) = 2.8
        _LimbBrighteningIntensity ("Rim Brightening Intensity", Range(0.0, 5.0)) = 2.2
        _EmissionMultiplier ("Global Emission Multiplier", Range(0.2, 8.0)) = 1.65
        _ProximityExposureDamping ("Close-Up Anti-Whiteout Damping", Range(0.0, 0.9)) = 0.45
        _StarRadius ("Star Nominal Radius", Float) = 0.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite On
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "NeutronStarSurfaceForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _PhotosphereColor;
                float4 _CrustDarkColor;
                float4 _FissureColor;
                float4 _LimbColor;

                float4 _MagneticAxisOS;
                float4 _PolarHotspotColor;
                float4 _AuroraColor;
                float _PolarSpotSize;
                float _PolarSpotIntensity;
                float _AuroraIntensity;

                float _GranulationScale;
                float _MicroScale;
                float _FissureSharpness;
                float _CrustRelief;
                float _BoilingSpeed;
                float _DriftSpeed;
                float _StarquakeFlicker;

                float _LimbBrighteningPower;
                float _LimbBrighteningIntensity;
                float _EmissionMultiplier;
                float _ProximityExposureDamping;
                float _StarRadius;
            CBUFFER_END

            // Hash trigonometric-free rapido compatibile mobile/desktop
            float3 FastHash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Voronoi 3D 2x2x2 continuo privo di cuciture polari (F1 e F2 per crepe magnetiche)
            float2 SeamlessVoronoiF1F2(float3 p, float phase)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 o = step(0.5, f) - 1.0;

                float f1 = 4.0;
                float f2 = 4.0;

                [unroll]
                for (int z = 0; z <= 1; z++)
                {
                    [unroll]
                    for (int y = 0; y <= 1; y++)
                    {
                        [unroll]
                        for (int x = 0; x <= 1; x++)
                        {
                            float3 cell = o + float3(x, y, z);
                            float3 h = FastHash33(b + cell);
                            float cellPhase = h.x * 6.2831853 + phase;
                            float3 anim = (frac(h + cellPhase * 0.1591549) * 2.0 - 1.0) * 0.11;
                            float3 diff = cell + (h * 0.42 + 0.29 + anim) - f;
                            float d = dot(diff, diff);
                            if (d < f1)
                            {
                                f2 = f1;
                                f1 = d;
                            }
                            else if (d < f2)
                            {
                                f2 = d;
                            }
                        }
                    }
                }
                return float2(sqrt(max(0.0, f1)), sqrt(max(0.0, f2)));
            }

            float FastValueNoise3D(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = FastHash33(b + float3(0, 0, 0)).x;
                float n100 = FastHash33(b + float3(1, 0, 0)).x;
                float n010 = FastHash33(b + float3(0, 1, 0)).x;
                float n110 = FastHash33(b + float3(1, 1, 0)).x;
                float n001 = FastHash33(b + float3(0, 0, 1)).x;
                float n101 = FastHash33(b + float3(1, 0, 1)).x;
                float n011 = FastHash33(b + float3(0, 1, 1)).x;
                float n111 = FastHash33(b + float3(1, 1, 1)).x;

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                float lenN = length(input.normalWS);
                float3 normalWS = (lenN > 1e-4) ? (input.normalWS / lenN) : float3(0.0, 1.0, 0.0);

                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Coordinata sferica unitaria senza cuciture né convergenza polare
                float lenOS = length(input.positionOS);
                float3 p = (lenOS > 1e-4) ? (input.positionOS / lenOS) : float3(0.0, 1.0, 0.0);

                // Shear equatoriale rapido del plasma sopra la crosta solida di neutroni
                float timeVal = _Time.y;
                float shear = 1.0 - 0.35 * (p.y * p.y);
                float rotAngle = timeVal * _DriftSpeed * shear;
                float sinR, cosR;
                sincos(rotAngle, sinR, cosR);
                float3 pDrift = float3(p.x * cosR - p.z * sinR, p.y, p.x * sinR + p.z * cosR);

                // Bande magnetiche/convettive ad alta energia attorno all'asse magnetico inclinato
                float magAxisLen = length(_MagneticAxisOS.xyz);
                float3 magAxis = (magAxisLen > 1e-4) ? (_MagneticAxisOS.xyz / magAxisLen) : float3(0.0, 1.0, 0.0);
                float magLat = abs(dot(p, magAxis)); // 1 ai poli magnetici, 0 all'equatore magnetico

                // Distorsione di flusso (domain warping leggero per filamenti magnetici)
                float warp = FastValueNoise3D(pDrift * 5.0 + float3(0.0, timeVal * 0.25, 0.0)) - 0.5;
                float3 pW = pDrift + warp * 0.09;
                float pWLen = length(pW);
                float3 pWarped = (pWLen > 1e-4) ? (pW / pWLen) : pDrift;

                // 1. Crosta degenere e crepe magnetiche (Voronoi F2-F1)
                float phase = timeVal * _BoilingSpeed;
                float2 vor = SeamlessVoronoiF1F2(pWarped * _GranulationScale, phase);
                float edgeDist = saturate(vor.y - vor.x);
                float fissure = pow(max(1e-4, 1.0 - saturate(edgeDist * 3.2)), _FissureSharpness);
                float cellCore = saturate(1.0 - vor.x * 1.35);
                cellCore = cellCore * cellCore;

                // 2. Dettaglio micro-plasma ravvicinato con attenuazione anti-aliasing a distanza
                float radiusSafe = max(0.05, _StarRadius);
                float farFade = 1.0 - smoothstep(radiusSafe * 8.0, radiusSafe * 42.0, camDist);
                float microN = FastValueNoise3D(pWarped * _MicroScale - float3(0.0, phase * 0.8, 0.0));
                float ultraBands = sin((pWarped.x * 18.0 + pWarped.z * 14.0 + warp * 9.0) * 1.2 + phase * 1.4) * 0.5 + 0.5;
                float detailMask = lerp(0.5, microN * 0.72 + ultraBands * 0.28, farFade);

                // 3. Rilievo convettivo screen-space (zero texture cost)
                float heightVal = cellCore * 0.65 + detailMask * 0.35 - fissure * 0.25;
                float dhdx = ddx(heightVal);
                float dhdy = ddy(heightVal);
                float slope = saturate(1.0 - (abs(dhdx) + abs(dhdy)) * 12.0 * _CrustRelief);

                // 4. Composizione colore superficiale blu-bianco / ciano / cobalto scuro
                float heat = saturate(cellCore * 0.55 + detailMask * 0.45) * slope;
                float3 surfColor = lerp(_CrustDarkColor.rgb, _PhotosphereColor.rgb, smoothstep(0.10, 0.72, heat));
                surfColor = lerp(surfColor, _CoreColor.rgb, smoothstep(0.58, 0.98, heat));

                // Crepe incandescenti (starquake magnetic rifts)
                float flicker = 1.0 + _StarquakeFlicker * (0.6 * sin(timeVal * 11.7) + 0.4 * sin(timeVal * 23.3 + 1.3));
                surfColor += _FissureColor.rgb * (fissure * (0.75 + 0.6 * detailMask) * flicker);

                // 5. Calotte polari magnetiche (Hotspots dei fasci relativistici) e anelli aurorali
                float polarSpot = pow(max(1e-4, magLat), _PolarSpotSize);
                float polarCorona = pow(max(1e-4, magLat), max(2.0, _PolarSpotSize * 0.32));

                // Anello aurorale vorticoso attorno a ciascun polo magnetico (evita pow(negativo, 2.0) che genera NaN!)
                float auroraDelta = (magLat - 0.87) * 14.0;
                float auroraBand = exp(-(auroraDelta * auroraDelta));
                float swirlN = FastValueNoise3D(p * 16.0 + float3(sin(timeVal * 2.1), cos(timeVal * 1.7), timeVal * 0.9));
                float aurora = auroraBand * (0.45 + 0.95 * swirlN);

                surfColor += _PolarHotspotColor.rgb * (polarSpot * _PolarSpotIntensity * flicker);
                surfColor += _PhotosphereColor.rgb * (polarCorona * 0.55);
                surfColor += _AuroraColor.rgb * (aurora * _AuroraIntensity);

                // 6. Ottica del bordo: atmosfera plasma ultrafine + effetto gravità (limb brightening blu elettrico)
                float mu = saturate(dot(normalWS, viewDirWS));
                float oneMinusMu = saturate(1.0 - mu);
                // Sottile oscuramento intermedio + fortissimo bagliore al bordo atmosferico Fresnel
                float coreWeight = lerp(0.58, 1.08, pow(max(1e-4, mu), 0.75));
                float rimFresnel = pow(max(1e-4, oneMinusMu), _LimbBrighteningPower);

                surfColor = surfColor * coreWeight + _LimbColor.rgb * (rimFresnel * _LimbBrighteningIntensity);

                // 7. Compensazione anti-whiteout a distanza ultra-ravvicinata
                float closeT = 1.0 - smoothstep(radiusSafe * 1.05, radiusSafe * 6.5, camDist);
                float exposureScale = lerp(1.0, 1.0 - _ProximityExposureDamping, closeT);

                float3 finalColor = surfColor * (_EmissionMultiplier * exposureScale);
                finalColor = clamp(finalColor, float3(0.0, 0.0, 0.0), float3(14.0, 14.0, 14.0));

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                float3 safeFallback = float3(
                    (_PhotosphereColor.r >= 0.0 && _PhotosphereColor.r <= 14.0) ? _PhotosphereColor.r : 0.0,
                    (_PhotosphereColor.g >= 0.0 && _PhotosphereColor.g <= 14.0) ? _PhotosphereColor.g : 0.0,
                    (_PhotosphereColor.b >= 0.0 && _PhotosphereColor.b <= 14.0) ? _PhotosphereColor.b : 0.0);
                finalColor.r = (finalColor.r >= 0.0 && finalColor.r <= 14.0) ? finalColor.r : ((finalColor.r > 14.0) ? 14.0 : safeFallback.r);
                finalColor.g = (finalColor.g >= 0.0 && finalColor.g <= 14.0) ? finalColor.g : ((finalColor.g > 14.0) ? 14.0 : safeFallback.g);
                finalColor.b = (finalColor.b >= 0.0 && finalColor.b <= 14.0) ? finalColor.b : ((finalColor.b > 14.0) ? 14.0 : safeFallback.b);

                return half4((half3)finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
