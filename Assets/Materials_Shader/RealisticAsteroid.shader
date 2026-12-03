Shader "Aetheris/RealisticAsteroid"
{
    Properties
    {
        [Header(Surface Textures)]
        [MainTexture] _BaseMap ("Albedo Map (Matte Regolith)", 2D) = "white" {}
        [MainColor] _BaseColor ("Rock Tint (Matte)", Color) = (0.58, 0.57, 0.55, 1.0)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 0.95
        _OcclusionMap ("Occlusion & Cavity Map", 2D) = "white" {}
        _OcclusionStrength ("Cavity Depth", Range(0.0, 1.5)) = 0.90

        [Header(Realistic Deep Space Chiaroscuro)]
        _SunDirection ("Sun Direction (Auto if 0)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _SunIntensity ("Sun Light Intensity", Range(0.5, 4.0)) = 2.4
        _NightAmbient ("Deep Space Starlight Fill", Range(0.01, 0.20)) = 0.04
        _RegolithScatter ("Regolith Backscatter (Lunar Law)", Range(0.0, 1.0)) = 0.70

        [Header(Golden Asteroid Bonus Mode)]
        _IsGolden ("Is Golden Asteroid (0=No 1=Yes)", Float) = 0.0
        _GoldColor ("Gold Vein Color", Color) = (1.0, 0.78, 0.18, 1.0)
        _GoldGlow ("Gold Emissive Glow", Range(0.0, 5.0)) = 2.8
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite On
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "ForwardLitAsteroid"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float3 positionWS   : TEXCOORD2;
                float3 viewDirWS    : TEXCOORD3;
                float3 tangentWS    : TEXCOORD4;
                float3 bitangentWS  : TEXCOORD5;
                float4 color        : TEXCOORD6;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_OcclusionMap);
            SAMPLER(sampler_OcclusionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float _OcclusionStrength;
                float4 _SunDirection;
                float _SunIntensity;
                float _NightAmbient;
                float _RegolithScatter;
                float _IsGolden;
                float4 _GoldColor;
                float _GoldGlow;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.positionWS = vertexInput.positionWS;
                output.viewDirWS = _WorldSpaceCameraPos.xyz - vertexInput.positionWS;
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;
                output.color = input.color;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 geomNormalWS = normalize(input.normalWS);
                float3 normalWS = geomNormalWS;
                float3 viewDirWS = SafeNormalize(input.viewDirWS);

                // Normal Mapping per micro-rilievo roccioso naturale
                if (_BumpScale > 0.001)
                {
                    float4 bumpSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv);
                    float3 normalTS = UnpackNormalScale(bumpSample, _BumpScale);
                    float3x3 tangentToWorld = float3x3(input.tangentWS, input.bitangentWS, geomNormalWS);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tangentToWorld));
                }

                // 1. Direzione luce solare ad alto contrasto
                float3 lightDir;
                float3 lightColor = float3(1.0, 0.98, 0.95);

                if (length(_SunDirection.xyz) > 0.01)
                {
                    lightDir = normalize(_SunDirection.xyz);
                }
                else
                {
                    Light mainLight = GetMainLight();
                    if (length(mainLight.direction) > 0.01)
                    {
                        lightDir = SafeNormalize(mainLight.direction);
                        lightColor = mainLight.color;
                    }
                    else
                    {
                        // Fallback direzione lungo asse Z se nessuna luce e definita
                        lightDir = float3(0.0, 0.0, 1.0);
                    }
                }
                lightColor *= _SunIntensity;

                // 2. Campionamento Albedo e Cavita' (Occlusione Ambientale)
                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 albedo = albedoTex.rgb * _BaseColor.rgb;

                float4 occTex = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv);
                float cavityOcclusion = lerp(1.0, occTex.r * occTex.r, _OcclusionStrength);

                // 3. Chiaroscuro Solare e Volumetria Astronomica
                float NdotL_raw = dot(normalWS, lightDir);
                float NdotL = saturate(NdotL_raw);
                float NdotV = saturate(dot(normalWS, viewDirWS));

                // Dispersione regolite spaziale (Lommel-Seeliger) per pietra minerale opaca
                float lommelSeeliger = NdotL / max(NdotL + NdotV, 0.001);
                float regolithDiffuse = lerp(NdotL, lommelSeeliger, _RegolithScatter * 0.70);

                // Terminatore solare deciso: nel vuoto non c'è atmosfera a rimbalzare la luce,
                // quindi le creste rocciose e i bordi dei crateri creano ombre nette e drammatiche
                float terminatorMask = saturate((NdotL_raw + 0.04) / 0.22);
                float directSun = regolithDiffuse * terminatorMask;

                // Sottile scintillio minerale microscopico sulle creste esposte (dielettrico opaco)
                float3 halfDir = normalize(lightDir + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float rockGlint = pow(NdotH, 32.0) * directSun * 0.15;

                // Diffusione a bordo / rim per retroilluminazione solare
                float backLightFactor = saturate(dot(-lightDir, viewDirWS));
                float regolithRim = pow(1.0 - NdotV, 3.0) * backLightFactor * _RegolithScatter * 0.8;

                // 4. Modalita' Asteroide Dorato (bonus game loop)
                float3 emissive = float3(0.0, 0.0, 0.0);
                if (_IsGolden > 0.5)
                {
                    float vein = saturate(occTex.g * 1.6);
                    albedo = lerp(albedo, _GoldColor.rgb * 1.25, 0.82);
                    emissive = _GoldColor.rgb * (_GoldGlow * (0.35 + 0.65 * vein));
                }

                // 5. Composizione Chiaroscuro ad Alto Contrasto (> 50:1)
                // - Parte in luce: luce solare minerale opaca ad alta intensità con ombre di cavità nei crateri
                float3 litPart = albedo * lightColor * (directSun + regolithRim + rockGlint) * (0.35 + 0.65 * cavityOcclusion);

                // - Parte in ombra: starlight fill fredda cosmica che delinea nettamente la silhouette
                // e le cavità dei crateri contro il vuoto nero dello spazio, con contrasto profondo e realistico
                float3 starlightColor = float3(0.035, 0.040, 0.055) * (_NightAmbient * 22.0);
                float3 shadowPart = albedo * starlightColor * cavityOcclusion;

                float3 finalColor = litPart + shadowPart + emissive;
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
