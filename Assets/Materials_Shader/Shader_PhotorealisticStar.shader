Shader "SpaceGame/PhotorealisticStar"
{
    Properties
    {
        [Header(Stellar Core and Photosphere Colors)]
        [HDR] _CoreColor ("Core High-Temp Color (HDR White)", Color) = (3.8, 3.8, 3.5, 1.0)
        [HDR] _PhotosphereColor ("Photosphere Base Color (HDR Gold)", Color) = (2.8, 2.1, 0.65, 1.0)
        [HDR] _LimbColor ("Limb Darkened Color (HDR Deep Orange)", Color) = (1.9, 0.85, 0.15, 1.0)
        [HDR] _IntergranularColor ("Intergranular Sinking Lanes (Cool Amber)", Color) = (0.65, 0.22, 0.05, 1.0)
        [HDR] _ChromosphereColor ("Chromosphere Rim Flare (Incandescent)", Color) = (3.5, 1.1, 0.35, 1.0)

        [Header(Limb Darkening Physics)]
        _LimbDarkeningCoeff ("Limb Darkening Minimum Base", Range(0.1, 0.9)) = 0.38
        _LimbDarkeningPower ("Limb Darkening Curvature", Range(0.5, 3.0)) = 1.25
        _RimIntensity ("Chromosphere Rim Blaze Intensity", Range(0.0, 5.0)) = 1.8
        _RimPower ("Chromosphere Rim Sharpness", Range(1.0, 8.0)) = 3.5

        [Header(Convective Granulation Multi Scale)]
        _GranulationScale ("Primary Granule Frequency (1000km)", Float) = 36.0
        _GranulationContrast ("Granulation Contrast / Depth", Range(0.5, 3.0)) = 1.3
        _MicroGranulationScale ("Micro Granulation Scale (Close Up)", Float) = 140.0
        _MicroGranulationStrength ("Micro Granulation Strength", Range(0.0, 2.0)) = 0.85
        _UltraGranulationScale ("Ultra Granulation Scale (Sub Kilometer)", Float) = 480.0
        _UltraGranulationStrength ("Ultra Granulation Strength", Range(0.0, 2.0)) = 0.50
        _NormalRelief ("Surface Normal Relief / Parallax", Range(0.0, 2.0)) = 0.65

        [Header(Solar Dynamics and Flow)]
        _BoilingSpeed ("Convective Boiling Speed", Range(0.0, 2.0)) = 0.45
        _DifferentialRotationSpeed ("Differential Rotation Shear", Range(0.0, 0.5)) = 0.08

        [Header(Sunspots and Active Regions)]
        _SunspotIntensity ("Sunspot Magnetic Activity", Range(0.0, 1.0)) = 0.70
        _SunspotScale ("Sunspot Group Scale", Float) = 5.5
        _SunspotThreshold ("Sunspot Formation Threshold", Range(0.2, 0.8)) = 0.46

        [Header(Overall Emission and Distance Adaptation)]
        _EmissionMultiplier ("Global Emission Multiplier", Range(0.5, 10.0)) = 2.6
        _ProximityExposureDamping ("Close-Up Exposure Damping (Anti-Whiteout)", Range(0.0, 0.9)) = 0.60
        _CloseUpDistance ("Close-Up Detail Full Distance", Float) = 6.0
        _FarDistance ("Far Distance Micro-Cull Cutoff", Float) = 35.0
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
            Name "PhotorealisticStarForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // Mobile keywords optimization
            #pragma multi_compile_local _ _MOBILE_LOW _MOBILE_BALANCED _MOBILE_HIGH
            #pragma multi_compile_local _ _SUNSPOTS_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 positionOS   : TEXCOORD2;
                float3 tangentWS    : TEXCOORD3;
                float3 bitangentWS  : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _PhotosphereColor;
                float4 _LimbColor;
                float4 _IntergranularColor;
                float4 _ChromosphereColor;

                float _LimbDarkeningCoeff;
                float _LimbDarkeningPower;
                float _RimIntensity;
                float _RimPower;

                float _GranulationScale;
                float _GranulationContrast;
                float _MicroGranulationScale;
                float _MicroGranulationStrength;
                float _UltraGranulationScale;
                float _UltraGranulationStrength;
                float _NormalRelief;

                float _BoilingSpeed;
                float _DifferentialRotationSpeed;

                float _SunspotIntensity;
                float _SunspotScale;
                float _SunspotThreshold;

                float _EmissionMultiplier;
                float _ProximityExposureDamping;
                float _CloseUpDistance;
                float _FarDistance;
                float _StarRadius;
            CBUFFER_END

            // Fast trigonometric-free 3D pseudo-random hash for mobile GPUs (FP16 friendly)
            half3 FastHash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Seamless 8-cell (2x2x2) 3D Voronoi cellular noise for convective granules.
            // Dynamically centers the 2 candidate cells per axis around f (step at 0.5),
            // guaranteeing C0 continuity with ZERO seams across integer coordinates.
            float SeamlessVoronoi3D(float3 p, float boilingPhase)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 o = step(0.5, f) - 1.0; // -1 if f < 0.5, else 0

                float minDistSq = 2.0;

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
                            float3 cellId = b + cell;
                            half3 h = FastHash33(cellId);

                            // Individual cell boiling phase: granules swell and reshape asynchronously
                            float cellPhase = h.x * 6.28318 + boilingPhase;
                            float3 animOffset = (frac(h + cellPhase * 0.15915) * 2.0 - 1.0) * 0.12;

                            float3 jitter = h * 0.40 + 0.30 + animOffset;
                            float3 diff = cell + jitter - f;
                            float dSq = dot(diff, diff);
                            minDistSq = min(minDistSq, dSq);
                        }
                    }
                }
                return sqrt(max(0.0, minDistSq));
            }

            // Wrapper for compatibility
            float FastVoronoi3D(float3 p)
            {
                return SeamlessVoronoi3D(p, 0.0);
            }

            // 3D Value Noise for smooth supergranulation, spicules and sunspots
            float FastValueNoise3D(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = FastHash33(b + float3(0,0,0)).x;
                float n100 = FastHash33(b + float3(1,0,0)).x;
                float n010 = FastHash33(b + float3(0,1,0)).x;
                float n110 = FastHash33(b + float3(1,1,0)).x;
                float n001 = FastHash33(b + float3(0,0,1)).x;
                float n101 = FastHash33(b + float3(1,0,1)).x;
                float n011 = FastHash33(b + float3(0,1,1)).x;
                float n111 = FastHash33(b + float3(1,1,1)).x;

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z);
            }

            // Evaluates convective boiling granulation with continuous temporal drifting
            float SampleGranulationBoiling(float3 p, float scale, float speed, float time)
            {
                float boilingPhase = time * speed;
                float d = SeamlessVoronoi3D(p * scale, boilingPhase);

                // Granule shape: bright convex core (d -> 0), dark sunken channels (d -> 1)
                float granule = saturate(1.0 - d * 1.35);
                return granule * granule;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInputs.positionCS;
                output.positionWS = vertexInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normalInputs.normalWS;
                output.tangentWS = normalInputs.tangentWS;
                output.bitangentWS = normalInputs.bitangentWS;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                float lenNorm = length(input.normalWS);
                float3 normalWS = (lenNorm > 1e-4) ? (input.normalWS / lenNorm) : float3(0.0, 1.0, 0.0);

                float camDist = length(GetCameraPositionWS() - input.positionWS);
                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Unit sphere coordinate for seamless 3D spherical mapping (no polar pinch)
                float lenOS = length(input.positionOS);
                float3 p = (lenOS > 1e-4) ? (input.positionOS / lenOS) : float3(0.0, 1.0, 0.0);

                // 1. Differential Solar Rotation
                // Equator rotates faster than polar latitudes (astrophysically accurate shear)
                float shear = 1.0 - 0.32 * (p.y * p.y);
                float rotAngle = _Time.y * _DifferentialRotationSpeed * shear;
                float sinR, cosR;
                sincos(rotAngle, sinR, cosR);
                float3 pRot = float3(p.x * cosR - p.z * sinR, p.y, p.x * sinR + p.z * cosR);

                // 2. Camera Distance Adaptive Level of Detail (LOD) - Continuous Progressive S-Curves
                // input.positionWS is already on the star surface: direct surface distance (camDist computed above)

                // Progressive smooth Hermite curves for continuous transition without slope kinks
                float closeRange = saturate(camDist / max(0.01, _CloseUpDistance));
                float closeUpFactor = 1.0 - smoothstep(0.0, 1.0, closeRange);

                float ultraRange = saturate(camDist / max(0.01, _CloseUpDistance * 0.35));
                float ultraCloseFactor = 1.0 - smoothstep(0.0, 1.0, ultraRange);

                // 3. Multi-Scale Granulation Synthesizer
                // Octave 1: Supergranulation macro currents (~30,000 km)
                float macroFlow = FastValueNoise3D(pRot * 3.8 + float3(_Time.y * 0.04, 0, _Time.y * 0.03));
                macroFlow = (macroFlow - 0.5) * 0.35;

                // Octave 2: Primary Granulation (~1000 km convective cells)
                float primaryGranules = SampleGranulationBoiling(pRot, _GranulationScale, _BoilingSpeed, _Time.y);
                float granulation = saturate(primaryGranules * _GranulationContrast + macroFlow);

                // Progressive Far-Distance Band-Limiting:
                // Smoothly filters out sub-pixel high-frequency noise at far distances to prevent sparkling / aliasing
                float farRange = saturate((camDist - _CloseUpDistance * 1.5) / max(0.01, _FarDistance - _CloseUpDistance * 1.5));
                float farFade = smoothstep(0.0, 1.0, farRange);
                granulation = lerp(granulation, 0.52, farFade * 0.40);

                // Octave 3: Micro-Granulation & Intergranular Magnetic Filigree (Continuous C1 fade)
                #if !defined(_MOBILE_LOW)
                // Micro-granules smoothly fade in with zero pop across the entire closeUp range
                float microGranules = SampleGranulationBoiling(pRot, _MicroGranulationScale, _BoilingSpeed * 1.5, _Time.y * 1.25);
                granulation = lerp(granulation, saturate(granulation + (microGranules - 0.5) * _MicroGranulationStrength), closeUpFactor * 0.85);

                // Magnetic bright points (solar filigree) clustered in sunken intergranular lanes
                float filigreeSeed = FastHash33(floor(pRot * (_MicroGranulationScale * 1.6))).x;
                float filigree = (filigreeSeed > 1e-4) ? (pow(max(1e-4, filigreeSeed), 12.0) * (1.0 - smoothstep(0.05, 0.35, granulation)) * closeUpFactor) : 0.0;
                granulation = saturate(granulation + filigree * 0.75);

                // Octave 4: Ultra Close-Up Plasma Grain (extreme close-up detail at <= 0.25m distance)
                float ultraNoise = FastValueNoise3D(pRot * _UltraGranulationScale + float3(_Time.y * 0.35, _Time.y * 0.22, 0.0));
                granulation = lerp(granulation, saturate(granulation + (ultraNoise - 0.5) * _UltraGranulationStrength), ultraCloseFactor * 0.70);
                #endif

                // 4. Sunspots and Active Magnetic Regions
                float sunspotUmbra = 0.0;
                float sunspotPenumbra = 0.0;
                float faculaeGlow = 0.0;

                #if defined(_SUNSPOTS_ON) || !defined(_MOBILE_LOW)
                if (_SunspotIntensity > 0.01)
                {
                    // Sunspots cluster in latitude active bands (+/- 10 to 35 degrees)
                    float lat = abs(pRot.y);
                    float spotBand = smoothstep(0.12, 0.22, lat) * smoothstep(0.58, 0.44, lat);

                    if (spotBand > 0.01)
                    {
                        float spotNoise = FastValueNoise3D(pRot * _SunspotScale + float3(47.2, 18.9, 93.1));
                        float spotVal = lerp(1.0, spotNoise, spotBand * _SunspotIntensity);

                        if (spotVal < _SunspotThreshold)
                        {
                            float normSpot = spotVal / max(0.001, _SunspotThreshold);
                            sunspotUmbra = saturate((0.42 - normSpot) / 0.42);

                            // Filamentary penumbra fibrils pointing toward umbra
                            float fibrilNoise = FastValueNoise3D(pRot * (_SunspotScale * 7.5));
                            float penumbraBase = saturate((1.0 - normSpot) / 0.58);
                            sunspotPenumbra = saturate(penumbraBase * (0.75 + 0.45 * fibrilNoise));
                        }
                        // Faculae: bright magnetic rings surrounding sunspot groups
                        faculaeGlow = smoothstep(_SunspotThreshold, _SunspotThreshold + 0.06, spotVal) *
                                      smoothstep(_SunspotThreshold + 0.16, _SunspotThreshold + 0.06, spotVal) * spotBand;
                    }
                }
                #endif

                // 5. Convective Surface 3D Depth & Micro-Slope Relief
                #if !defined(_MOBILE_LOW)
                if (_NormalRelief > 0.001)
                {
                    // Screen-space gradient of convective granulation for zero-cost 3D slope shading
                    float dHdx = ddx(granulation);
                    float dHdy = ddy(granulation);
                    float slope = sqrt(max(0.0, dHdx * dHdx + dHdy * dHdy));

                    // Convective foreshortening: sinking lane walls darken, convex domes catch radiosity
                    float depthOcclusion = saturate(1.0 - slope * (_NormalRelief * 8.0 * closeUpFactor));
                    granulation = lerp(granulation, granulation * depthOcclusion, closeUpFactor);
                }
                #endif

                // 6. Limb Darkening (Eddington Law of Radiative Transfer)
                // Viewing straight at the center penetrates deep into hot layers (mu = 1);
                // viewing the limb grazes cooler upper layers (mu -> 0).
                float mu = saturate(dot(normalWS, viewDirWS));
                float ldPower = max(0.1, _LimbDarkeningPower);
                float limbFactor = _LimbDarkeningCoeff + (1.0 - _LimbDarkeningCoeff) * pow(max(1e-4, mu), ldPower);

                // 7. Physical Stellar Plasma Color Blending
                // Center of convective cell: Hot rising plasma (Core Color)
                // Cell boundary: Cool sinking intergranular plasma (Intergranular Color)
                half3 hotPlasma = lerp(_PhotosphereColor.rgb, _CoreColor.rgb, saturate((granulation - 0.45) * 1.8));
                half3 coolPlasma = lerp(_IntergranularColor.rgb, _PhotosphereColor.rgb, saturate(granulation * 2.2));
                half3 granuleColor = lerp(coolPlasma, hotPlasma, granulation);

                // Apply limb darkening color shift toward rich golden/orange
                half3 surfacePlasma = lerp(_LimbColor.rgb, granuleColor, limbFactor);

                // Apply Sunspots darkening and Faculae brightening
                surfacePlasma = lerp(surfacePlasma, _IntergranularColor.rgb * 0.18, sunspotPenumbra * 0.70);
                surfacePlasma = lerp(surfacePlasma, float3(0.02, 0.01, 0.005), sunspotUmbra * 0.95);
                surfacePlasma += _CoreColor.rgb * (faculaeGlow * 0.65);

                // 8. Chromosphere Grazing Rim Blaze
                // Thin high-energy hydrogen-alpha layer that glows in profile along the limb
                float oneMinusMu = saturate(1.0 - mu);
                float rimPower = max(0.1, _RimPower);
                float rimGlow = (oneMinusMu > 1e-4) ? (pow(max(1e-4, oneMinusMu), rimPower) * _RimIntensity) : 0.0;
                surfacePlasma += _ChromosphereColor.rgb * rimGlow;

                // 9. Overall Emission and Proximity Exposure Adaptation
                // Continuous S-curve exposure adaptation smoothly dampens excessive HDR bloom
                // when approaching the surface so the delicate granulation, spicules, and sunspots remain crystal clear.
                float expRange = saturate(camDist / max(0.01, _CloseUpDistance * 1.2));
                float exposureT = smoothstep(0.0, 1.0, expRange);
                float exposureFactor = lerp(1.0 - _ProximityExposureDamping, 1.0, exposureT);
                half3 finalColor = surfacePlasma * (_EmissionMultiplier * exposureFactor);

                // Safety max luma clamp to avoid extreme HDR overflow
                half maxStarLuma = 25.0h;
                half currLuma = max(finalColor.r, max(finalColor.g, finalColor.b));
                if (currLuma > maxStarLuma)
                {
                    finalColor *= (maxStarLuma / max(0.001h, currLuma));
                }

                // Protezione totale anti-NaN / anti-Inf / anti-negativi:
                // I compilatori HLSL con ottimizzazioni aggressive fast-math eliminano isnan() ritenendolo sempre falso.
                // Il controllo intervallare (finalColor >= 0.0h && finalColor <= safeStarMax) garantisce che qualunque
                // valore NaN (la cui comparazione produce SEMPRE false) venga sostituito da un colore valido!
                half safeStarMax = maxStarLuma + 0.05h;
                half3 safeCore = max(half3(0.1h, 0.1h, 0.1h), (half3)_CoreColor.rgb);
                finalColor.r = (finalColor.r >= 0.0h && finalColor.r <= safeStarMax) ? finalColor.r : ((finalColor.r > safeStarMax) ? maxStarLuma : safeCore.r);
                finalColor.g = (finalColor.g >= 0.0h && finalColor.g <= safeStarMax) ? finalColor.g : ((finalColor.g > safeStarMax) ? maxStarLuma : safeCore.g);
                finalColor.b = (finalColor.b >= 0.0h && finalColor.b <= safeStarMax) ? finalColor.b : ((finalColor.b > safeStarMax) ? maxStarLuma : safeCore.b);

                // Fallback esplicito isnan / isinf
                if (isnan(finalColor.r) || isinf(finalColor.r) || finalColor.r < 0.0h) finalColor.r = safeCore.r;
                if (isnan(finalColor.g) || isinf(finalColor.g) || finalColor.g < 0.0h) finalColor.g = safeCore.g;
                if (isnan(finalColor.b) || isinf(finalColor.b) || finalColor.b < 0.0h) finalColor.b = safeCore.b;

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
