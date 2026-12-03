Shader "SpaceGame/GravitationalLensInward"
{
    Properties
    {
        [Header(Distortion Settings)]
        _DistortionStrength ("Distortion Strength", Range(0.0, 10.0)) = 2.5
        _FalloffPower ("Gravitational Concentration Exponent", Range(0.5, 4.0)) = 2.0

        [Header(Depth Occlusion)]
        _DepthThreshold ("Foreground Depth Feather", Range(0.05, 5.0)) = 1.0
        _EdgeMargin ("Silhouette Safety Margin (Pixels)", Range(1.0, 30.0)) = 10.0

        [Header(Ring Geometry)]
        _InnerRadius ("Inner Cutout Radius (0 = full to center)", Range(0.0, 0.45)) = 0.0
        _OuterRadius ("Outer Fade Radius", Range(0.2, 0.5)) = 0.49
        _InnerFeather ("Inner Rim Feather", Range(0.001, 0.1)) = 0.015
        _OuterFeather ("Outer Edge Feather", Range(0.005, 0.2)) = 0.06

        [Header(Visual Optics)]
        _ChromaticAberration ("Chromatic Dispersion", Range(0.0, 0.05)) = 0.004
        _LensingGlow ("Photon Ring Rim Boost", Range(0.0, 2.0)) = 0.25
        _Tint ("Lens Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Direction Override)]
        [Toggle] _InvertDirection ("Invert Lens Direction", Float) = 0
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
            Name "GravitationalLensInwardPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _DistortionStrength;
                float _FalloffPower;
                float _DepthThreshold;
                float _EdgeMargin;
                float _InnerRadius;
                float _OuterRadius;
                float _InnerFeather;
                float _OuterFeather;
                float _ChromaticAberration;
                float _LensingGlow;
                float4 _Tint;
                float _InvertDirection;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                // --- GPU SPHERICAL BILLBOARDING ---
                // Calcola l'orientamento affinché il disco guardi DIRETTAMENTE l'occhio della camera attiva
                // (GameView, SceneView, VR), garantendo che appaia sempre come un cerchio perfetto da ogni angolazione.
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 camPosWS = GetCameraPositionWS();
                float3 forwardWS = camPosWS - centerWS;
                float distToCam = length(forwardWS);
                forwardWS = (distToCam > 0.0001) ? (forwardWS / distToCam) : float3(0.0, 0.0, 1.0);

                // Vettore verticale della camera estratto dalla matrice InvV
                float3 camUpWS = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 rightWS = cross(forwardWS, camUpWS);
                if (dot(rightWS, rightWS) < 0.0001)
                {
                    rightWS = UNITY_MATRIX_I_V._m00_m10_m20;
                }
                rightWS = normalize(rightWS);
                float3 upWS = cross(rightWS, forwardWS);

                // Scala dell'oggetto in coordinate globali
                float scaleX = length(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), false));
                float scaleY = length(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));

                // Posizione vertice orientato verso la telecamera
                float3 posWS = centerWS + rightWS * (input.positionOS.x * scaleX) + upWS * (input.positionOS.y * scaleY);
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Coordinate radiali sul Quad centrato in (0.5, 0.5)
                float2 centerUV = input.uv - 0.5;
                float r = length(centerUV);

                // 2. Maschera esterna: sfumatura morbida al bordo del Quad
                float outerMask = smoothstep(_OuterRadius, _OuterRadius - _OuterFeather, r);

                // 3. Maschera interna facoltativa (se _InnerRadius > 0.001)
                // Di default _InnerRadius = 0, quindi l'effetto continua fino al centro
                float innerMask = (_InnerRadius > 0.001) ? smoothstep(_InnerRadius, _InnerRadius + _InnerFeather, r) : 1.0;

                float ringAlpha = innerMask * outerMask;

                // Ottimizzazione GPU: scarta pixel completamente trasparenti
                if (ringAlpha <= 0.001)
                {
                    discard;
                }

                // 4. Profilo di attrazione gravitazionale:
                // t = 0 al centro (r = 0), t = 1 al bordo esterno (_OuterRadius).
                // deflectionDecay è MASSIMO (1.0) al centro e decresce monotonamente fino a 0 al bordo esterno.
                // Le stelle più vicine al centro subiscono la massima deviazione gravitazionale.
                float ringSpan = max(0.001, _OuterRadius - _InnerRadius);
                float t = saturate((r - _InnerRadius) / ringSpan);
                float deflectionDecay = pow(1.0 - t, _FalloffPower);

                // 5. Vettore di deviazione:
                // radialDir punta verso l'esterno (+centerUV).
                // Campionare lo sfondo a (screenUV + offset) estrae la luce da una posizione più distante
                // e la proietta verso l'interno, attirando le stelle verso il centro dell'anello.
                float2 radialDir = (r > 0.0001) ? (centerUV / r) : float2(0.0, 1.0);
                if (_InvertDirection > 0.5)
                {
                    radialDir = -radialDir;
                }

                // 6. Calcolo coordinate a schermo URP con correzione aspect ratio
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float totalMagnitude = deflectionDecay * (_DistortionStrength * 0.05);

                float2 offset = radialDir * totalMagnitude;
                offset.x /= aspect;

                // 7. --- DEPTH-TESTED REFRACTION CON OCCLUSIONE CONSERVATIVA DI SILHOUETTE ---
                // La lente deve distorcere SOLO gli oggetti che si trovano DIETRO il disco (profondità maggiore).
                // Per evitare che la silhouette, l'atmosfera o il bagliore di oggetti in primo piano (es. pianeta del giocatore)
                // vengano risucchiati o deformati dal campionamento lineare, eseguiamo:
                // a) Test di profondità sul pixel di rendering (screenUV): se già in primo piano, offset = 0.
                // b) Test di profondità a metà percorso (midpoint): per intercettare oggetti sottili attraversati dal raggio.
                // c) Test sul punto candidato (candUV) e campionamento conservativo "look-ahead" lungo la direzione
                //    di deflessione: se una silhouette in primo piano dista meno di _EdgeMargin pixel, depthMask va a 0.

                float2 pixelStep = float2(radialDir.x / max(1.0, _ScreenParams.x), radialDir.y / max(1.0, _ScreenParams.y)) * _EdgeMargin;
                float diskLinearDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);

                // Profondità del punto sullo schermo corrente
                float screenLinearDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);

                // Profondità al punto di campionamento candidato
                float2 candUV = screenUV + offset;
                float candLinearDepth = LinearEyeDepth(SampleSceneDepth(candUV), _ZBufferParams);

                // Profondità a metà tragitto
                float midLinearDepth = LinearEyeDepth(SampleSceneDepth(screenUV + offset * 0.5), _ZBufferParams);

                // Campioni look-ahead lungo il vettore di deflessione verso la sorgente
                float aheadLinearDepth1 = LinearEyeDepth(SampleSceneDepth(candUV + pixelStep * 0.5), _ZBufferParams);
                float aheadLinearDepth2 = LinearEyeDepth(SampleSceneDepth(candUV + pixelStep * 1.0), _ZBufferParams);
                float aheadLinearDepth3 = LinearEyeDepth(SampleSceneDepth(candUV + pixelStep * 1.8), _ZBufferParams);

                // Profondità minima riscontrata: se QUALSIASI punto intercetta il primo piano, l'intero campione viene protetto
                float minSceneDepth = min(min(screenLinearDepth, midLinearDepth), min(candLinearDepth, min(aheadLinearDepth1, min(aheadLinearDepth2, aheadLinearDepth3))));

                // depthDelta > 0 solo se TUTTI i punti controllati si trovano DIETRO il disco
                float depthDelta = minSceneDepth - diskLinearDepth;
                float depthMask = smoothstep(0.0, max(0.01, _DepthThreshold), depthDelta);

                float2 finalOffset = offset * depthMask;

                // 8. Campionamento colore sfondo con leggera dispersione cromatica
                half3 sceneColor;
                if (depthMask <= 0.001)
                {
                    // Primo piano protetto al 100%: campiona lo sfondo non distorto
                    sceneColor = SampleSceneColor(screenUV);
                }
                else if (_ChromaticAberration > 0.0005)
                {
                    float2 offsetR = radialDir * (totalMagnitude * (1.0 + _ChromaticAberration) * depthMask);
                    offsetR.x /= aspect;
                    float2 offsetB = radialDir * (totalMagnitude * (1.0 - _ChromaticAberration) * depthMask);
                    offsetB.x /= aspect;

                    sceneColor.r = SampleSceneColor(screenUV + offsetR).r;
                    sceneColor.g = SampleSceneColor(screenUV + finalOffset).g;
                    sceneColor.b = SampleSceneColor(screenUV + offsetB).b;
                }
                else
                {
                    sceneColor = SampleSceneColor(screenUV + finalOffset);
                }

                // 9. Bagliore gravitazionale (photon ring lensing concentration)
                // Attivo solo sullo sfondo reale (dove depthMask è positivo)
                half3 photonGlow = sceneColor * (deflectionDecay * _LensingGlow * depthMask);

                half3 finalRGB = (sceneColor + photonGlow) * _Tint.rgb;
                return half4(finalRGB, ringAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
