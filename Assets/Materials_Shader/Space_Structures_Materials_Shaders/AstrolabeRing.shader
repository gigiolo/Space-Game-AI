Shader "Aetheris/AstrolabeRing"
{
    Properties
    {
        [Header(Ring Appearance)]
        _BaseMetalColor ("Inactive Metal Color", Color) = (0.09, 0.11, 0.15, 1.0)
        [HDR] _RingColor ("Active Theory Color", Color) = (0.0, 0.90, 1.0, 1.0)
        _IsActive ("Is Active (0/1)", Range(0.0, 1.0)) = 0.0
        _EmissionIntensity ("Active Emission Intensity", Range(0.0, 6.0)) = 1.65

        [Header(Animated Energy Flow)]
        _FlowSpeed ("Energy Sweep Speed", Range(0.0, 8.0)) = 1.8
        _FlowBandCount ("Energy Band Count", Range(1.0, 8.0)) = 2.0
        _FlowStrength ("Energy Sweep Boost", Range(0.0, 2.0)) = 0.65

        [Header(Rim Lighting)]
        _RimPower ("Fresnel Rim Power", Range(1.0, 8.0)) = 3.0
        _RimStrength ("Fresnel Rim Strength", Range(0.0, 1.5)) = 0.35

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
            "Queue" = "Geometry+5"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseMetalColor;
                half4 _RingColor;
                float _IsActive;
                float _EmissionIntensity;

                float _FlowSpeed;
                float _FlowBandCount;
                float _FlowStrength;

                float _RimPower;
                float _RimStrength;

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
                output.uv = input.uv;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                float ndv = saturate(dot(n, v));
                float rim = pow(1.0 - ndv, _RimPower) * _RimStrength;

                // Illuminazione semplice direzionale dallo spazio per dare volume alle facce smussate
                float fakeLight = saturate(dot(n, normalize(float3(0.45, 0.80, 0.35))) * 0.5 + 0.5);
                half3 inactiveCol = _BaseMetalColor.rgb * (0.65 + 0.55 * fakeLight) + half3(0.08, 0.14, 0.20) * rim;

                // Flusso luminoso lungo la circonferenza dell'anello attivo
                float wave = sin((input.uv.x * _FlowBandCount * 6.2831853) - (_Time.y * _FlowSpeed * 3.0));
                float sweep = pow(saturate(wave * 0.5 + 0.5), 3.0) * _FlowStrength;

                half3 activeCol = _RingColor.rgb * (_EmissionIntensity * (0.55 + 0.45 * fakeLight + sweep + rim * 0.6));

                half3 col = lerp(inactiveCol, activeCol, saturate(_IsActive)) * _PowerProgress;

                // Compatibilità costruzione stazione
                col = lerp(col, _HologramColor.rgb * 1.25, _HologramBlend);
                col += _FadeGlowColor.rgb * _FadeGlowIntensity;

                return half4(col, saturate(_FadeAlpha));
            }
            ENDHLSL
        }
    }
}
