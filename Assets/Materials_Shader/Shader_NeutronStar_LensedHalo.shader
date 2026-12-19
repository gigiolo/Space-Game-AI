Shader "SpaceGame/NeutronStar/LensedHalo"
{
    Properties
    {
        [Header(Gravitational Lensed Halo Geometry)]
        _InnerRadius ("Inner Halo Radius", Range(0.5, 4.0)) = 0.72
        _OuterRadius ("Outer Halo Radius", Range(1.5, 16.0)) = 4.6
        _ArchElevation ("Arch Height Factor", Range(0.2, 2.5)) = 0.92

        [Header(High Energy Blue Violet Palette)]
        [HDR] _CoreColor ("Inner Lensed White-Cyan (HDR)", Color) = (3.4, 4.4, 5.8, 1.0)
        [HDR] _MidColor ("Mid Electric Blue (HDR)", Color) = (0.95, 2.1, 4.8, 1.0)
        [HDR] _OuterColor ("Outer Violet-Indigo (HDR)", Color) = (0.85, 0.32, 2.5, 1.0)

        [Header(Dynamics and Relativistic Doppler)]
        _RotationSpeed ("Halo Swirl Speed", Range(-5.0, 5.0)) = 1.75
        _DopplerStrength ("Doppler Beaming Factor", Range(0.0, 2.5)) = 1.0
        _TurbulenceScale ("Filament Density", Range(1.0, 16.0)) = 4.2
        _EmissionBoost ("Emission Intensity", Range(0.0, 5.0)) = 1.05
        _AlphaMultiplier ("Opacity Multiplier", Range(0.0, 2.0)) = 0.65
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+14"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NeutronStarLensedHaloPass"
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float inclFade    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _InnerRadius;
                float _OuterRadius;
                float _ArchElevation;

                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;

                float _RotationSpeed;
                float _DopplerStrength;
                float _TurbulenceScale;
                float _EmissionBoost;
                float _AlphaMultiplier;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                // Billboarding cilindrico attorno all'asse Y locale di rotazione della stella:
                // garantisce che gli archi lensed restino allineati alla vista da qualsiasi orbita a 360°!
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 upRawWS = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false);
                float upLen = length(upRawWS);
                float3 upAxisWS = (upLen > 1e-4) ? (upRawWS / upLen) : float3(0.0, 1.0, 0.0);
                float3 toCamWS = GetCameraPositionWS() - centerWS;
                float distCam = length(toCamWS);
                toCamWS = (distCam > 1e-4) ? (toCamWS / distCam) : float3(0.0, 0.0, 1.0);

                // Proiezione della direzione camera sul piano equatoriale per ruotare l'arco verso la camera
                float3 camHorizWS = toCamWS - upAxisWS * dot(toCamWS, upAxisWS);
                float horizLen = length(camHorizWS);
                if (horizLen < 1e-4)
                {
                    float3 fwdRaw = TransformObjectToWorldDir(float3(0.0, 0.0, 1.0), false);
                    float fwdLen = length(fwdRaw);
                    camHorizWS = (fwdLen > 1e-4) ? (fwdRaw / fwdLen) : float3(0.0, 0.0, 1.0);
                }
                else
                {
                    camHorizWS /= horizLen;
                }

                float3 rightRawWS = cross(upAxisWS, camHorizWS);
                float rightLen = length(rightRawWS);
                float3 rightWS = (rightLen > 1e-4) ? (rightRawWS / rightLen) : float3(1.0, 0.0, 0.0);
                float inclination = abs(dot(toCamWS, upAxisWS)); // 0 = equatoriale, 1 = polare
                float polarFactor = sqrt(max(0.01, 1.0 - inclination * inclination));

                // Scala uniforme del genitore (approssimata dalle lunghezze delle basi della matrice M)
                float sx = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float sy = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                float sz = length(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22));

                float3 localPos = input.positionOS.xyz;
                float archY = localPos.y * polarFactor * _ArchElevation;
                float3 worldPos = centerWS
                    + rightWS * (localPos.x * sx)
                    + upAxisWS * (archY * sy)
                    + camHorizWS * (localPos.z * sz);

                output.positionCS = TransformWorldToHClip(worldPos);
                output.positionWS = worldPos;
                output.uv = input.uv;
                // Dissolvenza quando si guarda la stella dai poli (calcolata per vertice anziche' per pixel)
                output.inclFade = 1.0 - smoothstep(0.45, 0.95, inclination);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float uRad = saturate(input.uv.y);
                float r = lerp(_InnerRadius, _OuterRadius, uRad);

                // Inviluppo morbido sia radialmente sia agli estremi orizzontali dove l'arco si fonde col disco
                float radEnv = smoothstep(0.0, 0.14, uRad) * (1.0 - smoothstep(0.72, 1.0, uRad));
                float archEndFade = smoothstep(0.0, 0.12, input.uv.x) * (1.0 - smoothstep(0.88, 1.0, input.uv.x));
                float envelope = radEnv * archEndFade;
                if (envelope <= 0.001)
                {
                    discard;
                }

                float inclFade = input.inclFade;

                float phi = lerp(-1.5707963, 1.5707963, saturate(input.uv.x));
                float keplerSpeed = sqrt(max(0.05, _InnerRadius) / max(0.08, pow(r, 3.0)));
                float phiRot = phi - keplerSpeed * _Time.y * _RotationSpeed * 2.2;

                float f1 = sin(phiRot * 5.0 + log(max(0.1, r)) * _TurbulenceScale * 3.0);
                float f2 = sin(phiRot * 13.0 - r * 8.0 + f1 * 1.4 + _Time.y * 1.2);
                float turbulence = clamp(0.58 + 0.28 * f1 + 0.14 * f2, 0.05, 1.65);

                // Sfumatura Doppler laterale coerente con la rotazione orizzontale del disco
                float sideBias = sin(phi) * _DopplerStrength;
                float beta = clamp(sideBias * 0.42, -0.75, 0.75);
                float doppler = sqrt(max(1e-4, 1.0 - beta * beta)) / max(0.05, 1.0 - beta);
                float beaming = pow(max(1e-4, doppler), 1.0);

                float temp = saturate((1.0 - uRad) * 0.75 + (doppler - 0.7) * 0.25);
                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(temp * 1.5));
                col = lerp(col, _CoreColor.rgb, saturate((temp - 0.55) * 2.5));

                float3 finalEmission = col * (envelope * inclFade * turbulence * beaming * _EmissionBoost);
                finalEmission = clamp(finalEmission, float3(0.0, 0.0, 0.0), float3(8.0, 8.0, 8.0));
                float alpha = saturate(envelope * inclFade * turbulence * _AlphaMultiplier);

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                finalEmission.r = (finalEmission.r >= 0.0 && finalEmission.r <= 8.0) ? finalEmission.r : ((finalEmission.r > 8.0) ? 8.0 : 0.0);
                finalEmission.g = (finalEmission.g >= 0.0 && finalEmission.g <= 8.0) ? finalEmission.g : ((finalEmission.g > 8.0) ? 8.0 : 0.0);
                finalEmission.b = (finalEmission.b >= 0.0 && finalEmission.b <= 8.0) ? finalEmission.b : ((finalEmission.b > 8.0) ? 8.0 : 0.0);
                alpha = (alpha >= 0.0 && alpha <= 1.0) ? alpha : 0.0;

                return half4((half3)finalEmission, (half)alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
