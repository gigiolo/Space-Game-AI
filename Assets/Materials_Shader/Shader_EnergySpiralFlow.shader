Shader "Aetheris/EnergySpiralFlow"
{
    Properties
    {
        [Header(Colors and Glow)]
        [HDR] _CoreColor ("Core Incandescent Color", Color) = (2.6, 2.8, 3.0, 1.0)
        _MasterBrightness ("Master Brightness", Range(0.1, 12.0)) = 1.6
        _NoBloomBoost ("No-Bloom Core Boost (Mobile Low)", Range(0.0, 3.0)) = 0.65

        [Header(Radial Profile)]
        _CoreSize ("Core Radius Ratio", Range(0.05, 0.8)) = 0.30
        _CoreIntensity ("Core Brightness", Range(0.0, 6.0)) = 2.4
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 5.0)) = 1.9
        _EdgeSoftness ("Outer Edge Softness", Range(0.01, 0.6)) = 0.28

        [Header(Spiral Vortex Trajectory)]
        _PlanetCenter ("Planet Center (World)", Vector) = (0, 0, 0, 0)
        _TargetPos ("Capacitor Target (World)", Vector) = (0, 2.4, 0, 0)
        _PlanetSafeRadius ("Minimum Safe Radius", Float) = 1.68
        _SwirlTurns ("Helical Turns", Range(0.0, 3.0)) = 0.425
        _OrbitLift ("Mid-Flight Radial Lift", Range(0.0, 2.0)) = 0.25
        _SuctionExponent ("Arrival Acceleration Curve", Range(0.5, 2.5)) = 1.25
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
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float  _MasterBrightness;
                float  _NoBloomBoost;
                float  _CoreSize;
                float  _CoreIntensity;
                float  _HaloFalloff;
                float  _EdgeSoftness;
                float4 _PlanetCenter;
                float4 _TargetPos;
                float  _PlanetSafeRadius;
                float  _SwirlTurns;
                float  _OrbitLift;
                float  _SuctionExponent;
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

                // Raggio: solleva dalla superficie, mantiene raggio di sicurezza e converge nel bersaglio
                float baseR = lerp(startDist, targetDist, smoothT);
                float midLift = sin(saturate(t) * 3.14159265) * _OrbitLift * (0.65 + 0.7 * seed);
                float safeR = max(_PlanetSafeRadius, baseR + midLift);
                float finalR = lerp(safeR, targetDist, smoothstep(0.84, 1.0, t));

                return planetCenter + dir * finalR;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                float t = saturate(input.uvAgeSeed.z);
                float seed = input.uvAgeSeed.w;

                // Offset billboard già orientato verso la camera da Shuriken
                float3 quadOffset = input.positionOS.xyz - input.center;
                float3 spiralPos = ComputeSpiralPosition(input.center, t, seed);

                // Fade dimensionale morbido alla nascita e convergenza nel nucleo all'arrivo
                float birthScale = smoothstep(0.0, 0.12, t);
                float arrivalScale = lerp(1.0, 0.25, smoothstep(0.82, 1.0, t));
                float3 worldPos = spiralPos + quadOffset * (birthScale * arrivalScale);

                output.positionCS = TransformWorldToHClip(worldPos);
                output.uv = input.uvAgeSeed.xy;
                output.agePercent = t;
                output.color = input.color;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = (input.uv - 0.5) * 2.0;
                float dist = length(centered);
                if (dist > 1.0) discard;

                float edgeMask = smoothstep(1.0, 1.0 - _EdgeSoftness, dist);
                float halo = pow(saturate(1.0 - dist), _HaloFalloff) * edgeMask;

                float coreDist = dist / max(_CoreSize, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.4);

                // Dissolvenza dolce alle estremità temporali
                float t = input.agePercent;
                float timeAlpha = smoothstep(0.0, 0.10, t) * (1.0 - smoothstep(0.88, 1.0, t));

                float3 baseRGB = input.color.rgb;
                float3 coreTint = lerp(_CoreColor.rgb, baseRGB * _CoreColor.rgb, 0.35);

                // Extra boost sul core utile quando il Bloom è disattivato su mobile Low Quality
                float effectiveCore = core * (_CoreIntensity + _NoBloomBoost);
                float3 finalRGB = (baseRGB * halo + coreTint * effectiveCore) * _MasterBrightness;
                float finalAlpha = saturate((halo * 0.85 + core * 0.95) * input.color.a * timeAlpha);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
