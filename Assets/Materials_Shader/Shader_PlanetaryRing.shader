Shader "SpaceGame/PlanetaryRing"
{
    Properties
    {
        [Header(Ring Structure and Boundaries)]
        _InnerRadius ("Inner Radius", Float) = 1.45
        _OuterRadius ("Outer Radius", Float) = 3.25
        _EdgeFeather ("Edge Feathering", Range(0.001, 0.2)) = 0.035
        _RingDensity ("Ring Overall Density", Range(0.0, 3.0)) = 1.0

        [Header(Ring Color and Translucency)]
        [MainColor] _BaseColor ("Main Ring Tint", Color) = (0.92, 0.86, 0.74, 0.95)
        _InnerColor ("Inner Boundary Tint", Color) = (0.75, 0.68, 0.58, 0.65)
        _OuterColor ("Outer Boundary Tint", Color) = (0.84, 0.78, 0.68, 0.80)
        _ShadowColor ("Deep Shadow Space Tint", Color) = (0.015, 0.015, 0.025, 1.0)
        _ForwardScatterTint ("Forward Scatter Glow Tint", Color) = (1.0, 0.95, 0.85, 1.0)

        [Header(Concentric Banding and Divisions)]
        [Toggle] _UseProceduralBands ("Enable Procedural Banding", Float) = 1.0
        _BandFrequency ("Concentric Band Frequency", Range(5.0, 120.0)) = 34.0
        _BandContrast ("Band Contrast Intensity", Range(0.0, 2.0)) = 0.65
        _CassiniPosition ("Cassini Division Radial Position", Range(0.1, 0.95)) = 0.68
        _CassiniWidth ("Cassini Division Width", Range(0.005, 0.15)) = 0.038
        _CassiniDepth ("Cassini Opacity Depth (0=Gap)", Range(0.0, 1.0)) = 0.04
        _EnckePosition ("Encke Gap Position", Range(0.7, 0.98)) = 0.865
        _EnckeWidth ("Encke Gap Width", Range(0.002, 0.05)) = 0.012

        [Header(Micro Asteroid Dust Texture)]
        [MainTexture] _MainTex ("Optional Ring Texture (1D/2D)", 2D) = "white" {}
        _TextureContribution ("Texture Blend Weight", Range(0.0, 1.0)) = 0.0
        _ParticulateNoise ("Micro Dust Grain Streaks", Range(0.0, 1.0)) = 0.35
        _NoiseScale ("Dust Grain Frequency", Range(10.0, 300.0)) = 140.0

        [Header(Photorealistic Solar Illumination and Scattering)]
        _SunDirection ("Sun Light Direction (Auto if 0)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _StarPosition ("Star Position (World Space, w=1 for point star)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _SunIntensity ("Sun Light Intensity", Range(0.2, 5.0)) = 2.2
        _AmbientIntensity ("Deep Space Ambient Light", Range(0.0, 0.5)) = 0.06
        _ForwardScatterStrength ("Forward Mie Scattering (Backlit Glow)", Range(0.0, 3.5)) = 1.35
        _ForwardScatterExponent ("Scatter Forward Peak Sharpness", Range(1.0, 16.0)) = 4.5

        [Header(Planetary Cast Shadow)]
        [Toggle] _ShadowEnabled ("Enable Planet Cast Shadow", Float) = 1.0
        _PlanetPosition ("Planet Center (World Space)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _PlanetRadius ("Planet Shadow Radius", Float) = 1.0
        _ShadowSoftness ("Planet Shadow Softness (Penumbra)", Range(0.001, 0.4)) = 0.04
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PlanetaryRingForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 positionOS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float3 viewDirWS    : TEXCOORD3;
                float2 uv           : TEXCOORD4;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _InnerColor;
                float4 _OuterColor;
                float4 _ShadowColor;
                float4 _ForwardScatterTint;
                float4 _SunDirection;
                float4 _StarPosition;
                float4 _PlanetPosition;

                float _InnerRadius;
                float _OuterRadius;
                float _EdgeFeather;
                float _RingDensity;

                float _UseProceduralBands;
                float _BandFrequency;
                float _BandContrast;
                float _CassiniPosition;
                float _CassiniWidth;
                float _CassiniDepth;
                float _EnckePosition;
                float _EnckeWidth;

                float _TextureContribution;
                float _ParticulateNoise;
                float _NoiseScale;

                float _SunIntensity;
                float _AmbientIntensity;
                float _ForwardScatterStrength;
                float _ForwardScatterExponent;

                float _ShadowEnabled;
                float _PlanetRadius;
                float _ShadowSoftness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = normalize(GetCameraPositionWS() - posInputs.positionWS);
                output.uv = input.uv;

                return output;
            }

            // Hash deterministico e leggero per micro-polvere di asteroidi (zero aliasing e zero oscillazioni trigonometriche su mobile)
            float HashDust(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Calcolo del raggio normalizzato (r in [0, 1])
                // Utilizza coordinate analitiche cartesiane da posizione locale XZ (priva di facettatura o scalini poligonali)
                // con fallback su coordinate UV
                float distOS = length(input.positionOS.xz);
                float radiusSpan = max(0.001, _OuterRadius - _InnerRadius);
                float r = (abs(_OuterRadius - _InnerRadius) > 0.001)
                    ? saturate((distOS - _InnerRadius) / radiusSpan)
                    : saturate(input.uv.x);

                // Sfumatura morbida sui margini (GLSL/Vulkan compliant con edge0 < edge1)
                float innerFade = smoothstep(0.0, max(0.001, _EdgeFeather), r);
                float outerFade = 1.0 - smoothstep(max(0.001, 1.0 - _EdgeFeather), 1.0, r);
                float boundaryAlpha = innerFade * outerFade;

                if (boundaryAlpha <= 0.001)
                {
                    discard;
                }

                // 2. Profilo densita e bande concentriche fotorealistiche (A, B, C Rings)
                float density = 1.0;

                if (_UseProceduralBands > 0.5)
                {
                    // Profilo macroscopico astronomico adattivo in base alla posizione della divisione principale
                    float cEnd = max(0.15, _CassiniPosition * 0.45);
                    float ringC = smoothstep(0.0, cEnd, r) * 0.45 + 0.15;
                    float ringB = smoothstep(cEnd, max(cEnd + 0.05, _CassiniPosition - _CassiniWidth), r) * 0.55;
                    float ringA = smoothstep(_CassiniPosition + _CassiniWidth, min(0.95, _CassiniPosition + _CassiniWidth + 0.15), r) * 0.35;
                    float macroDensity = ringC + ringB - ringA * 0.2;

                    // Micro-bande armoniche ad alta frequenza (ringlets)
                    float harmonic1 = sin(r * _BandFrequency * 6.2831853) * 0.5 + 0.5;
                    float harmonic2 = sin(r * _BandFrequency * 2.37 * 6.2831853) * 0.25;
                    float microBands = lerp(1.0, (harmonic1 + harmonic2), _BandContrast * 0.4);

                    // Divisione di Cassini (gola principale)
                    float dCassini = abs(r - _CassiniPosition);
                    float cassiniMask = smoothstep(0.0, max(0.001, _CassiniWidth * 0.5), dCassini);
                    float cassiniFactor = lerp(_CassiniDepth, 1.0, cassiniMask);

                    // Divisione di Encke (sottile anello esterno)
                    float dEncke = abs(r - _EnckePosition);
                    float enckeMask = smoothstep(0.0, max(0.001, _EnckeWidth * 0.5), dEncke);
                    float enckeFactor = lerp(_CassiniDepth * 2.5, 1.0, enckeMask);

                    density = macroDensity * microBands * cassiniFactor * enckeFactor;
                }

                // Campionamento opzionale di texture esterna (es. Saturn_Ring.png)
                if (_TextureContribution > 0.01)
                {
                    float2 texCoord = float2(saturate(r), 0.5);
                    half4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, texCoord);
                    density = lerp(density, density * texCol.a, _TextureContribution);
                }

                density = saturate(density * _RingDensity);

                // 3. Gradiente di colore radiale fotorealistico
                half4 ringBaseCol = lerp(_InnerColor, _BaseColor, smoothstep(0.0, 0.45, r));
                ringBaseCol = lerp(ringBaseCol, _OuterColor, smoothstep(0.55, 1.0, r));

                // Micro polvere e filigrana di asteroidi (micro-ringlets deterministici ad alta frequenza, stabili ed esenti da aliasing temporale o scalini nell'ombra)
                if (_ParticulateNoise > 0.001)
                {
                    float h1 = sin(r * _NoiseScale * 6.2831853) * 0.5 + 0.5;
                    float h2 = sin(r * _NoiseScale * 2.7182818 * 6.2831853) * 0.5 + 0.5;
                    float harmonicGrain = h1 * 0.6 + h2 * 0.4;
                    float hashG = HashDust(float2(r * _NoiseScale, 37.19));
                    float grain = lerp(harmonicGrain, hashG, 0.25);
                    ringBaseCol.rgb *= lerp(1.0 - _ParticulateNoise * 0.18, 1.0 + _ParticulateNoise * 0.18, grain);
                }

                // 4. Illuminazione solare e scattering avanzato
                float3 lightDir = _SunDirection.xyz;
                float3 sunColor = float3(1.0, 1.0, 1.0);
                Light mainLight = GetMainLight();

                // Se la stella 3D finita e attiva (_StarPosition.w > 0.5), calcola la direzione locale fragment -> stella
                if (_StarPosition.w > 0.5)
                {
                    float3 toStar = _StarPosition.xyz - input.positionWS;
                    float toStarLenSq = dot(toStar, toStar);
                    if (toStarLenSq > 0.001)
                    {
                        lightDir = toStar * rsqrt(toStarLenSq);
                    }
                    if (length(mainLight.color) > 0.001)
                    {
                        sunColor = mainLight.color;
                    }
                }
                else if (dot(lightDir, lightDir) < 0.001)
                {
                    // In URP GetMainLight().direction punta verso la sorgente luminosa (il sole)
                    lightDir = mainLight.direction;
                    sunColor = mainLight.color;
                }
                else
                {
                    lightDir = normalize(lightDir);
                    if (length(mainLight.color) > 0.001)
                    {
                        sunColor = mainLight.color;
                    }
                }

                // Entrambi i lati dell'anello ricevono luce (trasmissione ottica su disco sottile)
                float3 normalW = normalize(input.normalWS);
                float NdotL = abs(dot(normalW, lightDir));
                float directLight = (NdotL * 0.75 + 0.25) * _SunIntensity;

                // Forward Scattering (Mie): Quando guardiamo verso il sole attraverso gli anelli,
                // le particelle di ghiaccio e roccia forward-scatterano una luce brillante!
                float forwardScatterCos = saturate(dot(-input.viewDirWS, lightDir));
                float forwardScatter = pow(forwardScatterCos, _ForwardScatterExponent) * _ForwardScatterStrength;
                float3 scatterLight = _ForwardScatterTint.rgb * sunColor * forwardScatter;

                // 5. Proiezione Ombra Planetaria sugli Anelli (Cast Shadow Cone / Cylinder)
                float shadowFactor = 1.0;
                if (_ShadowEnabled > 0.5)
                {
                    float pRad = max(0.01, _PlanetRadius);
                    float softness = max(0.001, _ShadowSoftness * pRad);

                    if (_StarPosition.w > 0.5)
                    {
                        // Cono d'ombra rigoroso da sorgente stellare 3D a distanza finita
                        // Formulazione vettoriale ortogonale stabile ad altissima precisione (zero cancellazione numerica float32)
                        float3 ray = input.positionWS - _StarPosition.xyz;
                        float rayLen = length(ray);
                        if (rayLen > 0.001)
                        {
                            float3 rayDir = ray / rayLen;
                            float3 toRing = input.positionWS - _PlanetPosition.xyz;
                            float t = dot(toRing, rayDir);

                            // Il pianeta si trova tra la stella e il punto dell'anello
                            if (t > 0.0 && t < rayLen)
                            {
                                float3 perp = toRing - t * rayDir;
                                float distSq = dot(perp, perp);
                                float dist = sqrt(distSq);
                                shadowFactor = smoothstep(pRad - softness, pRad + softness, dist);
                            }
                        }
                    }
                    else
                    {
                        // Cilindro d'ombra rigoroso da luce parallela (direzionale ad infinita distanza)
                        // Formulazione ortogonale: dot(toCenter, toCenter) - (t * t) priva di quantizzazione
                        float3 toCenter = _PlanetPosition.xyz - input.positionWS;
                        float t = dot(toCenter, lightDir);

                        // Il pianeta si trova tra il punto dell'anello e la sorgente di luce
                        if (t > 0.0)
                        {
                            float3 perp = toCenter - t * lightDir;
                            float distSq = dot(perp, perp); // dot(toCenter, toCenter) - (t * t)
                            float dist = sqrt(distSq);
                            shadowFactor = smoothstep(pRad - softness, pRad + softness, dist);
                        }
                    }
                }

                // 6. Composizione finale luce/ombra (illuminazione fisica priva di double-attenuation)
                float directFactor = directLight * shadowFactor;
                float3 litDirect = ringBaseCol.rgb * (directFactor * sunColor) + (scatterLight * shadowFactor);
                float3 ambientTerm = ringBaseCol.rgb * _AmbientIntensity + _ShadowColor.rgb * (1.0 - shadowFactor);
                float3 finalColor = litDirect + ambientTerm;

                float finalAlpha = saturate(density * boundaryAlpha * ringBaseCol.a);

                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
