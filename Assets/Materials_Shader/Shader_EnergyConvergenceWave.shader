Shader "Aetheris/EnergyConvergenceWave"
{
    Properties
    {
        [Header(Colors and Glow)]
        [HDR] _WaveColor ("Wave Plasma Color", Color) = (0.35, 0.90, 1.0, 1.0)
        [HDR] _CoreColor ("Hot Core Color", Color) = (2.4, 2.7, 3.0, 1.0)
        _MasterBrightness ("Master Brightness", Range(0.1, 10.0)) = 2.0
        _NoBloomBoost ("No-Bloom Core Boost (Mobile Low)", Range(0.0, 3.0)) = 0.65

        [Header(Wave Shape)]
        _CoreWidth ("Core Width Ratio", Range(0.04, 0.7)) = 0.26
        _HaloFalloff ("Halo Falloff", Range(0.5, 4.0)) = 1.45
        _HeadSharpness ("Head Sharpness", Range(2.0, 40.0)) = 16.0
        _TailLength ("Trail Fade Length", Range(0.1, 1.0)) = 0.58
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+58"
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
                // x: arc parameter t [0 = outer child, 1 = inner parent]
                // y: cross UV [0..1]
                float2 uv         : TEXCOORD0;
                // x: segment local head position [-0.1..1.5]
                // y: segment fade alpha [0..1]
                // z: energy intensity weight (thicker/brighter closer to focal hub)
                float3 waveData   : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 waveData   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _WaveColor;
                float4 _CoreColor;
                float  _MasterBrightness;
                float  _NoBloomBoost;
                float  _CoreWidth;
                float  _HaloFalloff;
                float  _HeadSharpness;
                float  _TailLength;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                output.waveData = input.waveData;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float segAlpha = input.waveData.y;
                if (segAlpha <= 0.001) discard;

                float t = saturate(input.uv.x);
                float distFromCenter = abs(input.uv.y - 0.5) * 2.0;

                float headPos = input.waveData.x;
                float energyWeight = max(0.25, input.waveData.z);

                // Smooth fluid plasma pulse travelling from t=0 (child) toward t=1 (parent / focal node)
                float behind = headPos - t;
                float aheadMask = smoothstep(-0.14, 0.02, behind);
                float tailT = saturate(behind / max(0.05, _TailLength));
                float tailFade = (behind >= 0.0) ? pow(saturate(1.0 - tailT), 1.65) : 1.0;

                // Bright smooth rounded leading head without jagged noise
                float headDist = abs(t - headPos);
                float headGlow = exp(-headDist * headDist * _HeadSharpness);

                // Slight persistent afterglow along already-energized section while segment is fading
                float energizedWake = smoothstep(-0.04, 0.06, behind) * (1.0 - smoothstep(0.0, 1.35, behind)) * 0.42;

                float longitudinal = saturate(aheadMask * tailFade * 0.95 + headGlow * 1.15 + energizedWake);
                if (longitudinal <= 0.002) discard;

                // Smooth endpoint feathering so segments join seamlessly at emitter nodes
                float endFeather = smoothstep(0.0, 0.06, t) * smoothstep(1.0, 0.94, t);
                float endJoin = lerp(0.55, 1.0, endFeather);

                // Cross-sectional plasma profile (soft halo + hot core)
                float edgeMask = smoothstep(1.0, 0.12, distFromCenter);
                float halo = pow(saturate(1.0 - distFromCenter), _HaloFalloff) * edgeMask;

                float coreRadius = max(_CoreWidth, 0.01) * lerp(0.85, 1.30, headGlow);
                float coreDist = distFromCenter / coreRadius;
                float core = pow(saturate(1.0 - coreDist), 2.3);

                // Subtle harmonic shimmer along the plasma flow (fluid, never jagged)
                float fluidFlow = 0.92 + 0.08 * sin(t * 14.0 - headPos * 10.0);

                float3 baseRGB = input.color.rgb * _WaveColor.rgb;
                float3 coreRGB = lerp(baseRGB * 1.4, _CoreColor.rgb, 0.72);
                float effectiveCore = core * (1.45 + headGlow * 1.65 + _NoBloomBoost);

                float3 finalRGB = (baseRGB * halo * 1.05 + coreRGB * effectiveCore) * longitudinal * endJoin * energyWeight * fluidFlow * _MasterBrightness;
                float finalAlpha = saturate((halo * 0.85 + core * 0.95) * longitudinal * endJoin * segAlpha * input.color.a);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
