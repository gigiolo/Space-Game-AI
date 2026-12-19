Shader "SpaceGame/NeutronStar/AccretionDisk"
{
    Properties
    {
        [Header(Alfven Truncated Accretion Disk Geometry)]
        _InnerRadius ("Inner Truncation Radius (Alfven)", Range(0.5, 4.0)) = 0.92
        _OuterRadius ("Outer Disk Radius", Range(1.5, 18.0)) = 5.4

        [Header(High Energy Blue Violet Palette)]
        [HDR] _CoreColor ("Inner X-Ray Rim (HDR White-Cyan)", Color) = (4.2, 5.0, 6.2, 1.0)
        [HDR] _MidColor ("Mid Superheated Plasma (Electric Blue)", Color) = (1.1, 2.3, 5.2, 1.0)
        [HDR] _OuterColor ("Outer Accretion Band (Violet-Indigo)", Color) = (0.95, 0.35, 2.8, 1.0)
        _DustColor ("Dark Ionized Filaments", Color) = (0.03, 0.04, 0.12, 1.0)

        [Header(Keplerian Swirl and Doppler Beaming)]
        _RotationSpeed ("Keplerian Rotation Speed", Range(-5.0, 5.0)) = 1.85
        _DopplerStrength ("Relativistic Doppler Factor", Range(0.0, 2.5)) = 1.15
        _TurbulenceScale ("Spiral Filament Density", Range(1.0, 16.0)) = 4.6
        _TurbulenceSpeed ("Plasma Wave Speed", Range(0.0, 5.0)) = 1.55
        _MagneticSweepPhase ("Magnetic Sweep Phase (Radians)", Float) = 0.0
        _MagneticSweepModulation ("Inner Rim Magnetic Sweep Boost", Range(0.0, 1.5)) = 0.55

        [Header(Emission and Opacity)]
        _EmissionBoost ("Global Emission Boost", Range(0.0, 6.0)) = 1.95
        _AlphaMultiplier ("Opacity Multiplier", Range(0.0, 2.5)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NeutronStarAccretionDiskPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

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
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _InnerRadius;
                float _OuterRadius;

                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float4 _DustColor;

                float _RotationSpeed;
                float _DopplerStrength;
                float _TurbulenceScale;
                float _TurbulenceSpeed;
                float _MagneticSweepPhase;
                float _MagneticSweepModulation;

                float _EmissionBoost;
                float _AlphaMultiplier;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float r = length(input.positionOS.xz);
                float radSpan = max(0.01, _OuterRadius - _InnerRadius);
                float uRad = saturate((r - _InnerRadius) / radSpan);

                // Inviluppo radiale: bordo interno netto-morbido di troncamento magnetico (Alfvén) ed esterno sfumato
                float innerFade = smoothstep(0.0, 0.09, uRad);
                float outerFade = 1.0 - smoothstep(0.72, 1.0, uRad);
                float radialEnvelope = innerFade * outerFade;
                if (radialEnvelope <= 0.001)
                {
                    discard;
                }

                float phi = atan2(input.positionOS.z, input.positionOS.x);

                // Rotazione differenziale Kepleriana r^(-1.5)
                float safeR = max(0.08, r);
                float keplerSpeed = sqrt(max(0.05, _InnerRadius) / pow(safeR, 3.0));
                float phiRot = phi - keplerSpeed * _Time.y * _RotationSpeed * 2.4;

                // Bande spirali multiple ad alta energia
                float tPulse = _Time.y * _TurbulenceSpeed;
                float logR = log(max(0.1, safeR));
                float f1 = sin(phiRot * 5.0 + logR * _TurbulenceScale * 3.2);
                float f2 = sin(phiRot * 13.0 - safeR * 7.5 + f1 * 1.45 + tPulse);
                float f3 = cos(phiRot * 27.0 + safeR * 14.0 - tPulse * 1.6);
                float turbulence = clamp(0.56 + 0.27 * f1 + 0.12 * f2 + 0.06 * f3, 0.05, 1.75);

                // Interazione del campo magnetico rotante sul bordo interno del disco (onde bipolari m=2)
                float innerRimMask = exp(-uRad * 7.5);
                float magSweep = pow(max(1e-4, 0.5 + 0.5 * cos(2.0 * (phi - _MagneticSweepPhase))), 3.0);
                float magBoost = 1.0 + innerRimMask * magSweep * _MagneticSweepModulation;

                // Doppler Beaming relativistico
                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float camDist = length(toCam);
                float3 viewDir = (camDist > 1e-4) ? (toCam / camDist) : float3(0.0, 0.0, 1.0);

                float3 localTangent = float3(-input.positionOS.z, 0.0, input.positionOS.x) / max(0.001, r);
                float3 worldTangent = TransformObjectToWorldDir(localTangent, true);

                float vOrb = sqrt(max(0.05, _InnerRadius) / safeR) * 0.58;
                float beta = clamp(dot(worldTangent, viewDir) * vOrb * _DopplerStrength, -0.78, 0.78);
                float doppler = sqrt(max(1e-4, 1.0 - beta * beta)) / max(0.05, 1.0 - beta);
                float beaming = pow(max(1e-4, doppler), 1.15);

                // Gradiente termico: X-ray bianco-ciano interno -> blu elettrico -> violetto esterno
                float temp = saturate((1.0 - uRad) * 0.78 + (doppler - 0.65) * 0.30 + innerRimMask * 0.22 * magSweep);
                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(temp * 1.45));
                col = lerp(col, _CoreColor.rgb, saturate((temp - 0.52) * 2.4));

                // Filamenti ionizzati scuri tra i bracci spirali
                float streak = smoothstep(0.20, 0.65, sin(phiRot * 7.0 + safeR * 5.2) * 0.5 + 0.5);
                col = lerp(_DustColor.rgb, col, 0.38 + 0.62 * streak);

                float3 finalEmission = col * (radialEnvelope * turbulence * beaming * magBoost * _EmissionBoost);
                finalEmission = clamp(finalEmission, float3(0.0, 0.0, 0.0), float3(10.0, 10.0, 10.0));
                float alpha = saturate(radialEnvelope * turbulence * _AlphaMultiplier);

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                finalEmission.r = (finalEmission.r >= 0.0 && finalEmission.r <= 10.0) ? finalEmission.r : ((finalEmission.r > 10.0) ? 10.0 : 0.0);
                finalEmission.g = (finalEmission.g >= 0.0 && finalEmission.g <= 10.0) ? finalEmission.g : ((finalEmission.g > 10.0) ? 10.0 : 0.0);
                finalEmission.b = (finalEmission.b >= 0.0 && finalEmission.b <= 10.0) ? finalEmission.b : ((finalEmission.b > 10.0) ? 10.0 : 0.0);
                alpha = (alpha >= 0.0 && alpha <= 1.0) ? alpha : 0.0;

                return half4((half3)finalEmission, (half)alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
