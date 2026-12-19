Shader "SpaceGame/BlackHole/LensedHalo"
{
    Properties
    {
        [Header(Lensed Halo Geometry)]
        _InnerRadius ("Inner Halo Radius", Range(1.0, 5.0)) = 1.4
        _OuterRadius ("Outer Halo Radius", Range(2.5, 25.0)) = 11.4
        _HaloArchCurve ("Arch Elevation Factor", Range(0.2, 3.0)) = 1.15

        [Header(Dynamics and Relativistic Doppler)]
        _RotationSpeed ("Halo Swirl Speed", Range(-5.0, 5.0)) = 1.3
        _DopplerStrength ("Doppler Beaming Factor", Range(0.0, 3.0)) = 1.35
        _TurbulenceScale ("Filament Density", Range(1.0, 20.0)) = 3.5

        [Header(Color and Emission)]
        [HDR] _CoreColor ("Inner White-Hot HDR", Color) = (3.5, 3.0, 2.2, 1.0)
        [HDR] _MidColor ("Mid Golden Amber HDR", Color) = (2.2, 1.15, 0.25, 1.0)
        [HDR] _OuterColor ("Outer Incandescent Orange", Color) = (1.5, 0.42, 0.05, 1.0)
        _DustColor ("Dark Dust Striations", Color) = (0.05, 0.02, 0.01, 1.0)
        _EmissionBoost ("Emission Intensity", Range(0.1, 8.0)) = 2.2
        _AlphaMultiplier ("Overall Opacity Multiplier", Range(0.1, 3.0)) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LensedHaloPass"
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
                float _HaloArchCurve;
                float _RotationSpeed;
                float _DopplerStrength;
                float _TurbulenceScale;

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

                // Dinamica di curvatura della lente di Einstein:
                // Quando la camera si sposta verticalmente rispetto al buco nero,
                // l'arco superiore e inferiore si adattano per combaciare perfettamente con la proiezione ottica.
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 camPosWS = GetCameraPositionWS();
                float3 toCamWS = camPosWS - centerWS;
                float distCam = length(toCamWS);
                toCamWS = (distCam > 0.001) ? (toCamWS / distCam) : float3(0, 0, 1);

                // Calcolo orientamento rispetto alla normale del piano equatoriale del buco nero (asse Y locale)
                float3 upLocalWS = normalize(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float inclination = dot(toCamWS, upLocalWS); // cos(angolo polare)
                float polarFactor = sqrt(max(0.01, 1.0 - inclination * inclination));

                // Vertici adattati
                float3 pos = input.positionOS.xyz;
                pos.y *= (polarFactor * _HaloArchCurve);

                VertexPositionInputs posInputs = GetVertexPositionInputs(pos);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = pos;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Usiamo direttamente le coordinate UV continue interpolate dai vertici procedurali:
                // uv.y corrisponde all'avanzamento radiale normalizzato [0, 1] da _InnerRadius a _OuterRadius.
                // In questo modo la larghezza e il profilo dell'arco rimangono perfetti anche quando la mesh
                // viene adattata in altezza dal vertex shader per seguire l'inclinazione della telecamera.
                float uRad = saturate(input.uv.y);
                float r = lerp(_InnerRadius, _OuterRadius, uRad);

                // Maschera di transizione morbida ai bordi dell'arco
                float envelope = smoothstep(0.0, 0.08, uRad) * smoothstep(1.0, 0.85, uRad);
                if (envelope <= 0.001)
                {
                    discard;
                }

                // Angolo continuo lungo il semicerchio dell'arco [-PI/2, +PI/2]
                float phi = lerp(-1.5707963, 1.5707963, saturate(input.uv.x));

                // Velocità Kepleriana
                float keplerSpeed = sqrt(_InnerRadius / max(0.01, pow(r, 3.0)));
                float phiRot = phi - keplerSpeed * _Time.y * _RotationSpeed * 2.8;

                // Striature procedurali
                float f1 = sin(phiRot * 6.0 + log(max(0.1, r)) * _TurbulenceScale * 3.0);
                float f2 = sin(phiRot * 14.0 - r * 11.0 + f1 * 1.5 + _Time.y * 1.1);
                float f3 = cos(phiRot * 29.0 + r * 16.0);
                float turbulence = clamp(0.55 + 0.28 * f1 + 0.12 * f2 + 0.05 * f3, 0.0, 1.8);

                // Effetto Doppler (il plasma sul lato in avvicinamento è proiettato verso l'osservatore)
                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float3 localTangent = float3(-cos(phi), sin(phi), 0.0);
                float3 worldTangent = TransformObjectToWorldDir(localTangent, false);

                float vOrb = sqrt(_InnerRadius / max(0.01, r)) * 0.7;
                float beta = dot(worldTangent, viewDir) * vOrb * _DopplerStrength;
                beta = clamp(beta, -0.85, 0.85);

                float dopplerFactor = sqrt(1.0 - beta * beta) / max(0.01, 1.0 - beta);
                // Beaming calibrato per fedeltà cinematografica Interstellar (contrasto ~5:1)
                float beaming = pow(dopplerFactor, 1.2);

                // Gradiente termico
                float temp = saturate((1.0 - uRad) * 0.72 + (dopplerFactor - 0.6) * 0.35);
                half3 col = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(temp * 1.5));
                col = lerp(col, _CoreColor.rgb, saturate((temp - 0.55) * 2.5));

                float dust = smoothstep(0.25, 0.6, sin(phiRot * 8.0 + r * 8.0) * 0.5 + 0.5);
                col = lerp(_DustColor.rgb, col, 0.35 + 0.65 * dust);

                half3 finalEmission = col * (envelope * turbulence * beaming * _EmissionBoost);
                float alpha = saturate(envelope * turbulence * _AlphaMultiplier);

                return half4(finalEmission, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
