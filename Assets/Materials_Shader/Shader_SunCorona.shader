Shader "SpaceGame/SunCorona"
{
    Properties
    {
        [Header(Photorealistic Star Colors)]
        [HDR] _CoreColor ("Core Color (HDR White)", Color) = (3.5, 3.8, 4.2, 1.0)
        [HDR] _CoronaColor ("Corona Halo (HDR Diamond)", Color) = (1.8, 2.0, 2.4, 1.0)
        [HDR] _RaysColor ("Starburst Rays (HDR White)", Color) = (2.2, 2.5, 3.0, 1.0)
        [HDR] _StreakColor ("Anamorphic Streak (HDR Cool)", Color) = (2.5, 2.8, 3.4, 1.0)
        [HDR] _CrossColor ("Cross Spikes Color (HDR White)", Color) = (3.0, 3.2, 3.8, 1.0)
        
        [Header(Glow Amplifiers)]
        _OverallIntensity ("Overall Intensity (Acceleratore Luce)", Range(0.2, 10.0)) = 1.0
        _CoronaIntensity ("Corona Halo Intensity (Bagliore Alone)", Range(0.0, 10.0)) = 0.9
        _RayIntensity ("Ray Intensity (Luminosita Raggi 360)", Range(0.0, 10.0)) = 2.1
        _CrossIntensity ("Cross Intensity (Luminosita Effetto Croce)", Range(0.0, 10.0)) = 2.5
        _StreakIntensity ("Streak Intensity (Luminosita Fascio Orizzontale)", Range(0.0, 10.0)) = 3.0

        [Header(Diffraction Cross Shape)]
        _CrossLengthFalloff ("Cross Arm Length (Estensione Bracci Croce)", Range(0.2, 2.0)) = 0.85
        _CrossSharpness ("Cross Sharpness (Sottigliezza Croce)", Range(10.0, 80.0)) = 35.0
        _CrossAngle ("Cross Rotation Angle (Angolo Rotazione Croce)", Range(0.0, 90.0)) = 0.0

        [Header(Starburst and Streak Shape)]
        _RayCount ("Ray Frequency Base", Range(8.0, 32.0)) = 16.0
        _RaySharpness ("Ray Sharpness", Range(2.0, 10.0)) = 5.0
        _StreakSharpness ("Streak Vertical Sharpness", Range(10.0, 60.0)) = 30.0
        _StreakLengthFalloff ("Streak Horizontal Span", Range(0.2, 2.0)) = 0.85
        _RotationSpeed ("Idle Automatic Rotation Speed", Range(0.0, 0.1)) = 0.0
        _RayAngleOffset ("Ray Dynamic Angle Offset (Camera Orbit)", Float) = 0.0
        _RayLengthDynamics ("Oblique Ray Length Dynamics", Range(0.0, 0.5)) = 0.20

        [Header(Optical Adaptation and Safety)]
        _FramingDamping ("Framing Damping (Attenuazione Inquadratura)", Range(0.0, 0.9)) = 0.30
        _MaxOutputLuma ("Max Output Luminance Clamp (Tetto Massimo)", Range(1.0, 20.0)) = 10.0

        [Header(Dynamic Eclipse and Screen Visibility)]
        _SunDiskVisibility ("Sun Disk Visibility Fraction", Range(0.0, 1.0)) = 1.0

        [Header(Planetary Horizon Occlusion)]
        _PlanetCenterWS ("Planet Center (World Space)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetRadius ("Planet Radius", Float) = 1.0
        _PlanetOcclusionEnabled ("Planet Occlusion Enabled", Float) = 1.0
        _StarRadius ("Star Radius", Float) = 0.5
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

        Blend One One // Pure additive blending
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "PhotorealisticSunCoronaPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float framingFactor : TEXCOORD1;
                float3 posVS : TEXCOORD2;
                float3 planetCenterVS : TEXCOORD3;
                float camDist : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _CoronaColor;
                float4 _RaysColor;
                float4 _StreakColor;
                float4 _CrossColor;
                float _OverallIntensity;
                float _CoronaIntensity;
                float _RayIntensity;
                float _CrossIntensity;
                float _StreakIntensity;
                float _CrossLengthFalloff;
                float _CrossSharpness;
                float _CrossAngle;
                float _RayCount;
                float _RaySharpness;
                float _StreakSharpness;
                float _StreakLengthFalloff;
                float _RotationSpeed;
                float _RayAngleOffset;
                float _RayLengthDynamics;
                float _FramingDamping;
                float _MaxOutputLuma;
                float _SunDiskVisibility;
                float4 _PlanetCenterWS;
                float _PlanetRadius;
                float _PlanetOcclusionEnabled;
                float _StarRadius;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                // 1. Centro della stella in View Space (Camera Space)
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 centerVS = TransformWorldToView(centerWS);

                // Calcolo distanza camera reale per transizione progressiva e graduale a ogni distanza
                output.camDist = length(GetCameraPositionWS() - centerWS);

                // 2. Scala reale World Space
                float scaleX = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float scaleY = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));

                // 3. Adattamento progressivo scala billboard a ridosso immediato della superficie:
                // Previene che un billboard da 14 metri intersechi o tagli il piano di clipping vicino
                // quando la telecamera ispeziona la superficie da 0.05m - 0.2m!
                float sRadius = max(0.1, _StarRadius);
                float proxT = smoothstep(sRadius * 1.02, sRadius * 3.5, output.camDist);
                float proxScale = lerp(0.15, 1.0, proxT);

                // 4. Billboard perfetto orientato alla camera in hardware:
                // in View Space, +X è SEMPRE orizzontale (Camera Right) e +Y è SEMPRE verticale (Camera Up)
                float3 posVS = centerVS;
                posVS.xy += input.positionOS.xy * float2(scaleX, scaleY) * proxScale;

                output.positionCS = TransformWViewToHClip(posVS);
                output.uv = input.uv;
                output.posVS = posVS;
                output.planetCenterVS = TransformWorldToView(_PlanetCenterWS.xyz);

                // 4. Adattamento ottico automatico (Iris / Auto-Exposure):
                // Calcola la distanza del Sole dal centro dello schermo in coordinate normalizzate NDC [-1, 1]
                float4 centerCS = TransformWViewToHClip(centerVS);
                float safeW = (abs(centerCS.w) > 0.001) ? abs(centerCS.w) : 0.001;
                float2 centerNDC = centerCS.xy / safeW;
                float screenDist = length(centerNDC);

                // Quando il Sole è inquadrato direttamente al centro (screenDist -> 0), attenua
                // dolcemente il bagliore in base a _FramingDamping
                float t = smoothstep(0.05, 0.75, screenDist);
                output.framingFactor = lerp(1.0 - _FramingDamping, 1.0, t);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half2 centeredUV = (half2)input.uv * 2.0h - 1.0h;
                half dist = length(centeredUV);

                if (dist >= 1.0h)
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);

                // Dissolvenza morbida al bordo esterno del Quad
                half edgeFade = saturate((1.0h - dist) * 3.0h);

                // 1. Nucleo solare bianco brillante (Core sferico)
                half core = saturate(1.0h - dist * 3.5h);
                core = core * core * core;

                // 2. Alone interno diffuso (Corona soffice ampia)
                half halo = saturate(1.0h - dist * 1.2h);
                halo = halo * halo;

                // 3. Raggi a 360 gradi (Sintesi rapida ad alta portata con dinamica orbitale)
                // Protezione anti-NaN al centro esatto: atan2(0,0) genera NaN su GPU mobile/desktop se valutato al centro
                // o se valori infinitesimali (1e-4h) subiscono Flush-To-Zero (FTZ) in FP16.
                // Al centro del quad (dist <= 0.005h), raggi e picchi di diffrazione sono nulli (0.0h).
                // Per garantire che atan2 non riceva MAI (0,0) anche in caso di esecuzione speculativa su GPU:
                half2 safeUV = (dist > 0.005h) ? centeredUV : half2(1.0h, 0.0h);
                half angle = (dist > 0.005h) ? (half)atan2(safeUV.y, safeUV.x) : 0.0h;
                half rotAngle = (dist > 0.005h) ? (angle + (half)(_RayAngleOffset + _Time.y * _RotationSpeed)) : 0.0h;

                half s1 = sin(rotAngle * (half)_RayCount);
                half s2 = sin(rotAngle * (half)(_RayCount * 2.27) + 1.57h);
                half s3 = cos(rotAngle * (half)(_RayCount * 4.91) + 0.78h);
                half rayCombined = saturate(s1 * 0.45h + s2 * 0.35h + s3 * 0.20h + 0.38h);
                
                half needleRays = rayCombined * rayCombined;
                needleRays = needleRays * needleRays; // Sharpness

                half lenDyn = (half)_RayLengthDynamics;
                half lenVar = max(0.01h, (1.0h - lenDyn) + lenDyn * sin(rotAngle * 4.0h));
                half rayRadialFade = saturate(1.0h - (dist / lenVar));
                // Decadimento lineare morbido per far arrivare i raggi più lontano nello spazio
                half starburst = (dist > 0.005h) ? (rayRadialFade * needleRays * (half)_RayIntensity) : 0.0h;

                // 4. Fascio orizzontale anamorfico (Anamorphic Streak)
                half streakY = saturate(1.0h - abs(centeredUV.y) * (half)_StreakSharpness);
                streakY = streakY * streakY;
                half streakX = saturate(1.0h - abs(centeredUV.x) * (half)_StreakLengthFalloff);
                half streak = streakY * streakX * (half)_StreakIntensity;

                // 5. Effetto Visivo a Croce (Diffraction Cross Spikes)
                half radCross = radians((half)_CrossAngle);
                half cosCA = cos(radCross);
                half sinCA = sin(radCross);
                half2 uvCross = half2(
                    centeredUV.x * cosCA - centeredUV.y * sinCA,
                    centeredUV.x * sinCA + centeredUV.y * cosCA
                );

                // Braccio orizzontale della croce
                half cArm1Y = saturate(1.0h - abs(uvCross.y) * (half)_CrossSharpness);
                cArm1Y = cArm1Y * cArm1Y;
                half cArm1X = saturate(1.0h - abs(uvCross.x) * (half)_CrossLengthFalloff);
                half cArm1 = cArm1Y * cArm1X;

                // Braccio verticale della croce
                half cArm2X = saturate(1.0h - abs(uvCross.x) * (half)_CrossSharpness);
                cArm2X = cArm2X * cArm2X;
                half cArm2Y = saturate(1.0h - abs(uvCross.y) * (half)_CrossLengthFalloff);
                half cArm2 = cArm2X * cArm2Y;

                half crossEffect = (cArm1 + cArm2) * (half)_CrossIntensity;

                // 6. Picco di diffrazione diagonale (Camera Cross Spikes)
                half diagA = rotAngle + 0.38h;
                half c1 = abs(cos(diagA * 2.0h));
                c1 = c1 * c1; c1 = c1 * c1;
                half crossSpike = (dist > 0.005h) ? (c1 * saturate(1.0h - dist) * 0.4h) : 0.0h;

                // Unified Progressive Distance Adaptation:
                // The star's visual effects must transition in a completely unified, progressive,
                // and continuous fashion from deep space to orbital inspection, all the way to surface skimming:
                float sRadius = max(0.1, _StarRadius);

                // 1. Optical Diffraction (Anamorphic Streak, Cross Spikes, Starburst Rays):
                // As the camera approaches and the star resolves from a point-like source into an extended 3D orb,
                // all lens diffraction phenomena soften and disperse in unison over a broad, smooth Hermite curve.
                float diffStart = sRadius * 24.0;
                float diffEnd = sRadius * 3.0;
                float diffractionFade = smoothstep(diffEnd, diffStart, input.camDist);

                // 2. Coronal Plasma Halo:
                // The diffuse atmospheric glow around the limb remains prominent through deep space and orbital inspection,
                // smoothly transitioning into the 3D photosphere's chromosphere rim blaze in close orbit.
                float outerFadeStart = sRadius * 8.0;
                float outerFadeEnd = sRadius * 1.15;
                float outerFade = smoothstep(outerFadeEnd, outerFadeStart, input.camDist);

                // 3. Central Core Additive Flare:
                // Gently reinforces the distant point source luminosity without occluding the 3D sphere's surface.
                float coreFadeStart = sRadius * 18.0;
                float coreFadeEnd = sRadius * 2.5;
                float coreFade = smoothstep(coreFadeEnd, coreFadeStart, input.camDist);

                // 7. Composizione colore armoniosa e progressiva:
                half3 col = ((half3)_CoreColor.rgb * core * 1.8h * (half)coreFade) +
                            ((half3)_CoronaColor.rgb * halo * (half)_CoronaIntensity * (half)outerFade) +
                            ((half3)_RaysColor.rgb * (starburst + crossSpike) * (half)diffractionFade) +
                            ((half3)_StreakColor.rgb * streak * (half)diffractionFade) +
                            ((half3)_CrossColor.rgb * crossEffect * (half)diffractionFade);

                // Modulazione ottica quando la camera inquadra direttamente il Sole
                col *= (half)input.framingFactor;
                col *= edgeFade * (half)_OverallIntensity * (half)_SunDiskVisibility;

                // 8. Occlusione analitica del disco/limbo planetario (elimina artefatti da pannelli o strutture orbitali)
                if (_PlanetOcclusionEnabled > 0.5)
                {
                    float lenPos = length(input.posVS);
                    float3 rayDirVS = (lenPos > 0.001) ? (input.posVS / lenPos) : float3(0.0, 0.0, -1.0);
                    float3 planetC = input.planetCenterVS;
                    float tProj = dot(planetC, rayDirVS);
                    float distToVertex = lenPos;

                    if (tProj > 0.0 && tProj < distToVertex)
                    {
                        float d2 = max(0.0, dot(planetC, planetC) - tProj * tProj);
                        float r = _PlanetRadius;
                        float r2 = r * r;
                        if (d2 < r2)
                        {
                            float d = sqrt(d2);
                            float edgeSoft = max(0.012, r * 0.0025);
                            float limbFade = smoothstep(r - edgeSoft, r + edgeSoft * 0.25, d);
                            col *= (half)limbFade;
                        }
                    }
                }

                // Tetto massimo di luminanza di sicurezza per prevenire il whiteout
                half maxLuma = max(col.r, max(col.g, col.b));
                half maxAllowed = max(1.0h, (half)_MaxOutputLuma);
                if (maxLuma > maxAllowed)
                {
                    col *= (maxAllowed / max(0.001h, maxLuma));
                }

                // Protezione totale anti-NaN / anti-Inf / anti-negativi (elimina blocchi neri post-processing):
                // I compilatori HLSL con ottimizzazioni aggressive fast-math eliminano isnan() ritenendolo sempre falso.
                // Il controllo intervallare (col >= 0.0h && col <= safeMax) garantisce che qualunque valore NaN
                // (la cui comparazione IEEE 754 produce SEMPRE false) venga azzerato in hardware in ogni condizione!
                half safeMax = maxAllowed + 0.05h;
                col.r = (col.r >= 0.0h && col.r <= safeMax) ? col.r : ((col.r > safeMax) ? maxAllowed : 0.0h);
                col.g = (col.g >= 0.0h && col.g <= safeMax) ? col.g : ((col.g > safeMax) ? maxAllowed : 0.0h);
                col.b = (col.b >= 0.0h && col.b <= safeMax) ? col.b : ((col.b > safeMax) ? maxAllowed : 0.0h);

                // Fallback esplicito isnan / isinf
                if (isnan(col.r) || isinf(col.r) || col.r < 0.0h) col.r = 0.0h;
                if (isnan(col.g) || isinf(col.g) || col.g < 0.0h) col.g = 0.0h;
                if (isnan(col.b) || isinf(col.b) || col.b < 0.0h) col.b = 0.0h;

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
