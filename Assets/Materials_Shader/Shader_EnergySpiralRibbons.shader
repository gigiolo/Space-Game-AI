Shader "Aetheris/EnergySpiralRibbons"
{
    Properties
    {
        [Header(Colors and Glow)]
        [HDR] _FlowColor ("Flow Color", Color) = (0.25, 0.85, 1.0, 1.0)
        [HDR] _CoreColor ("Core Incandescent Color", Color) = (2.2, 2.4, 2.8, 1.0)
        _Opacity ("Master Opacity", Range(0.0, 2.0)) = 0.0
        _Intensity ("Master Brightness", Range(0.0, 8.0)) = 1.6
        _EfficiencyFactor ("Thermal Efficiency Factor", Range(0.0, 1.0)) = 1.0

        [Header(Ribbon Geometry)]
        _ActiveArms ("Active Helical Arms", Range(0.0, 4.0)) = 4.0
        _RibbonWidth ("Ribbon Half Width", Range(0.005, 0.25)) = 0.042
        _CoreWidth ("Core Width Ratio", Range(0.02, 0.8)) = 0.24
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 4.0)) = 1.6

        [Header(Spiral Vortex Trajectory)]
        _PlanetCenter ("Planet Center (World)", Vector) = (0, 0, 0, 0)
        _TargetPos ("Capacitor Target (World)", Vector) = (0, 2.4, 0, 0)
        _PlanetSafeRadius ("Minimum Safe Radius", Float) = 1.68
        _StartTheta ("Start Polar Angle (Rad)", Range(0.3, 2.2)) = 1.25
        _SwirlTurns ("Helical Turns", Range(0.0, 3.0)) = 0.55
        _OrbitLift ("Mid-Flight Radial Lift", Range(0.0, 2.0)) = 0.26
        _SuctionExponent ("Arrival Curve Exponent", Range(0.5, 2.5)) = 1.25

        [Header(Wave Animation)]
        _PulseFrequency ("Energy Wave Frequency", Float) = 12.0
        _PulseIntensity ("Energy Wave Intensity", Range(0.0, 3.0)) = 1.15
        _FlowPhase ("Accumulated Wave Phase", Float) = 0.0
        _SpinPhase ("Accumulated Helix Spin Phase", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+55"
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
                // x: progress t [0..1] | y: cross UV [0..1]
                float2 uv         : TEXCOORD0;
                // x: armIndex [0..3] | y: sideSign (-1 or +1)
                float2 armData    : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  armIndex   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _FlowColor;
                float4 _CoreColor;
                float  _Opacity;
                float  _Intensity;
                float  _EfficiencyFactor;
                float  _ActiveArms;
                float  _RibbonWidth;
                float  _CoreWidth;
                float  _HaloFalloff;
                float4 _PlanetCenter;
                float4 _TargetPos;
                float  _PlanetSafeRadius;
                float  _StartTheta;
                float  _SwirlTurns;
                float  _OrbitLift;
                float  _SuctionExponent;
                float  _PulseFrequency;
                float  _PulseIntensity;
                float  _FlowPhase;
                float  _SpinPhase;
            CBUFFER_END

            float3 ComputeArmPoint(float t, float armIndex, float3 axis, float3 tangent0, float3 bitangent0, float targetDist)
            {
                float baseAngle = armIndex * 1.5707963 + _SpinPhase;
                float smoothT = pow(saturate(t), _SuctionExponent);
                float theta = lerp(_StartTheta, 0.0, smoothT);
                float swirl = _SwirlTurns * 6.2831853 * pow(saturate(t), 0.9);
                float angle = baseAngle + swirl;

                float sinA = sin(angle);
                float cosA = cos(angle);
                float3 radialOrtho = tangent0 * cosA + bitangent0 * sinA;

                float sinTheta = sin(theta);
                float cosTheta = cos(theta);
                float3 dir = normalize(axis * cosTheta + radialOrtho * sinTheta);

                float startR = _PlanetSafeRadius;
                float baseR = lerp(startR, targetDist, smoothT);
                float midLift = sin(saturate(t) * 3.14159265) * _OrbitLift;
                float safeR = max(_PlanetSafeRadius, baseR + midLift);
                float finalR = lerp(safeR, targetDist, smoothstep(0.84, 1.0, t));

                return _PlanetCenter.xyz + dir * finalR;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                float t = saturate(input.uv.x);
                float armIndex = input.armData.x;
                float sideSign = input.armData.y;

                output.uv = input.uv;
                output.armIndex = armIndex;

                float3 toTarget = _TargetPos.xyz - _PlanetCenter.xyz;
                float targetDist = length(toTarget);

                if (_Opacity <= 0.001 || targetDist < 0.001 || armIndex >= (_ActiveArms - 0.05))
                {
                    output.positionCS = TransformWorldToHClip(_TargetPos.xyz);
                    return output;
                }

                float3 axis = toTarget / targetDist;
                float3 refUp = abs(axis.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 tangent0 = normalize(cross(axis, refUp));
                float3 bitangent0 = cross(axis, tangent0);

                float3 pCurr = ComputeArmPoint(t, armIndex, axis, tangent0, bitangent0, targetDist);
                float3 pPrev = ComputeArmPoint(max(0.0, t - 0.015), armIndex, axis, tangent0, bitangent0, targetDist);
                float3 pNext = ComputeArmPoint(min(1.0, t + 0.015), armIndex, axis, tangent0, bitangent0, targetDist);

                float3 flowRaw = pNext - pPrev;
                float flowLenSq = dot(flowRaw, flowRaw);
                float3 flowDir = flowLenSq > 1e-6 ? (flowRaw * rsqrt(flowLenSq)) : axis;

                float3 viewRaw = _WorldSpaceCameraPos - pCurr;
                float viewLenSq = dot(viewRaw, viewRaw);
                float3 viewDir = viewLenSq > 1e-6 ? (viewRaw * rsqrt(viewLenSq)) : float3(0.0, 0.0, 1.0);

                float3 sideRaw = cross(flowDir, viewDir);
                float sideLenSq = dot(sideRaw, sideRaw);
                float3 sideVec = sideLenSq > 1e-6 ? (sideRaw * rsqrt(sideLenSq)) : tangent0;

                float midProfile = lerp(0.45, 1.15, sin(t * 3.14159265));
                float endTaper = 1.0 - smoothstep(0.84, 1.0, t) * 0.65;
                float worldWidth = _RibbonWidth * midProfile * endTaper;

                float3 worldPos = pCurr + sideVec * (sideSign * worldWidth);
                output.positionCS = TransformWorldToHClip(worldPos);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_Opacity <= 0.001) discard;

                float t = saturate(input.uv.x);
                float distFromCenter = abs(input.uv.y - 0.5) * 2.0;

                // Dissolvenza dolce su partenza dal guscio emitter ed ingresso nel condensatore
                float startFade = smoothstep(0.0, 0.16, t);
                float endFade = 1.0 - smoothstep(0.84, 1.0, t);
                float endCapFade = startFade * endFade;

                float edgeFade = smoothstep(1.0, 0.25, distFromCenter);
                float halo = pow(saturate(1.0 - distFromCenter), _HaloFalloff) * edgeFade;

                float coreDist = distFromCenter / max(_CoreWidth, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.4);

                // Onde longitudinali che scorrono lungo la spirale verso il condensatore
                float phaseOffset = input.armIndex * 1.5707963;
                float w1 = sin(t * _PulseFrequency - _FlowPhase + phaseOffset);
                float w2 = sin(t * (_PulseFrequency * 0.618) - (_FlowPhase * 1.38) + phaseOffset * 1.7);
                float packet = saturate(pow(max(0.0, w1), 3.0) * 0.72 + pow(max(0.0, w2), 4.0) * 0.58);

                float eff = saturate(_EfficiencyFactor);
                float3 baseRGB = _FlowColor.rgb;
                float3 coreTint = lerp(_CoreColor.rgb, baseRGB * _CoreColor.rgb, lerp(0.88, 0.35, eff));
                float coreEffScale = lerp(0.28, 1.0, eff);

                float pulseBoost = packet * _PulseIntensity * saturate(core * 0.85 + halo * 0.45);
                float3 plasmaHalo = baseRGB * halo;
                float3 hotCore = coreTint * (core * coreEffScale * 1.35 + pulseBoost);
                float3 finalRGB = (plasmaHalo + hotCore) * _Intensity;

                float finalAlpha = saturate((halo * 0.75 + core * 0.85 * coreEffScale + pulseBoost * 0.35) * endCapFade * _Opacity);
                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
