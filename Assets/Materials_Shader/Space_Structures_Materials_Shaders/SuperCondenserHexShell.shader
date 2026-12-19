Shader "Aetheris/SuperCondenserHexShell"
{
    Properties
    {
        [Header(Holographic Orange Palette)]
        [HDR] _HoloColor ("Holographic Orange Face", Color) = (1.0, 0.40, 0.04, 1.0)
        [HDR] _EdgeColor ("Shared Edge HDR Color", Color) = (2.85, 0.98, 0.14, 1.0)
        [HDR] _RimColor ("Fresnel Silhouette Color", Color) = (1.85, 0.60, 0.08, 1.0)

        [Header(Shared Geodesic Borders)]
        _EdgeWidth ("Shared Edge Width (Object Units)", Range(0.001, 0.025)) = 0.0042
        _EdgeSoftness ("Edge AA Softness", Range(0.5, 2.5)) = 1.2
        _EdgeAlpha ("Shared Edge Alpha", Range(0.1, 1.0)) = 0.92

        [Header(Semitransparent Hologram Shell)]
        _FaceAlpha ("Base Face Alpha", Range(0.0, 0.6)) = 0.12
        _FresnelAlpha ("Fresnel Face Alpha", Range(0.0, 0.8)) = 0.28
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 2.6
        _BackFaceDim ("Back Hemisphere Visibility", Range(0.0, 1.0)) = 0.42

        [Header(Holographic Motion and Pulse)]
        _ScanlineFreq ("Scanline Frequency", Range(0.0, 120.0)) = 42.0
        _ScanlineSpeed ("Scanline Speed", Range(0.0, 10.0)) = 2.4
        _ScanlineStrength ("Scanline Strength", Range(0.0, 0.6)) = 0.22
        _PulseSpeed ("Holographic Pulse Speed", Range(0.0, 10.0)) = 1.8
        _PulseAmp ("Cell Shimmer Amplitude", Range(0.0, 0.5)) = 0.14
        _HoloIntensity ("Master Holo Intensity", Range(0.2, 4.0)) = 1.0
        _PentagonAccent ("Pentagon Subtle Accent", Range(0.0, 0.6)) = 0.12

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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0; // x = radial [0..1], y = apothem unit
            float4 cellInfo   : TEXCOORD1; // xyz = cellCenterDir, w = cellHash
            float2 cellMeta   : TEXCOORD2; // x = isPentagon, y = cellHash
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv         : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
            float3 viewDirWS  : TEXCOORD2;
            float3 positionOS : TEXCOORD3;
            float2 cellMeta   : TEXCOORD4;
        };

        CBUFFER_START(UnityPerMaterial)
            float4 _HoloColor;
            float4 _EdgeColor;
            float4 _RimColor;
            float _EdgeWidth;
            float _EdgeSoftness;
            float _EdgeAlpha;
            float _FaceAlpha;
            float _FresnelAlpha;
            float _FresnelPower;
            float _BackFaceDim;
            float _ScanlineFreq;
            float _ScanlineSpeed;
            float _ScanlineStrength;
            float _PulseSpeed;
            float _PulseAmp;
            float _HoloIntensity;
            float _PentagonAccent;
            float _PowerProgress;
            float _FadeAlpha;
            float _FadeGlowIntensity;
            float4 _FadeGlowColor;
            float _HologramBlend;
            float4 _HologramColor;
        CBUFFER_END

        Varyings VertHexShell(Attributes input)
        {
            Varyings output;
            VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, float4(1, 0, 0, 1));

            output.positionCS = posInputs.positionCS;
            output.uv = input.uv;
            output.normalWS = normInputs.normalWS;
            output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
            output.positionOS = input.positionOS.xyz;
            output.cellMeta = input.cellMeta;
            return output;
        }

        half4 EvaluateHexShell(Varyings input, float passWeight)
        {
            if (_FadeAlpha <= 0.001)
            {
                discard;
            }

            float3 normalWS = SafeNormalize(input.normalWS);
            float3 viewDirWS = SafeNormalize(input.viewDirWS);
            float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
            float fresnel = pow(1.0 - ndotv, _FresnelPower);

            // Distanza perpendicolare esatta dal bordo condiviso di esagoni e pentagoni
            float edgeDist = (1.0 - input.uv.x) * input.uv.y;
            float aa = max(0.00035, fwidth(edgeDist) * _EdgeSoftness);
            float effWidth = max(_EdgeWidth, aa * 0.65);
            float coverage = saturate(_EdgeWidth / effWidth);
            float edgeMask = (1.0 - smoothstep(effWidth - aa, effWidth + aa, edgeDist)) * coverage;

            // Scanline sottile + leggera pulsazione olografica per cella
            float scanWave = 0.5 + 0.5 * sin(input.positionOS.y * _ScanlineFreq - _Time.y * _ScanlineSpeed);
            float scanFactor = lerp(1.0, 0.74 + 0.26 * scanWave, _ScanlineStrength);

            float cellHash = input.cellMeta.y;
            float isPentagon = input.cellMeta.x;
            float cellPulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed + cellHash * 6.2831853);
            float cellMod = 1.0 + (cellPulse - 0.5) * 2.0 * _PulseAmp + isPentagon * _PentagonAccent;

            float3 faceRgb = lerp(_HoloColor.rgb, _RimColor.rgb, fresnel * 0.75) * scanFactor * cellMod * _HoloIntensity;
            float faceAlpha = saturate((_FaceAlpha + fresnel * _FresnelAlpha) * scanFactor * lerp(0.88, 1.12, cellPulse));

            float3 edgeRgb = _EdgeColor.rgb * _HoloIntensity;
            float edgeAlpha = _EdgeAlpha;

            float3 finalRgb = lerp(faceRgb, edgeRgb, edgeMask);
            float finalAlpha = lerp(faceAlpha, edgeAlpha, edgeMask) * passWeight;

            // Supporto transizione cantiere (StationConstructionVisualController)
            if (_HologramBlend > 0.001)
            {
                float b = saturate(_HologramBlend);
                float3 buildColor = lerp(_HologramColor.rgb * 1.4, _EdgeColor.rgb, 0.25);
                finalRgb = lerp(finalRgb, buildColor * (0.55 + 0.75 * edgeMask + 0.45 * fresnel), b * 0.82);
                finalAlpha *= lerp(1.0, 0.65, b);
            }

            if (_FadeGlowIntensity > 0.001 && _FadeAlpha > 0.001 && _FadeAlpha < 0.999)
            {
                float pulse = sin(_FadeAlpha * 3.14159265);
                finalRgb += _FadeGlowColor.rgb * (_FadeGlowIntensity * pulse);
            }

            finalAlpha = saturate(finalAlpha * saturate(_FadeAlpha));
            return half4(finalRgb, finalAlpha);
        }
        ENDHLSL

        Pass
        {
            Name "HexShellBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex VertHexShell
            #pragma fragment FragBack

            half4 FragBack(Varyings input) : SV_Target
            {
                return EvaluateHexShell(input, _BackFaceDim);
            }
            ENDHLSL
        }

        Pass
        {
            Name "HexShellFront"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex VertHexShell
            #pragma fragment FragFront

            half4 FragFront(Varyings input) : SV_Target
            {
                return EvaluateHexShell(input, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
