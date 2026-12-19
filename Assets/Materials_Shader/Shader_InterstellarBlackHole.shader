Shader "SpaceGame/InterstellarBlackHole"
{
    Properties
    {
        [Header(Black Hole Physics)]
        _EventHorizonRadius ("Event Horizon Radius (Rs)", Range(0.5, 3.0)) = 1.0
        _DiskInnerRadius ("Accretion Disk Inner Radius (ISCO)", Range(1.1, 5.0)) = 1.55
        _DiskOuterRadius ("Accretion Disk Outer Radius", Range(3.0, 25.0)) = 12.0
        _GravityDeflection ("Gravitational Light Deflection", Range(0.5, 3.5)) = 1.5
        _MaxRaySteps ("Max Raymarching Steps", Range(16, 128)) = 64
        _VolumeScale ("Volume Mesh Scale", Float) = 1.0

        [Header(Plasma Dynamics and Doppler)]
        _RotationSpeed ("Plasma Spin Speed", Range(-5.0, 5.0)) = 1.25
        _DopplerStrength ("Relativistic Doppler Beaming", Range(0.0, 2.5)) = 1.35
        _TurbulenceScale ("Plasma Filaments Density", Range(0.5, 10.0)) = 2.5
        _TurbulenceSpeed ("Plasma Pulse Speed", Range(0.0, 5.0)) = 1.0

        [Header(Colors and Emission)]
        [HDR] _CoreColor ("Core White-Hot Color", Color) = (3.0, 2.7, 2.2, 1.0)
        [HDR] _MidColor ("Mid Golden Amber Color", Color) = (2.2, 1.15, 0.25, 1.0)
        [HDR] _OuterColor ("Outer Incandescent Orange", Color) = (1.5, 0.42, 0.05, 1.0)
        _DustColor ("Dark Dust Filaments", Color) = (0.05, 0.02, 0.01, 1.0)
        _EmissionIntensity ("Overall Emission Boost", Range(0.1, 6.0)) = 2.2
        _DiskOpacity ("Disk Plasma Density", Range(0.1, 5.0)) = 1.8
        _PhotonRingIntensity ("Photon Ring Emission Boost", Range(0.0, 10.0)) = 4.5
        _PhotonRingSharpness ("Photon Ring Sharpness", Range(10.0, 200.0)) = 60.0

        [Header(Background Gravitational Lensing)]
        _BackgroundDistortion ("Background Refraction Strength", Range(0.0, 3.0)) = 1.0
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.02)) = 0.003
        _EdgeFeather ("Volume Edge Feather", Range(0.01, 0.5)) = 0.1
        [HideInInspector] _CullMode ("Cull Mode", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "InterstellarBlackHolePass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_CullMode]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
            };

            CBUFFER_START(UnityPerMaterial)
                float _EventHorizonRadius;
                float _DiskInnerRadius;
                float _DiskOuterRadius;
                float _GravityDeflection;
                float _MaxRaySteps;
                float _VolumeScale;

                float _RotationSpeed;
                float _DopplerStrength;
                float _TurbulenceScale;
                float _TurbulenceSpeed;

                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;
                float4 _DustColor;
                float _EmissionIntensity;
                float _DiskOpacity;
                float _PhotonRingIntensity;
                float _PhotonRingSharpness;

                float _BackgroundDistortion;
                float _ChromaticAberration;
                float _EdgeFeather;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            // Procedurale: curve armoniche per filamenti di plasma e striature dell'accrezione
            float EvaluatePlasmaTurbulence(float phi, float dist, float timeVal)
            {
                float s1 = sin(phi * 5.0 + log(max(0.1, dist)) * 8.0 * _TurbulenceScale);
                float s2 = sin(phi * 13.0 - dist * 10.0 + s1 * 1.5 + timeVal * 0.7);
                float s3 = cos(phi * 27.0 + dist * 14.0 - timeVal * 1.4);
                float s4 = sin(phi * 43.0 - dist * 22.0 + s2 * 1.2);

                float plasma = 0.52 + 0.26 * s1 + 0.14 * s2 + 0.05 * s3 + 0.03 * s4;
                return clamp(plasma, 0.0, 1.8);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Configurazione del raggio in Coordinate Locali dell'Oggetto Radice (unscaled volume)
                // _VolumeScale compensa la scala dinamica della sfera di contenimento così che tutti i raggi fisici restino invariati.
                float volScale = max(0.01, _VolumeScale);
                float3 camPosWS = GetCameraPositionWS();
                float3 camPosOS = mul(unity_WorldToObject, float4(camPosWS, 1.0)).xyz * volScale;
                float3 fragPosOS = input.positionOS * volScale;

                float3 rayDirOS = normalize(fragPosOS - camPosOS);

                // Raggio limite del volume sferico virtuale con margine ampio per evitare qualsiasi taglio dei dischi o della lente
                float boundingRadius = max(_DiskOuterRadius + 2.5, _DiskOuterRadius * 1.25);

                // Calcolo analitico dell'intersezione raggio-sfera per il volume di contenimento
                float bSphere = dot(camPosOS, rayDirOS);
                float cSphere = dot(camPosOS, camPosOS) - (boundingRadius * boundingRadius);
                float disc = bSphere * bSphere - cSphere;

                if (disc < 0.0)
                {
                    discard;
                }

                float sqrtDisc = sqrt(disc);
                float tNear = -bSphere - sqrtDisc;
                float tFar = -bSphere + sqrtDisc;

                if (tFar < 0.0)
                {
                    discard;
                }

                // Se la camera è all'interno della sfera (cSphere < 0), inizia da 0 (posizione camera)
                float tStart = max(0.0, tNear);
                float3 rayPos = camPosOS + rayDirOS * tStart;
                float3 rayDir = rayDirOS;

                // Conserved Angular Momentum al quadrato: L^2 = |r x v|^2
                float3 LVec = cross(rayPos, rayDir);
                float L2 = dot(LVec, LVec);

                // Variabili di accumulo
                half3 accumulatedColor = half3(0.0, 0.0, 0.0);
                float transmittance = 1.0;
                float minDistanceToHorizon = 999.0;
                bool absorbedByEventHorizon = false;

                int stepCount = (int)_MaxRaySteps;
                float timeVal = _Time.y * _TurbulenceSpeed;

                // 2. Loop di Raymarching Relativistico (Integrazione Geodetica Schwarzschild)
                for (int step = 0; step < stepCount; step++)
                {
                    float r = length(rayPos);
                    minDistanceToHorizon = min(minDistanceToHorizon, r - _EventHorizonRadius);

                    // A. Cattura nell'Orizzonte degli Eventi (Shadow di Gargantua)
                    if (r <= _EventHorizonRadius)
                    {
                        absorbedByEventHorizon = true;
                        transmittance = 0.0;
                        break;
                    }

                    // B. Fuga dal volume di contenimento del Buco Nero
                    if (r > boundingRadius + 0.6 && step > 0)
                    {
                        break;
                    }

                    // Passo adattivo: fitto vicino all'orizzonte, calibrato sul diametro totale per coprire anche dischi molto estesi
                    float stepScale = 64.0 / max(16.0, _MaxRaySteps);
                    float minDs = 0.03 * max(0.5, _EventHorizonRadius) * stepScale;
                    float maxDs = max(0.35, (boundingRadius * 2.25) / max(16.0, _MaxRaySteps));
                    float ds = clamp(0.075 * r * stepScale, minDs, maxDs);

                    // Accelerazione gravitazionale relativistica per fotoni (derivata dall'equazione di Binet per Schwarzschild)
                    // a = - 1.5 * Rs * (L^2 / r^5) * r_vec
                    float3 gravAccel = -1.5 * _EventHorizonRadius * (L2 / max(0.001, pow(r, 5.0))) * rayPos * _GravityDeflection;
                    float3 nextRayDir = normalize(rayDir + gravAccel * ds);
                    float3 nextRayPos = rayPos + nextRayDir * ds;

                    // C. Test di Intersezione con il Piano dell'Accrezione (y = 0 in Object Space)
                    // Il raggio attraversa il disco solo quando il segno di y cambia effettivamente
                    if ((rayPos.y < 0.0 && nextRayPos.y >= 0.0) || (rayPos.y > 0.0 && nextRayPos.y <= 0.0))
                    {
                        float denom = nextRayPos.y - rayPos.y;
                        float tCross = (abs(denom) > 1e-6) ? saturate(-rayPos.y / denom) : 0.5;
                        float3 hitPos = rayPos + nextRayDir * (ds * tCross);
                        float diskRadius = length(hitPos.xz);

                        // Verifica se il punto d'impatto cade nell'anello di accrescimento [ISCO, R_out]
                        if (diskRadius >= _DiskInnerRadius && diskRadius <= _DiskOuterRadius)
                        {
                            // Coordinate polari sul piano del disco
                            float phi = atan2(hitPos.z, hitPos.x);

                            // Velocità angolare Kepleriana differenziale (l'interno orbita molto più veloce dell'esterno)
                            float keplerSpeed = sqrt(_DiskInnerRadius / max(0.01, pow(diskRadius, 3.0)));
                            float phiRot = phi - keplerSpeed * _Time.y * _RotationSpeed * 2.5;

                            // Profilo radiale morbido
                            float radSpan = max(0.001, _DiskOuterRadius - _DiskInnerRadius);
                            float uRad = saturate((diskRadius - _DiskInnerRadius) / radSpan);
                            float radialEnvelope = smoothstep(0.0, 0.1, uRad) * pow(1.0 - uRad, 1.5);

                            // Filamenti di plasma turbolento
                            float plasma = EvaluatePlasmaTurbulence(phiRot, diskRadius, timeVal);

                            // D. Effetto Doppler Relativistico (Doppler Beaming)
                            // Il plasma ruota attorno all'asse Y in senso antiorario: vettore velocità orbitale tangente
                            float3 orbitTangent = float3(-hitPos.z, 0.0, hitPos.x) / max(0.001, diskRadius);
                            
                            // Velocità tangenziale orbitale (frazione di c)
                            float vFrac = sqrt(_DiskInnerRadius / diskRadius) * 0.72;
                            // Proiezione lungo la direzione verso l'osservatore (-rayDir)
                            float beta = dot(orbitTangent, -nextRayDir) * vFrac * _DopplerStrength;
                            beta = clamp(beta, -0.85, 0.85);

                            // Fattore relativistico Doppler D = sqrt(1 - beta^2) / (1 - beta)
                            float dopplerFactor = sqrt(1.0 - beta * beta) / max(0.01, 1.0 - beta);
                            // Esponente calibrato per fedeltà cinematografica Interstellar (contrasto ~5:1 tra lato in avvicinamento e lato in allontanamento)
                            float beamingIntensity = pow(dopplerFactor, 1.2);

                            // E. Spettro e Gradiente di Temperatura (dal bianco-incandescente centrale al rosso/ambra esterno)
                            float tempNorm = saturate((1.0 - uRad) * 0.75 + (dopplerFactor - 0.6) * 0.35);
                            half3 plasmaColor = lerp(_OuterColor.rgb, _MidColor.rgb, saturate(tempNorm * 1.5));
                            plasmaColor = lerp(plasmaColor, _CoreColor.rgb, saturate((tempNorm - 0.55) * 2.5));

                            // Striature di polvere cosmica fredda e assorbente
                            float dustFilament = smoothstep(0.2, 0.55, sin(phiRot * 9.0 + diskRadius * 8.0) * 0.5 + 0.5);
                            plasmaColor = lerp(_DustColor.rgb, plasmaColor, 0.3 + 0.7 * dustFilament);

                            // Intensità e opacità del campione di accrescimento
                            half3 diskEmission = plasmaColor * (radialEnvelope * plasma * beamingIntensity * _EmissionIntensity);
                            float diskAlpha = saturate(radialEnvelope * plasma * _DiskOpacity);

                            // Accumulo Alpha Blending
                            accumulatedColor += diskEmission * (transmittance * diskAlpha);
                            transmittance *= (1.0 - diskAlpha);

                            if (transmittance < 0.015)
                            {
                                break;
                            }
                        }
                    }

                    rayPos = nextRayPos;
                    rayDir = nextRayDir;
                }

                // Maschera di sfumatura morbida al bordo del volume sferico (elimina spigoli visibili)
                float edgeFade = smoothstep(0.0, max(0.01, _EdgeFeather), sqrt(disc) / boundingRadius);

                // 3. Photon Sphere Ring (Anello di fotoni estremo appena fuori dall'orizzonte degli eventi)
                // Si applica unicamente ai fotoni che sfuggono al collasso (non catturati), generando l'iconica lama di luce
                if (!absorbedByEventHorizon && minDistanceToHorizon < _EventHorizonRadius * 0.22 && minDistanceToHorizon >= 0.0)
                {
                    float ringNorm = saturate(1.0 - minDistanceToHorizon / (_EventHorizonRadius * 0.22));
                    float ringIntensity = pow(ringNorm, _PhotonRingSharpness) * _PhotonRingIntensity;
                    accumulatedColor += _CoreColor.rgb * ringIntensity;
                }

                // 4. Se assorbito dall'orizzonte degli eventi, la silhouette centrale è pura oscurità assoluta (salvo disco frontale)
                if (absorbedByEventHorizon)
                {
                    return half4(accumulatedColor, edgeFade);
                }

                // 5. Rifrazione e Distorsione Lente Gravitazionale di Sfondo (Einstein Lensing)
                if (transmittance > 0.005)
                {
                    // Calcolo della deflessione finale del raggio rispetto al raggio originario (invariante rispetto alla scala)
                    float3 deflectionOS = rayDir - rayDirOS;
                    float deflectionMag = length(deflectionOS);
                    float3 deflectionWS = (deflectionMag > 1e-5)
                        ? normalize(mul((float3x3)unity_ObjectToWorld, deflectionOS)) * deflectionMag
                        : float3(0.0, 0.0, 0.0);
                    float3 deflectionVS = TransformWorldToViewDir(deflectionWS, false);

                    float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                    float2 screenOffset = deflectionVS.xy * (_BackgroundDistortion * 0.12);
                    screenOffset.x /= aspect;

                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    // Depth test conservativo: evita di distorcere oggetti che si trovano in primo piano
                    float pixelLinearDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                    float bgLinearDepth = LinearEyeDepth(SampleSceneDepth(screenUV + screenOffset), _ZBufferParams);
                    float depthDelta = bgLinearDepth - pixelLinearDepth;
                    float depthMask = smoothstep(0.0, 1.0, depthDelta);

                    float2 finalUV = screenUV + screenOffset * depthMask;

                    half3 bgSceneColor;
                    if (_ChromaticAberration > 0.0005 && depthMask > 0.01)
                    {
                        float2 offsetR = screenOffset * (1.0 + _ChromaticAberration * 2.5) * depthMask;
                        float2 offsetB = screenOffset * (1.0 - _ChromaticAberration * 2.5) * depthMask;

                        bgSceneColor.r = SampleSceneColor(screenUV + offsetR).r;
                        bgSceneColor.g = SampleSceneColor(finalUV).g;
                        bgSceneColor.b = SampleSceneColor(screenUV + offsetB).b;
                    }
                    else
                    {
                        bgSceneColor = SampleSceneColor(finalUV);
                    }

                    accumulatedColor += bgSceneColor * transmittance;
                }

                return half4(accumulatedColor, edgeFade);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
