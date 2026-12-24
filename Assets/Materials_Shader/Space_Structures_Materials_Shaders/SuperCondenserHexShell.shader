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
        _FaceAlpha ("Base Face Alpha", Range(0.0, 0.6)) = 0.05
        _FresnelAlpha ("Fresnel Face Alpha", Range(0.0, 0.8)) = 0.24
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 2.6
        _BackFaceDim ("Back Hemisphere Visibility", Range(0.0, 1.0)) = 0.42

        [Header(Dynamic Facet and Core Bounce Lighting)]
        _FacetLightStrength ("Per-Cell Facet Shading", Range(0.0, 1.0)) = 0.45
        _FacetSpecStrength ("Per-Cell Specular Glint", Range(0.0, 1.5)) = 0.55
        _FacetSpecPower ("Facet Specular Sharpness", Range(8.0, 96.0)) = 28.0
        [HDR] _CoreBounceColor ("Core Inner Bounce Color (Script)", Color) = (0.25, 0.85, 1.0, 1.0)
        _CoreBounceStrength ("Core Inner Bounce Strength", Range(0.0, 1.5)) = 0.34
        _InnerBounceStrength ("Back Hemisphere Inner Glow", Range(0.0, 1.5)) = 0.42
        _PlanetDirection ("Planet Direction (World)", Vector) = (0, -1, 0, 0)
        _PlanetBounceIntensity ("Planetshine Intensity", Range(0.0, 1.0)) = 0.26

        [Header(Holographic Motion and Pulse)]
        _ScanlineFreq ("Scanline Frequency", Range(0.0, 120.0)) = 42.0
        _ScanlineSpeed ("Scanline Speed", Range(0.0, 10.0)) = 2.4
        _ScanlineStrength ("Scanline Strength", Range(0.0, 0.6)) = 0.22
        _PulseSpeed ("Holographic Pulse Speed", Range(0.0, 10.0)) = 1.8
        _PulseAmp ("Cell Shimmer Amplitude", Range(0.0, 0.5)) = 0.14
        _HoloIntensity ("Master Holo Intensity", Range(0.2, 4.0)) = 1.0
        _PentagonAccent ("Pentagon Subtle Accent", Range(0.0, 0.6)) = 0.12
        _FlowWavePhase ("Upward Flow Wave Phase (Script)", Float) = 0.0
        _AbsorptionPulse ("Absorption Pulse (Script)", Range(0.0, 1.5)) = 0.0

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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
            float4 positionCS   : SV_POSITION;
            float2 uv           : TEXCOORD0;
            float3 normalWS     : TEXCOORD1;
            float3 viewDirWS    : TEXCOORD2;
            float3 positionOS   : TEXCOORD3;
            float2 cellMeta     : TEXCOORD4;
            float3 cellNormalWS : TEXCOORD5;
            float3 dirOS        : TEXCOORD6;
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
            float _FacetLightStrength;
            float _FacetSpecStrength;
            float _FacetSpecPower;
            float4 _CoreBounceColor;
            float _CoreBounceStrength;
            float _InnerBounceStrength;
            float4 _PlanetDirection;
            float _PlanetBounceIntensity;
            float _ScanlineFreq;
            float _ScanlineSpeed;
            float _ScanlineStrength;
            float _PulseSpeed;
            float _PulseAmp;
            float _HoloIntensity;
            float _PentagonAccent;
            float _FlowWavePhase;
            float _AbsorptionPulse;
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
            output.cellNormalWS = TransformObjectToWorldNormal(SafeNormalize(input.cellInfo.xyz));
            output.dirOS = SafeNormalize(input.positionOS.xyz);
            return output;
        }

        half4 EvaluateHexShell(Varyings input, float passWeight, float isBackPass)
        {
            if (_FadeAlpha <= 0.001)
            {
                discard;
            }

            float3 normalWS = SafeNormalize(input.normalWS);
            float3 cellNormalWS = SafeNormalize(input.cellNormalWS);
            float3 viewDirWS = SafeNormalize(input.viewDirWS);
            float3 dirOS = SafeNormalize(input.dirOS);

            // Normale orientata rispetto al lato visibile (front/back)
            float faceSign = isBackPass > 0.5 ? -1.0 : 1.0;
            float3 litNormal = SafeNormalize(lerp(normalWS, cellNormalWS, _FacetLightStrength)) * faceSign;
            float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
            float fresnel = pow(1.0 - ndotv, _FresnelPower);

            // Illuminazione direzionale per-cella (ogni esagono/pentagono cattura luce ruotando)
            Light mainLight = GetMainLight();
            float3 lightDir = SafeNormalize(mainLight.direction);
            float cellNdotL = saturate(dot(cellNormalWS * faceSign, lightDir));
            float smoothNdotL = saturate(dot(litNormal, lightDir));
            float wrapLight = saturate(lerp(0.45, 1.18, smoothNdotL * 0.72 + cellNdotL * 0.28));

            float3 halfDir = SafeNormalize(lightDir + viewDirWS);
            float cellSpec = pow(saturate(dot(cellNormalWS * faceSign, halfDir)), _FacetSpecPower)
                           * (0.25 + 0.75 * cellNdotL) * _FacetSpecStrength * (1.0 - isBackPass * 0.65);

            // Planetshine sottile dal basso
            float3 planetDir = SafeNormalize(_PlanetDirection.xyz);
            if (dot(planetDir, planetDir) < 0.1)
            {
                planetDir = float3(0.0, -1.0, 0.0);
            }
            float planetDot = saturate(dot(litNormal, planetDir) * 0.5 + 0.5);
            float planetLift = 1.0 + planetDot * _PlanetBounceIntensity;

            // Distanza perpendicolare esatta dal bordo condiviso di esagoni e pentagoni
            float edgeDist = (1.0 - input.uv.x) * input.uv.y;
            float aa = max(0.00035, fwidth(edgeDist) * _EdgeSoftness);
            float effWidth = max(_EdgeWidth, aa * 0.65);
            float coverage = saturate(_EdgeWidth / effWidth);
            float edgeMask = (1.0 - smoothstep(effWidth - aa, effWidth + aa, edgeDist)) * coverage;

            // Scanline sottile + leggera pulsazione olografica per cella + onda ascendente dal Polo Sud
            float scanWave = 0.5 + 0.5 * sin(input.positionOS.y * _ScanlineFreq - _Time.y * _ScanlineSpeed);
            float scanFactor = lerp(1.0, 0.74 + 0.26 * scanWave, _ScanlineStrength);

            float cellHash = input.cellMeta.y;
            float isPentagon = input.cellMeta.x;
            float cellPulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed + cellHash * 6.2831853);
            float cellMod = 1.0 + (cellPulse - 0.5) * 2.0 * _PulseAmp + isPentagon * _PentagonAccent;

            float upwardWave = pow(saturate(0.5 + 0.5 * sin(dirOS.y * 5.6 - _FlowWavePhase + cellHash * 0.9)), 5.0);
            float southIntake = pow(saturate(-dirOS.y * 0.65 + 0.35), 2.0) * _AbsorptionPulse;
            float energyWaveBoost = upwardWave * (0.18 + _AbsorptionPulse * 0.45) + southIntake * 0.35;

            // Riflesso interno del nucleo (le facce interne e il perimetro raccolgono il colore termico del nucleo)
            float coreFacing = isBackPass > 0.5
                ? saturate(0.55 + fresnel * _InnerBounceStrength)
                : saturate(fresnel * 0.75 + 0.20 * (1.0 - input.uv.x));
            float3 coreBounce = _CoreBounceColor.rgb * (_CoreBounceStrength * (coreFacing + energyWaveBoost * 0.65));

            float3 faceRgb = lerp(_HoloColor.rgb, _RimColor.rgb, fresnel * 0.75) * scanFactor * cellMod * wrapLight * planetLift * _HoloIntensity;
            faceRgb += coreBounce * (0.35 + 0.65 * fresnel);
            faceRgb += lerp(mainLight.color, _EdgeColor.rgb, 0.45) * cellSpec;

            float faceAlpha = saturate((_FaceAlpha + fresnel * _FresnelAlpha + cellSpec * 0.28 + energyWaveBoost * 0.14) * scanFactor * lerp(0.88, 1.12, cellPulse));

            float3 edgeRgb = _EdgeColor.rgb * lerp(0.72, 1.18, wrapLight) * (1.0 + energyWaveBoost * 0.55) * _HoloIntensity
                           + coreBounce * 0.48
                           + lerp(mainLight.color, _EdgeColor.rgb, 0.55) * (cellSpec * 0.65);
            float edgeAlpha = saturate(_EdgeAlpha * lerp(0.82, 1.0, wrapLight + fresnel * 0.35));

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
                return EvaluateHexShell(input, _BackFaceDim, 1.0);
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
                return EvaluateHexShell(input, 1.0, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
