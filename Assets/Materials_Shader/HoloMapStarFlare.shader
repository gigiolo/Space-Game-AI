Shader "Aetheris/HoloMapStarFlare"
{
    Properties
    {
        [HDR]_Color ("Star Color", Color) = (1.0, 0.65, 0.25, 1.0)
        _CoreColor ("Core Color", Color) = (1.0, 0.98, 0.94, 1.0)
        _Intensity ("Glow Intensity", Range(0.2, 6.0)) = 2.0
        _CoreSize ("Core Radius", Range(0.02, 0.4)) = 0.085
        _HaloFalloff ("Halo Falloff", Range(1.5, 12.0)) = 4.6
        _HaloStrength ("Halo Strength", Range(0.0, 2.0)) = 0.55
        _SpikeThickness ("Cross Thickness", Range(8.0, 120.0)) = 44.0
        _SpikeReach ("Cross Length Falloff", Range(1.5, 10.0)) = 3.2
        _SpikeStrength ("Cross Strength", Range(0.0, 3.0)) = 1.35
        _CrossRotation ("Cross Rotation (Rad)", Range(-3.1416, 3.1416)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+6"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "PreviewType"="Plane"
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
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _Intensity;
                float _CoreSize;
                float _HaloFalloff;
                float _HaloStrength;
                float _SpikeThickness;
                float _SpikeReach;
                float _SpikeStrength;
                float _CrossRotation;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                half4 vCol = (dot(IN.color, half4(1, 1, 1, 1)) < 0.001h) ? half4(1, 1, 1, 1) : IN.color;
                OUT.color = vCol;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 p = (IN.uv - 0.5) * 2.0;
                float r = length(p);

                // Rotazione opzionale della croce a 4 punte
                float s = sin(_CrossRotation);
                float c = cos(_CrossRotation);
                float2 rp = float2(p.x * c - p.y * s, p.x * s + p.y * c);

                // Dissolvenza morbida ai bordi del quad per evitare tagli netti
                float edgeMask = smoothstep(1.0, 0.70, r);

                // 1. Nucleo puntiforme luminoso
                float coreDiv = max(0.0005, _CoreSize * _CoreSize);
                float core = exp(-(r * r) / coreDiv);

                // 2. Alone radiale morbido
                float halo = exp(-r * _HaloFalloff) * _HaloStrength;

                // 3. Croce di bagliore a 4 punte (orizzontale + verticale)
                float spikeH = exp(-abs(rp.y) * _SpikeThickness) * exp(-abs(rp.x) * _SpikeReach);
                float spikeV = exp(-abs(rp.x) * _SpikeThickness) * exp(-abs(rp.y) * _SpikeReach);
                float crossGlow = (spikeH + spikeV) * _SpikeStrength;

                // Combina i contributi mantenendo il nucleo bianco-caldo al centro
                half3 starCol = _Color.rgb;
                half3 coreTint = lerp(starCol, _CoreColor.rgb, saturate(core * 1.15));
                float totalEnergy = (core * 1.65 + halo + crossGlow) * edgeMask * _Intensity;

                half3 finalRgb = coreTint * totalEnergy * IN.color.rgb;
                half finalAlpha = saturate(totalEnergy * _Color.a * IN.color.a);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback "Aetheris/HologramAdditive"
}
