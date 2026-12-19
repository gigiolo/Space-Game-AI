Shader "SpaceGame/BlackHole/AccretionDisk"
{
    Properties
    {
        [Header(Accretion Disk Geometry)]
        _InnerRadius ("Inner Radius (ISCO)", Range(1.0, 5.0)) = 1.6
        _OuterRadius ("Outer Radius", Range(3.0, 25.0)) = 12.0

        [Header(Dynamics and Relativistic Doppler)]
        _RotationSpeed ("Keplerian Swirl Speed", Range(-5.0, 5.0)) = 1.3
        _DopplerStrength ("Doppler Beaming Factor", Range(0.0, 3.0)) = 1.4
        _TurbulenceScale ("Filament Density", Range(1.0, 20.0)) = 4.0
        _TurbulenceSpeed ("Plasma Pulse Speed", Range(0.0, 5.0)) = 1.2

        [Header(Color and Emission)]
        [HDR] _CoreColor ("Inner White-Hot HDR", Color) = (3.5, 3.0, 2.2, 1.0)
        [HDR] _MidColor ("Mid Golden Amber HDR", Color) = (2.4, 1.25, 0.25, 1.0)
        [HDR] _OuterColor ("Outer Incandescent Orange", Color) = (1.6, 0.45, 0.05, 1.0)
        _DustColor ("Dark Dust Striations", Color) = (0.05, 0.02, 0.01, 1.0)
        _EmissionBoost ("Emission Intensity", Range(0.1, 8.0)) = 2.5
        _AlphaMultiplier ("Overall Opacity Multiplier", Range(0.1, 3.0)) = 1.2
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
            Name "AccretionDiskPass"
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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _InnerRadius;
                float _OuterRadius;
                float _RotationSpeed;
                float _DopplerStrength;
                float _TurbulenceScale;
                float _TurbulenceSpeed;

                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float4 _DustColor;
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

                // Maschera di transizione morbida ai bordi interno ed esterno
                float radialEnvelope = smoothstep(0.0, 0.08, uRad) * smoothstep(1.0, 0.85, uRad);
                if (radialEnvelope <= 0.001)
                {
                    discard;
                }

                // Coordinate polari per scorrimento rotazionale
                float phi = atan2(input.positionOS.z, input.positionOS.x);

                // Velocità Kepleriana differenziale (legge gravitazionale r^(-1.5))
                float keplerSpeed = sqrt(_InnerRadius / max(0.01, pow(r, 3.0)));
                float phiRot = phi - keplerSpeed * _Time.y * _RotationSpeed * 3.0;

                // Striature procedurali del plasma
                float timePulse = _Time.y * _TurbulenceSpeed;
                float f1 = sin(phiRot * 6.0 + log(max(0.1, r)) * _TurbulenceScale * 3.0);
                float f2 = sin(phiRot * 15.0 - r * 12.0 + f1 * 1.5 + timePulse);
                float f3 = cos(phiRot * 31.0 + r * 18.0 - timePulse * 1.8);

                float turbulence = 0.55 + 0.28 * f1 + 0.12 * f2 + 0.05 * f3;
                turbulence = clamp(turbulence, 0.0, 1.8);

                // Effetto Doppler Relativistico
                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                // Direzione della tangente di orbita in World Space
                float3 localTangent = float3(-input.positionOS.z, 0.0, input.positionOS.x) / max(0.001, r);
                float3 worldTangent = TransformObjectToWorldDir(localTangent, false);

                float vOrb = sqrt(_InnerRadius / r) * 0.72;
                float beta = dot(worldTangent, viewDir) * vOrb * _DopplerStrength;
                beta = clamp(beta, -0.85, 0.85);

                float dopplerFactor = sqrt(1.0 - beta * beta) / max(0.01, 1.0 - beta);
                // Esponente calibrato per fedeltà cinematografica Interstellar (contrasto ~5:1)
                float beaming = pow(dopplerFactor, 1.2);

                // Gradiente termico
                float temp = saturate((1.0 - uRad) * 0.7 + (dopplerFactor - 0.6) * 0.35);
                half3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(temp * 1.5));
                col = lerp(col, _CoreColor.rgb, saturate((temp - 0.5) * 2.5));

                // Polvere cosmica fredda
                float dust = smoothstep(0.25, 0.6, sin(phiRot * 8.0 + r * 9.0) * 0.5 + 0.5);
                col = lerp(_DustColor.rgb, col, 0.35 + 0.65 * dust);

                half3 finalEmission = col * (radialEnvelope * turbulence * beaming * _EmissionBoost);
                float alpha = saturate(radialEnvelope * turbulence * _AlphaMultiplier);

                return half4(finalEmission, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
