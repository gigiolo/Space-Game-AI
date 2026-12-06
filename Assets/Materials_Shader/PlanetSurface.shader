Shader "Aetheris/PlanetSurface"
{
    Properties
    {
        [Header(Surface Textures)]
        [MainTexture] _BaseMap ("Albedo Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.0

        [Header(Lighting)]
        _SunDirection ("Sun Direction (Auto)", Vector) = (0, 0, 0, 0)
        _PlanetPosition ("Planet Center (Auto)", Vector) = (0, 0, 0, 0)
        _TerminatorBias ("Day/Night Shift", Range(-0.3, 0.3)) = -0.05
        _TerminatorSoftness ("Terminator Softness", Range(0.05, 0.8)) = 0.35
        _NightAmbient ("Night Ambient", Range(0.0, 0.15)) = 0.02
        _SunIntensity ("Sun Lighting Intensity", Range(0.5, 2.0)) = 1.0

        [Header(Atmospheric Limb Haze)]
        _HazeColor ("Day Haze Color (Auto)", Color) = (0.35, 0.65, 1.0, 1.0)
        _HazeSunsetColor ("Sunset Haze Color (Auto)", Color) = (1.0, 0.45, 0.2, 1.0)
        _HazeIntensity ("Limb Haze Intensity", Range(0.0, 1.0)) = 0.65
        _HazePower ("Limb Haze Fresnel Exponent", Range(1.0, 8.0)) = 2.8
        _HazeSunsetIntensity ("Sunset Glow on Haze", Range(0.0, 2.0)) = 1.2

        [Header(Cloud Shadows)]
        _CloudMap ("Cloud Texture for Shadows", 2D) = "black" {}
        _CloudShadowIntensity ("Cloud Shadow Intensity", Range(0.0, 1.0)) = 0.45
        _CloudShadowOffset ("Cloud Shadow Sun Offset", Range(0.0, 0.05)) = 0.012
        _CloudShadowCoverage ("Cloud Shadow Coverage", Range(0.0, 1.0)) = 0.5
        _CloudRotationOffset ("Cloud Rotation U Offset (Auto)", Float) = 0.0

        [Header(Specular Glint)]
        [Toggle] _HasSpecular ("Enable Specular Glint", Float) = 0
        _SpecularMask ("Specular / Ocean Mask", 2D) = "white" {}
        _SpecularIntensity ("Specular Glint Intensity", Range(0.0, 5.0)) = 1.8
        _SpecularSmoothness ("Specular Smoothness", Range(0.1, 0.99)) = 0.93
        _SpecularColor ("Specular Tint", Color) = (1.0, 0.98, 0.95, 1.0)
        _SpecularMaskMode ("Mask Mode (0=Direct, 1=BiomeMask, 2=Auto)", Float) = 1
        _OceanMinThreshold ("Ocean Min Threshold (BiomeMask)", Float) = 0.2
        _OceanMaxThreshold ("Ocean Max Threshold (BiomeMask)", Float) = 0.55

        [Header(Close Up High Definition Detail)]
        _PlanetRadius ("Planet Radius (Auto)", Float) = 1.0
        _IsGasGiant ("Is Gas Giant (Auto)", Float) = 0.0
        _DetailIntensity ("Close-Up HD Detail Intensity", Range(0.0, 1.0)) = 0.12
        _DetailRelief ("Close-Up Relief Shading", Range(0.0, 1.0)) = 0.08
        _TextureSharpness ("Close-Up Texture Sharpening", Range(0.0, 1.5)) = 0.30
        _TurbulenceWarp ("Gas Giant Micro-Turbulence", Range(0.0, 0.01)) = 0.0020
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
            Name "ForwardLitSurface"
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
                float3 positionOS   : TEXCOORD6;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_CloudMap);
            SAMPLER(sampler_CloudMap);

            TEXTURE2D(_SpecularMask);
            SAMPLER(sampler_SpecularMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _BaseColor;
                float _BumpScale;
                float4 _SunDirection;
                float4 _PlanetPosition;
                float _TerminatorBias;
                float _TerminatorSoftness;
                float _NightAmbient;
                float _SunIntensity;
                float4 _HazeColor;
                float4 _HazeSunsetColor;
                float _HazeIntensity;
                float _HazePower;
                float _HazeSunsetIntensity;
                float _CloudShadowIntensity;
                float _CloudShadowOffset;
                float _CloudShadowCoverage;
                float _CloudRotationOffset;
                float _HasSpecular;
                float _SpecularIntensity;
                float _SpecularSmoothness;
                float4 _SpecularColor;
                float _SpecularMaskMode;
                float _OceanMinThreshold;
                float _OceanMaxThreshold;
                float _PlanetRadius;
                float _IsGasGiant;
                float _DetailIntensity;
                float _DetailRelief;
                float _TextureSharpness;
                float _TurbulenceWarp;
            CBUFFER_END

            float FastHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float FastValueNoise3D(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = FastHash31(b + float3(0.0, 0.0, 0.0));
                float n100 = FastHash31(b + float3(1.0, 0.0, 0.0));
                float n010 = FastHash31(b + float3(0.0, 1.0, 0.0));
                float n110 = FastHash31(b + float3(1.0, 1.0, 0.0));
                float n001 = FastHash31(b + float3(0.0, 0.0, 1.0));
                float n101 = FastHash31(b + float3(1.0, 0.0, 1.0));
                float n011 = FastHash31(b + float3(0.0, 1.0, 1.0));
                float n111 = FastHash31(b + float3(1.0, 1.0, 1.0));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z);
            }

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
                output.positionOS = input.positionOS.xyz;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                // Normal Mapping se presente
                if (_BumpScale > 0.001)
                {
                    float4 bumpSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv);
                    float3 normalTS = UnpackNormalScale(bumpSample, _BumpScale);
                    float3x3 tangentToWorld = float3x3(input.tangentWS, input.bitangentWS, normalWS);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tangentToWorld));
                }

                // 1. Determinazione direzione luce solare
                float3 lightDir;
                float3 lightColor = float3(1.0, 1.0, 1.0);
                if (length(_SunDirection.xyz) > 0.01)
                {
                    lightDir = normalize(_SunDirection.xyz);
                }
                else
                {
                    Light mainLight = GetMainLight();
                    lightDir = mainLight.direction;
                    lightColor = mainLight.color;
                }

                // 2. Campionamento Albedo + Dettaglio HD procedurale 3D in primo piano
                float2 texSize = max(_BaseMap_TexelSize.zw, float2(2048.0, 1024.0));
                float2 uvDeriv = fwidth(input.uv * texSize);
                float texelStep = max(uvDeriv.x, uvDeriv.y);
                float magFactor = 1.0 - smoothstep(0.35, 1.45, texelStep);

                float2 sampleUV = input.uv;
                float proceduralDetail = 0.0;
                float reliefHeight = 0.0;

                if (magFactor > 0.005)
                {
                    float lenOS = length(input.positionOS);
                    float3 p = (lenOS > 1e-4) ? (input.positionOS / lenOS) : float3(0.0, 1.0, 0.0);
                    float radiusScale = max(1.0, _PlanetRadius);
                    float3 pDetail = (_IsGasGiant > 0.5) ? (p * float3(1.0, 2.35, 1.0)) : p;

                    float n1 = FastValueNoise3D(pDetail * (14.0 * radiusScale) + float3(3.1, 7.4, 1.9)) - 0.5;
                    float n2 = FastValueNoise3D(pDetail * (36.0 * radiusScale) + float3(19.7, 2.3, 11.5)) - 0.5;
                    float n3 = FastValueNoise3D(pDetail * (84.0 * radiusScale) + float3(41.2, 13.8, 5.4)) - 0.5;

                    proceduralDetail = (n1 * 0.55 + n2 * 0.30 + n3 * 0.15);
                    reliefHeight = (n1 * 0.65 + n2 * 0.35);

                    if (_IsGasGiant > 0.5 && _TurbulenceWarp > 0.0001)
                    {
                        float warpAmp = _TurbulenceWarp * magFactor;
                        float2 flowOffset = float2(n1 * 0.65 + n2 * 0.35, (n2 * 0.7 + n3 * 0.3) * 0.45) * warpAmp;
                        sampleUV.x += flowOffset.x;
                        sampleUV.y = clamp(sampleUV.y + flowOffset.y, 0.001, 0.999);
                    }
                }

                float rawDetailSlope = (ddx(reliefHeight) + ddy(reliefHeight)) * 8.0;
                float safeDetailSlope = (rawDetailSlope >= -100.0 && rawDetailSlope <= 100.0)
                    ? clamp(rawDetailSlope, -0.20, 0.20)
                    : 0.0;
                float detailSlope = safeDetailSlope * (_DetailRelief * smoothstep(0.05, 0.25, magFactor));

                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUV);
                float3 surfaceAlbedo = albedoTex.rgb;

                if (magFactor > 0.005)
                {
                    if (_TextureSharpness > 0.001)
                    {
                        float2 duv = (_BaseMap_TexelSize.x > 0.0) ? _BaseMap_TexelSize.xy : float2(1.0 / 4096.0, 1.0 / 2048.0);
                        float3 nUp    = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, sampleUV + float2(0.0, duv.y), 0).rgb;
                        float3 nDown  = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, sampleUV - float2(0.0, duv.y), 0).rgb;
                        float3 nRight = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, sampleUV + float2(duv.x, 0.0), 0).rgb;
                        float3 nLeft  = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, sampleUV - float2(duv.x, 0.0), 0).rgb;
                        float3 blurAvg = (nUp + nDown + nRight + nLeft) * 0.25;
                        surfaceAlbedo = saturate(surfaceAlbedo + (surfaceAlbedo - blurAvg) * (_TextureSharpness * magFactor));
                    }

                    surfaceAlbedo = saturate(surfaceAlbedo * (1.0 + proceduralDetail * (_DetailIntensity * magFactor)));
                }

                surfaceAlbedo *= _BaseColor.rgb;

                // 3. Diffusione solare e terminatore giorno/notte
                float NdotL = dot(normalWS, lightDir) + detailSlope * 0.25;
                float dayFactor = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // 4. Ombra proiettata dalle nuvole sul terreno (Fake Cloud Shadows)
                float shadowFactor = 1.0;
                if (_CloudShadowIntensity > 0.001)
                {
                    // Proiezione offset dell'ombra in base all'inclinazione del sole
                    float LdotT = dot(lightDir, input.tangentWS);
                    float LdotB = dot(lightDir, input.bitangentWS);
                    float2 sunShadowOffset = float2(LdotT, LdotB) * _CloudShadowOffset;

                    // Coordinate UV sincronizzate con la rotazione delle nuvole
                    float2 cloudUV = input.uv;
                    cloudUV.x -= _CloudRotationOffset;
                    cloudUV += sunShadowOffset;

                    half4 cloudSample = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cloudUV);
                    half rawDensity = (cloudSample.a < 0.99) ? cloudSample.a : cloudSample.r;
                    half minThresh = saturate(1.0 - _CloudShadowCoverage * 1.5);
                    half shapedCloud = smoothstep(minThresh, 1.0, rawDensity);

                    shadowFactor = 1.0 - saturate(shapedCloud * _CloudShadowIntensity * dayFactor);
                }

                float diffuse = saturate(NdotL) * dayFactor * _SunIntensity * shadowFactor;

                // Luce diretta + ambient notturno morbido
                float3 litSurface = surfaceAlbedo * (lightColor * diffuse + _NightAmbient);

                // 5. Riflesso Speculare Solare (Specular Glint su Oceani / Ghiaccio)
                float3 specularHighlight = float3(0, 0, 0);
                if (_HasSpecular > 0.5 && _SpecularIntensity > 0.001)
                {
                    float waterMask = 0.0;
                    if (_SpecularMaskMode < 0.5) // Mode 0: Maschera diretta (Texture grayscale)
                    {
                        half4 sMask = SAMPLE_TEXTURE2D(_SpecularMask, sampler_SpecularMask, input.uv);
                        waterMask = sMask.r;
                    }
                    else if (_SpecularMaskMode < 1.5) // Mode 1: BiomeMask (Zona oceano tra Min e Max)
                    {
                        half4 bMask = SAMPLE_TEXTURE2D(_SpecularMask, sampler_SpecularMask, input.uv);
                        float maskVal = bMask.r;
                        float aboveMin = smoothstep(_OceanMinThreshold - 0.03, _OceanMinThreshold + 0.03, maskVal);
                        float belowMax = 1.0 - smoothstep(_OceanMaxThreshold - 0.03, _OceanMaxThreshold + 0.03, maskVal);
                        waterMask = saturate(aboveMin * belowMax);
                    }
                    else // Mode 2: Auto-detection (Pelagia waterworld o Cryothea iceworld)
                    {
                        float isBlueWater = saturate((surfaceAlbedo.b - max(surfaceAlbedo.r, surfaceAlbedo.g * 0.85)) * 3.5);
                        float isIce = saturate((surfaceAlbedo.r + surfaceAlbedo.g + surfaceAlbedo.b - 1.8) * 1.5);
                        waterMask = saturate(isBlueWater + isIce);
                    }

                    if (waterMask > 0.001)
                    {
                        // Blinn-Phong Specular con half-vector SafeNormalize
                        float3 halfDir = SafeNormalize(lightDir + viewDirWS);
                        float NdotH = saturate(dot(normalWS, halfDir));

                        // Conversione esponente speculare
                        float specPower = exp2(10.0 * _SpecularSmoothness + 1.0);
                        float specTerm = pow(NdotH, specPower);

                        // Schlick Fresnel per liquidi (F0 ~ 0.02)
                        float VdotH = saturate(dot(viewDirWS, halfDir));
                        float oceanFresnel = 0.02 + 0.98 * pow(1.0 - VdotH, 5.0);

                        // Normalizzazione energetica speculare
                        float specNorm = (specPower + 2.0) / 8.0;

                        // Riflesso solare modulato da ombra nuvole, giorno/notte e maschera acqua
                        float glint = specTerm * specNorm * oceanFresnel * waterMask * _SpecularIntensity * shadowFactor * dayFactor;
                        specularHighlight = _SpecularColor.rgb * lightColor * glint;
                    }
                }

                litSurface += specularHighlight;

                // 6. Foschia Atmosferica sul Bordo (Atmospheric Limb Haze / Aerial Perspective)
                if (_HazeIntensity > 0.001)
                {
                    // Curvatura Fresnel radente al bordo (NdotV -> 0 all'orizzonte)
                    float NdotV = saturate(dot(normalWS, viewDirWS));
                    float limbFactor = pow(1.0 - NdotV, _HazePower);
                    // Raggiunge la fusione totale all'orizzonte per eliminare lo stacco netto con l'atmosfera
                    float hazeWeight = saturate(limbFactor * (_HazeIntensity * 1.25));

                    // Scattering tramonto lungo il terminatore
                    float twilightRange = smoothstep(-0.15, 0.20, NdotL) * (1.0 - smoothstep(0.12, 0.60, NdotL));
                    float3 currentHazeColor = lerp(_HazeColor.rgb, _HazeSunsetColor.rgb, saturate(twilightRange * _HazeSunsetIntensity));

                    // La foschia viene illuminata dal sole; sul lato notte sfuma nell'oscurita naturale
                    float3 litHaze = currentHazeColor * (dayFactor * _SunIntensity + _NightAmbient * 0.5);

                    // Fusione progressiva della superficie nella foschia atmosferica
                    litSurface = lerp(litSurface, litHaze, hazeWeight * dayFactor);
                }

                // Protezione anti-NaN / anti-Inf / valori negativi
                litSurface.r = (litSurface.r >= 0.0 && litSurface.r <= 64.0) ? litSurface.r : 0.0;
                litSurface.g = (litSurface.g >= 0.0 && litSurface.g <= 64.0) ? litSurface.g : 0.0;
                litSurface.b = (litSurface.b >= 0.0 && litSurface.b <= 64.0) ? litSurface.b : 0.0;

                return half4(litSurface, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
