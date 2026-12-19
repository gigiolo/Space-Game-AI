Shader "Aetheris/AstrolabeOuterShell"
{
    Properties
    {
        [Header(Thin Glass Fresnel Shell)]
        [HDR] _RimColor ("Outer Fresnel Rim Color", Color) = (0.45, 1.35, 1.85, 1.0)
        [HDR] _InnerGlowColor ("Inward Ring Illumination", Color) = (0.12, 0.72, 1.15, 1.0)
        _RimPower ("Fresnel Power", Range(1.2, 8.0)) = 2.6
        _RimAlpha ("Rim Max Alpha", Range(0.05, 0.95)) = 0.65
        _CenterAlpha ("Center Glass Alpha", Range(0.0, 0.20)) = 0.03
        _InnerGlowStrength ("Inward Glow Strength", Range(0.0, 2.0)) = 0.75

        [Header(Subtle Scan Meridian)]
        _ScanSpeed ("Subtle Shimmer Speed", Range(0.0, 4.0)) = 0.8
        _ScanStrength ("Shimmer Strength", Range(0.0, 0.4)) = 0.12

        [Header(Station Construction Compatibility)]
        _PowerProgress ("Power Progress", Range(0.0, 1.0)) = 1.0
        _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        _FadeGlowIntensity ("Fade Glow Intensity", Float) = 0.0
        [HDR] _FadeGlowColor ("Fade Glow Color", Color) = (0.0, 0.85, 1.0, 1.0)
        _HologramBlend ("Construction Holo Blend", Range(0.0, 1.0)) = 0.0
        [HDR] _HologramColor ("Construction Holo Color", Color) = (0.0, 0.85, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // Pass 1: Parete interna (Cull Front) per il leggero bagliore rivolto verso l'interno verso gli anelli
        Pass
        {
            Name "InnerGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _InnerGlowColor;
                float _RimPower;
                float _RimAlpha;
                float _CenterAlpha;
                float _InnerGlowStrength;
                float _ScanSpeed;
                float _ScanStrength;
                float _PowerProgress;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                half4 _FadeGlowColor;
                float _HologramBlend;
                half4 _HologramColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Normale invertita (Cull Front): illumina leggermente la concavità interna vicino ai bordi
                float3 n = -normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                float fresnel = pow(1.0 - saturate(dot(n, v)), _RimPower * 0.75);

                float alpha = fresnel * _InnerGlowStrength * 0.25 * _PowerProgress * _FadeAlpha;
                half3 col = lerp(_InnerGlowColor.rgb, _HologramColor.rgb, _HologramBlend);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }

        // Pass 2: Guscio esterno di vetro sottile Fresnel (Cull Back)
        Pass
        {
            Name "OuterFresnel"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _InnerGlowColor;
                float _RimPower;
                float _RimAlpha;
                float _CenterAlpha;
                float _InnerGlowStrength;
                float _ScanSpeed;
                float _ScanStrength;
                float _PowerProgress;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                half4 _FadeGlowColor;
                float _HologramBlend;
                half4 _HologramColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.posOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                float ndv = saturate(dot(n, v));
                float fresnel = pow(1.0 - ndv, _RimPower);

                float shimmer = 1.0 + sin(input.posOS.y * 18.0 - _Time.y * _ScanSpeed * 3.0) * _ScanStrength;

                half3 col = lerp(_InnerGlowColor.rgb, _RimColor.rgb, fresnel) * shimmer;
                col = lerp(col, _HologramColor.rgb * 1.4, _HologramBlend);
                col += _FadeGlowColor.rgb * _FadeGlowIntensity;

                float alpha = lerp(_CenterAlpha, _RimAlpha, fresnel) * _PowerProgress * _FadeAlpha;
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
