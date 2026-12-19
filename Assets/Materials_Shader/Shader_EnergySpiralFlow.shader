Shader "Aetheris/EnergySpiralFlow"
{
    Properties
    {
        [Header(Colors and Glow)]
        [HDR] _CoreColor ("Core Incandescent Color", Color) = (2.6, 2.8, 3.0, 1.0)
        _MasterBrightness ("Master Brightness", Range(0.1, 12.0)) = 1.6
        _NoBloomBoost ("No-Bloom Core Boost (Mobile Low)", Range(0.0, 3.0)) = 0.65
        _EfficiencyFactor ("Thermal Efficiency Factor", Range(0.0, 1.0)) = 1.0

        [Header(Radial Profile)]
        _CoreSize ("Core Radius Ratio", Range(0.05, 0.8)) = 0.30
        _CoreIntensity ("Core Brightness", Range(0.0, 6.0)) = 2.4
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 5.0)) = 1.9
        _EdgeSoftness ("Outer Edge Softness", Range(0.01, 0.6)) = 0.28
        _CometStretch ("Comet Tail Stretch", Range(1.0, 8.0)) = 1.0

        [Header(Spiral Vortex Trajectory)]
        _PlanetCenter ("Planet Center (World)", Vector) = (0, 0, 0, 0)
        _TargetPos ("Capacitor Target (World)", Vector) = (0, 2.4, 0, 0)
        _PlanetSafeRadius ("Minimum Safe Radius", Float) = 1.68
        _SwirlTurns ("Helical Turns", Range(0.0, 3.0)) = 0.425
        _OrbitLift ("Mid-Flight Radial Lift", Range(0.0, 2.0)) = 0.25
        _SuctionExponent ("Arrival Acceleration Curve", Range(0.5, 2.5)) = 1.25

        [Header(Logistics Bottleneck Drift)]
        _BottleneckRejectRatio ("Bottleneck Reject Ratio", Range(0.0, 1.0)) = 0.0
        _RejectSplitMin ("Reject Split Min T", Range(0.05, 0.95)) = 0.35
        _RejectSplitMax ("Reject Split Max T", Range(0.05, 0.95)) = 0.70
        _RejectTangentSpeed ("Reject Tangent Drift Distance", Range(0.0, 5.0)) = 1.45
        _RejectOutwardSpeed ("Reject Radial Push Distance", Range(0.0, 3.0)) = 0.55
        _RejectDriftDrag ("Reject Drift Deceleration", Range(0.5, 6.0)) = 2.4
        _RejectFadeSpeed ("Reject Fade Speed Multiplier", Range(0.5, 4.0)) = 1.35
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha One
        ColorMask RGB
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                // xy: Billboard UV | z: AgePercent [0..1] | w: StableRandomX [0..1]
                float4 uvAgeSeed  : TEXCOORD0;
                // xyz: Particle emission origin in simulation (world) space
                float3 center     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float  agePercent : TEXCOORD1;
                float  rejectFade : TEXCOORD2;
                float2 cometParams : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float  _MasterBrightness;
                float  _NoBloomBoost;
                float  _CoreSize;
                float  _CoreIntensity;
                float  _HaloFalloff;
                float  _EdgeSoftness;
                float  _CometStretch;
                float4 _PlanetCenter;
                float4 _TargetPos;
                float  _PlanetSafeRadius;
                float  _SwirlTurns;
                float  _OrbitLift;
                float  _SuctionExponent;
                float  _BottleneckRejectRatio;
                float  _RejectSplitMin;
                float  _RejectSplitMax;
                float  _RejectTangentSpeed;
                float  _RejectOutwardSpeed;
                float  _RejectDriftDrag;
                float  _RejectFadeSpeed;
                float  _EfficiencyFactor;
            CBUFFER_END

            float3 ComputeSpiralPosition(float3 startPos, float t, float seed)
            {
                float3 planetCenter = _PlanetCenter.xyz;
                float3 targetPos = _TargetPos.xyz;

                float3 toTarget = targetPos - planetCenter;
                float targetDist = length(toTarget);
                if (targetDist < 0.0001)
                {
                    return lerp(startPos, targetPos, t);
                }
                float3 axis = toTarget / targetDist;

                float3 toStart = startPos - planetCenter;
                float startDist = length(toStart);
                if (startDist < 0.0001)
                {
                    return lerp(startPos, targetPos, t);
                }
                float3 dirStart = toStart / startDist;

                // Decomposizione rispetto all'asse pianeta -> condensatore
                float cosThetaStart = clamp(dot(dirStart, axis), -0.9995, 0.9995);
                float thetaStart = acos(cosThetaStart);

                float3 tangentRaw = dirStart - axis * cosThetaStart;
                float tangLenSq = dot(tangentRaw, tangentRaw);
                float3 fallbackPerp = normalize(cross(axis, abs(axis.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0)));
                float3 tangentStart = tangLenSq > 1e-6 ? (tangentRaw * rsqrt(tangLenSq)) : fallbackPerp;
                float3 bitangent = cross(axis, tangentStart);

                // Curva di avanzamento morbida all'uscita e accelerata verso l'assorbimento
                float smoothT = pow(saturate(t), _SuctionExponent);
                float theta = lerp(thetaStart, 0.0, smoothT);

                // Rotazione elicoidale attorno all'asse pianeta -> condensatore (0 a t=0 per partire esattamente dall'emitter)
                float seedBias = 0.72 + 0.56 * seed;
                float swirlAngle = _SwirlTurns * 6.2831853 * pow(saturate(t), 0.9) * seedBias;
                float sinPhi = sin(swirlAngle);
                float cosPhi = cos(swirlAngle);
                float3 radialOrtho = tangentStart * cosPhi + bitangent * sinPhi;

                float sinTheta = sin(theta);
                float cosTheta = cos(theta);
                float3 dir = normalize(axis * cosTheta + radialOrtho * sinTheta);

                // Raggio: parte esattamente dall'emitter a t=0, solleva oltre il raggio di sicurezza e converge nel bersaglio
                float baseR = lerp(startDist, targetDist, smoothT);
                float midLift = sin(saturate(t) * 3.14159265) * _OrbitLift * (0.65 + 0.7 * seed);
                float effectiveSafeR = lerp(startDist, _PlanetSafeRadius, smoothstep(0.0, 0.05, t));
                float safeR = max(effectiveSafeR, baseR + midLift);
                float finalR = lerp(safeR, targetDist, smoothstep(0.84, 1.0, t));

                return planetCenter + dir * finalR;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                float t = saturate(input.uvAgeSeed.z);
                float seed = input.uvAgeSeed.w;

                // Hash decorrelati da StableRandomX per selezionare particelle respinte su tutti i bracci della spirale
                float hReject = frac(sin(seed * 12.9898 + 1.2345) * 43758.5453);
                float hSplit  = frac(sin(seed * 78.2330 + 4.5678) * 24634.6345);
                float hSpread = frac(sin(seed * 37.7190 + 9.1011) * 19283.7465);

                float splitMin = min(_RejectSplitMin, _RejectSplitMax);
                float splitMax = max(_RejectSplitMin, _RejectSplitMax);
                float tSplit = lerp(splitMin, splitMax, hSplit);

                bool isDrifting = (_BottleneckRejectRatio > 0.0001) && (hReject < _BottleneckRejectRatio) && (t > tSplit);

                // Offset billboard già orientato verso la camera da Shuriken
                float3 quadOffset = input.positionOS.xyz - input.center;
                float3 finalPos;
                float rejectFade = 0.0;

                if (isDrifting)
                {
                    float3 pSplit = ComputeSpiralPosition(input.center, tSplit, seed);
                    float3 pNext = ComputeSpiralPosition(input.center, min(0.999, tSplit + 0.015), seed);

                    float3 tangRaw = pNext - pSplit;
                    float tangLen = length(tangRaw);
                    float3 tangentDir = tangLen > 1e-5 ? (tangRaw / tangLen) : float3(0.0, 1.0, 0.0);

                    float3 outRaw = pSplit - _PlanetCenter.xyz;
                    float outLen = length(outRaw);
                    float3 outwardDir = outLen > 1e-5 ? (outRaw / outLen) : float3(0.0, 1.0, 0.0);

                    float3 crossSide = cross(tangentDir, outwardDir);
                    float crossLenSq = dot(crossSide, crossSide);
                    float3 fallbackSide = normalize(cross(tangentDir, abs(tangentDir.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0)));
                    float3 sideDir = crossLenSq > 1e-5 ? (crossSide * rsqrt(crossLenSq)) : fallbackSide;

                    float remaining = max(0.001, 1.0 - tSplit);
                    float driftProgress = saturate((t - tSplit) / remaining);
                    float dragNorm = max(0.001, 1.0 - exp(-_RejectDriftDrag));
                    float dragCurve = (1.0 - exp(-_RejectDriftDrag * driftProgress)) / dragNorm;

                    // Scala la distanza sulla durata residua per mantenere coerente la velocità d'uscita a qualunque tSplit
                    float travelScale = remaining * 2.0;
                    float3 driftVel = tangentDir * _RejectTangentSpeed
                                    + outwardDir * _RejectOutwardSpeed
                                    + sideDir * ((hSpread - 0.5) * 0.35 * _RejectOutwardSpeed);

                    finalPos = pSplit + driftVel * (dragCurve * travelScale);
                    rejectFade = saturate(driftProgress * _RejectFadeSpeed);
                }
                else
                {
                    finalPos = ComputeSpiralPosition(input.center, t, seed);
                }

                // Dimensione non nulla fin dalla partenza sull'emitter (0.55x -> 1.0x);
                // le particelle nominali convergono nel nucleo, quelle respinte si restringono fino a sparire
                float birthScale = lerp(0.55, 1.0, smoothstep(0.0, 0.08, t));
                float arrivalScale = lerp(1.0, 0.25, smoothstep(0.82, 1.0, t));
                float rejectScale = lerp(1.0, 0.0, pow(max(1e-4, rejectFade), 0.85));
                float finalScale = birthScale * (isDrifting ? rejectScale : arrivalScale);

                float3 worldPos = finalPos + quadOffset * finalScale;
                float2 cometParams = float2(0.5, 1.0);

                if (!isDrifting && _CometStretch > 1.02)
                {
                    float quadRadius = length(quadOffset) * 0.70710678 * finalScale;
                    if (quadRadius > 1e-6)
                    {
                        float3 pPrev = ComputeSpiralPosition(input.center, max(0.0, t - 0.015), seed);
                        float3 pNext = ComputeSpiralPosition(input.center, min(1.0, t + 0.015), seed);
                        float3 velRaw = pNext - pPrev;
                        float velLenSq = dot(velRaw, velRaw);

                        float3 viewRaw = _WorldSpaceCameraPos - finalPos;
                        float viewLenSq = dot(viewRaw, viewRaw);

                        if (velLenSq > 1e-7 && viewLenSq > 1e-7)
                        {
                            float3 velDir = velRaw * rsqrt(velLenSq);
                            float3 viewDir = viewRaw * rsqrt(viewLenSq);
                            float3 sideRaw = cross(velDir, viewDir);
                            float sideLenSq = dot(sideRaw, sideRaw);

                            if (sideLenSq > 1e-4)
                            {
                                float sinAngle = sqrt(saturate(sideLenSq));
                                float flightMask = smoothstep(0.0, 0.08, t) * (1.0 - smoothstep(0.86, 1.0, t));
                                float effStretch = 1.0 + (_CometStretch - 1.0) * sinAngle * flightMask;

                                if (effStretch > 1.02)
                                {
                                    float3 sideDir = sideRaw * rsqrt(sideLenSq);
                                    float3 longDir = normalize(cross(viewDir, sideDir));

                                    float headLen = 1.0;
                                    float tailLen = effStretch;
                                    float alongOffset = lerp(-tailLen, headLen, input.uvAgeSeed.y) * quadRadius;
                                    float sideOffset = (input.uvAgeSeed.x - 0.5) * 2.0 * quadRadius;

                                    worldPos = finalPos + sideDir * sideOffset + longDir * alongOffset;
                                    cometParams = float2(tailLen / (tailLen + headLen), effStretch);
                                }
                            }
                        }
                    }
                }

                output.positionCS = TransformWorldToHClip(worldPos);
                output.uv = input.uvAgeSeed.xy;
                output.agePercent = t;
                output.rejectFade = rejectFade;
                output.cometParams = cometParams;
                output.color = input.color;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float dx = (input.uv.x - 0.5) * 2.0;
                float uvHeadY = clamp(input.cometParams.x, 0.5, 0.96);
                float effStretch = max(1.0, input.cometParams.y);
                float cometMix = saturate((effStretch - 1.0) * 1.25);

                float halo = 0.0;
                float core = 0.0;

                if (input.uv.y >= uvHeadY)
                {
                    float dy = (input.uv.y - uvHeadY) / max(1.0 - uvHeadY, 0.001);
                    float dist = length(float2(dx, dy));
                    if (dist > 1.0) discard;

                    float edgeMask = smoothstep(1.0, 1.0 - _EdgeSoftness, dist);
                    halo = pow(saturate(1.0 - dist), _HaloFalloff) * edgeMask;

                    float coreDist = dist / max(_CoreSize, 0.001);
                    core = pow(saturate(1.0 - coreDist), 2.4);
                }
                else
                {
                    float tailT = saturate((uvHeadY - input.uv.y) / max(uvHeadY, 0.001));
                    float roundDist = length(float2(dx, tailT * effStretch));

                    float edgeMaskRound = smoothstep(1.0, 1.0 - _EdgeSoftness, roundDist);
                    float roundHalo = pow(saturate(1.0 - roundDist), _HaloFalloff) * edgeMaskRound;

                    // Scia affusolata della cometa: si stringe e sfuma verso la coda
                    float tailWidth = lerp(1.0, 0.16, pow(tailT, 0.75));
                    float crossTail = abs(dx) / max(tailWidth, 0.001);
                    float wakeEdge = smoothstep(1.0, 1.0 - _EdgeSoftness, crossTail);
                    float wakeProfile = pow(saturate(1.0 - crossTail), _HaloFalloff * 0.95) * wakeEdge;
                    float wakeLongFade = pow(saturate(1.0 - tailT), 1.45);
                    float cometWake = wakeProfile * wakeLongFade * 0.90;

                    halo = max(roundHalo, cometWake * cometMix);

                    // Nucleo leggermente a goccia sulla cometa ad alta velocità, circolare quando effStretch == 1
                    float coreTailScale = effStretch / lerp(1.0, 1.85, cometMix);
                    float coreRadialDist = length(float2(dx, tailT * coreTailScale));
                    float coreDist = coreRadialDist / max(_CoreSize, 0.001);
                    core = pow(saturate(1.0 - coreDist), 2.4);

                    if (halo <= 0.0001 && core <= 0.0001) discard;
                }

                // Visibile fin dalla partenza sull'emitter (0.75 -> 1.0) e dissolvenza dolce all'arrivo
                float t = input.agePercent;
                float birthAlpha = lerp(0.75, 1.0, smoothstep(0.0, 0.05, t));
                float timeAlpha = birthAlpha * (1.0 - smoothstep(0.88, 1.0, t));

                float rf = saturate(input.rejectFade);
                float coreKill = 1.0 - smoothstep(0.0, 0.28, rf);
                float rejectAlpha = rf >= 0.999 ? 0.0 : pow(max(1e-4, 1.0 - rf), 1.5);

                float eff = saturate(_EfficiencyFactor);
                float3 baseRGB = input.color.rgb;
                float3 coreTint = lerp(_CoreColor.rgb, baseRGB * _CoreColor.rgb, lerp(0.85, 0.35, eff));

                // Extra boost sul core utile quando il Bloom è disattivato su mobile Low Quality;
                // si attenua con il calo dell'efficienza termica ma resta comunque leggibile al minimo
                float coreEffScale = lerp(0.38, 1.0, eff);
                float effectiveCore = core * (_CoreIntensity + _NoBloomBoost) * coreKill * coreEffScale;
                float3 finalRGB = (baseRGB * halo + coreTint * effectiveCore) * _MasterBrightness;
                float finalAlpha = saturate((halo * 0.85 + core * 0.95 * coreEffScale) * input.color.a * timeAlpha * rejectAlpha);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
