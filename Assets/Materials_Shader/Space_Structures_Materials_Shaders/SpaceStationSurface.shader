Shader "Aetheris/SpaceStationSurface"
{
    Properties
    {
        [Header(Surface Textures)]
        [MainTexture] _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color Tint", Color) = (0.75, 0.75, 0.75, 1.0)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 0.35
        _MaskMap ("Mask Map (R:Met, G:AO, B:Det, A:Smooth)", 2D) = "white" {}
        
        [Header(Matte Aerospace PBR)]
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.15
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.25
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        _DeepSpaceAmbient ("Deep Space Ambient Floor", Range(0.0, 0.2)) = 0.02

        [Header(Planetshine Secondary Bounce)]
        _PlanetDirection ("Planet Direction (World)", Vector) = (0, -1, 0, 0)
        _PlanetBounceColor ("Planet Bounce Color", Color) = (0.35, 0.28, 0.22, 1.0)
        _PlanetBounceIntensity ("Planet Bounce Intensity", Range(0.0, 1.0)) = 0.18

        [Header(Subtle Silhouette Rim)]
        _RimColor ("Rim Light Color", Color) = (0.75, 0.78, 0.82, 1.0)
        _RimPower ("Rim Fresnel Power", Range(1.0, 10.0)) = 5.5
        _RimIntensity ("Rim Intensity", Range(0.0, 1.0)) = 0.20

        [Header(Night Side Silhouette Rim)]
        [HDR] _NightRimColor ("Night Rim Color", Color) = (0.35, 0.65, 1.0, 1.0)
        _NightRimPower ("Night Rim Fresnel Power", Range(1.0, 10.0)) = 3.5
        _NightRimIntensity ("Night Rim Intensity", Range(0.0, 2.0)) = 0.45
        _NightRimFloor ("Night Rim Min Floor", Range(0.0, 1.0)) = 0.45

        [Header(Edge Highlight)]
        [HDR] _EdgeMaskColor ("Edge Mask Color", Color) = (0.55, 0.80, 1.0, 1.0)
        _EdgeMaskIntensity ("Edge Mask Intensity", Range(0.0, 3.0)) = 0.0
        _EdgeMaskContrast ("Edge Mask Contrast", Range(0.5, 5.0)) = 1.5
        _EdgeMaskRimBoost ("Edge Mask Grazing Boost", Range(0.0, 1.0)) = 0.5

        [Header(Emission)]
        _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Fade Transparency)]
        _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        _FadeGlowIntensity ("Fade Glow Intensity", Float) = 0.0
        [HDR] _FadeGlowColor ("Fade Glow Color", Color) = (0.0, 0.85, 1.0, 1.0)

        [Header(Hologram Mode)]
        _HologramBlend ("Hologram Blend", Range(0.0, 1.0)) = 0.0
        [HDR] _HologramColor ("Hologram Color", Color) = (0.0, 0.85, 1.0, 1.0)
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
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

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
                float3 geomNormalWS : TEXCOORD6;
                float3 positionOS   : TEXCOORD7;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DeepSpaceAmbient;
                float4 _PlanetDirection;
                float4 _PlanetBounceColor;
                float _PlanetBounceIntensity;
                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float4 _NightRimColor;
                float _NightRimPower;
                float _NightRimIntensity;
                float _NightRimFloor;
                float4 _EdgeMaskColor;
                float _EdgeMaskIntensity;
                float _EdgeMaskContrast;
                float _EdgeMaskRimBoost;
                float4 _EmissionColor;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                float4 _FadeGlowColor;
                float _HologramBlend;
                float4 _HologramColor;
            CBUFFER_END

            // Tabella di dithering 8x8 (64 livelli di sfumatura senza problemi di depth-sorting)
            static const float dither8x8[64] = {
                 0.0/64.0, 32.0/64.0,  8.0/64.0, 40.0/64.0,  2.0/64.0, 34.0/64.0, 10.0/64.0, 42.0/64.0,
                48.0/64.0, 16.0/64.0, 56.0/64.0, 24.0/64.0, 50.0/64.0, 18.0/64.0, 58.0/64.0, 26.0/64.0,
                12.0/64.0, 44.0/64.0,  4.0/64.0, 36.0/64.0, 14.0/64.0, 46.0/64.0,  6.0/64.0, 38.0/64.0,
                60.0/64.0, 28.0/64.0, 52.0/64.0, 20.0/64.0, 62.0/64.0, 30.0/64.0, 54.0/64.0, 22.0/64.0,
                 3.0/64.0, 35.0/64.0, 11.0/64.0, 43.0/64.0,  1.0/64.0, 33.0/64.0,  9.0/64.0, 41.0/64.0,
                51.0/64.0, 19.0/64.0, 59.0/64.0, 27.0/64.0, 49.0/64.0, 17.0/64.0, 57.0/64.0, 25.0/64.0,
                15.0/64.0, 47.0/64.0,  7.0/64.0, 39.0/64.0, 13.0/64.0, 45.0/64.0,  5.0/64.0, 37.0/64.0,
                63.0/64.0, 31.0/64.0, 55.0/64.0, 23.0/64.0, 61.0/64.0, 29.0/64.0, 53.0/64.0, 21.0/64.0
            };

            void ApplyDitherFade(float4 positionCS)
            {
                if (_FadeAlpha >= 0.999) return;
                if (_FadeAlpha <= 0.001) clip(-1.0);

                uint2 pixelPos = uint2(positionCS.xy) % 8;
                float threshold = dither8x8[pixelPos.y * 8 + pixelPos.x];
                clip(_FadeAlpha - threshold);
            }

            float HoloHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float HoloNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = HoloHash31(i + float3(0, 0, 0));
                float n100 = HoloHash31(i + float3(1, 0, 0));
                float n010 = HoloHash31(i + float3(0, 1, 0));
                float n110 = HoloHash31(i + float3(1, 1, 0));
                float n001 = HoloHash31(i + float3(0, 0, 1));
                float n101 = HoloHash31(i + float3(1, 0, 1));
                float n011 = HoloHash31(i + float3(0, 1, 1));
                float n111 = HoloHash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.geomNormalWS = normalInput.normalWS; // True geometric normal for silhouette rim
                output.positionWS = vertexInput.positionWS;
                output.viewDirWS = GetWorldSpaceViewDir(vertexInput.positionWS);
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;
                output.positionOS = input.positionOS.xyz;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);

                float3 normalWS = normalize(input.normalWS);
                float3 geomNormalWS = normalize(input.geomNormalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                // Normal Mapping (micro-relief only)
                if (_BumpScale > 0.001)
                {
                    float4 bumpSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv);
                    float3 normalTS = UnpackNormalScale(bumpSample, _BumpScale);
                    float3x3 tangentToWorld = float3x3(input.tangentWS, input.bitangentWS, normalWS);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tangentToWorld));
                }

                // Albedo sample
                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 surfaceAlbedo = albedoTex.rgb * _BaseColor.rgb;

                // Mask map (R=Metallic, G=AO, B=Detail, A=Smoothness)
                float4 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
                float metallic = maskSample.r * _Metallic;
                float ao = lerp(1.0, maskSample.g, _OcclusionStrength);
                float smoothness = maskSample.a * _Smoothness;

                // 1. Direct Sun Light (Main Directional Light)
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float3 lightColor = mainLight.color;

                float NdotL = saturate(dot(normalWS, lightDir));
                float shadowAtten = mainLight.shadowAttenuation;
                float directDiffuse = NdotL * shadowAtten;

                // Specular highlight (soft matte GGX approximation)
                float3 halfDir = SafeNormalize(lightDir + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float specPower = exp2(8.0 * smoothness + 1.0); // Soft, diffuse specular
                float specNorm = (specPower + 8.0) / (8.0 * 3.14159265);
                float spec = pow(NdotH, specPower) * specNorm * NdotL * shadowAtten;

                // Specular color
                float3 f0 = lerp(float3(0.04, 0.04, 0.04), surfaceAlbedo, metallic);
                float3 directSpecular = spec * lightColor * f0 * ao;

                // 2. Planetshine (Gentle, soft ambient bounce from planet)
                float3 planetDir = normalize(_PlanetDirection.xyz);
                if (dot(planetDir, planetDir) < 0.1)
                {
                    planetDir = float3(0.0, -1.0, 0.0);
                }
                float planetDot = saturate(dot(normalWS, -planetDir) * 0.5 + 0.5); // Soft wrap
                float3 planetLight = _PlanetBounceColor.rgb * (planetDot * _PlanetBounceIntensity);

                // 3. Deep Space Floor Ambient
                float3 spaceAmbient = float3(_DeepSpaceAmbient, _DeepSpaceAmbient, _DeepSpaceAmbient);

                // Total Diffuse (attenuated by AO)
                float3 totalDiffuse = surfaceAlbedo * ((lightColor * directDiffuse) + planetLight + spaceAmbient) * ao;

                // 4. Silhouette Rim Lighting (Day + Night Side)
                // Crucial: uses geomNormalWS (vertex normal) so panel seams NEVER glow!
                float geomNdotV = saturate(dot(geomNormalWS, viewDirWS));
                float oneMinusNdotV = max(0.0001, 1.0 - geomNdotV);
                float fresnel = pow(oneMinusNdotV, _RimPower);
                // Day rim is physically grounded: attenuated by light environment and AO
                float rimLightFactor = saturate(NdotL * 0.6 + 0.4);
                float3 dayRim = _RimColor.rgb * (fresnel * _RimIntensity * rimLightFactor * ao);

                // Night-side rim: keeps silhouette readable against deep space even in shadow
                float nightMask = saturate(1.0 - NdotL);
                float nightWeight = lerp(_NightRimFloor, 1.0, nightMask);
                float nightFresnel = pow(oneMinusNdotV, _NightRimPower);
                float3 nightRim = _NightRimColor.rgb * (nightFresnel * _NightRimIntensity * nightWeight * lerp(0.5, 1.0, ao));

                float3 rimLighting = dayRim + nightRim;

                // 5. Edge Highlight from MaskMap.B (Detail/Edge channel)
                float edgeMask = pow(saturate(maskSample.b), _EdgeMaskContrast);
                float edgeRimFactor = lerp(1.0, 1.0 + (1.0 - geomNdotV) * 2.0, _EdgeMaskRimBoost);
                float3 edgeGlow = _EdgeMaskColor.rgb * (edgeMask * _EdgeMaskIntensity * edgeRimFactor);

                // 6. Emission
                float4 emissiveTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv);
                float3 emission = emissiveTex.rgb * _EmissionColor.rgb;

                // Final color assembly
                float3 finalColor = totalDiffuse + directSpecular + rimLighting + edgeGlow + emission;

                // Hologram Mode: iridescent cyan tint + bright Fresnel rim glow + progressive 3D dissolve into solid texture
                if (_HologramBlend > 0.001)
                {
                    float holoFresnel = pow(oneMinusNdotV, 2.0);
                    float scanline = sin(input.positionWS.y * 25.0 + _Time.y * 5.0) * 0.15 + 0.85;
                    float3 holoTint = _HologramColor.rgb * (surfaceAlbedo * 0.45 + 0.25);
                    float3 holoGlow = _HologramColor.rgb * (holoFresnel * 1.8 + 0.35) * scanline;
                    float3 holoFinal = holoTint + holoGlow;

                    float materialize = 1.0 - saturate(_HologramBlend);
                    float noiseVal = HoloNoise3D(input.positionOS * 3.5) * 0.7 + HoloNoise3D(input.positionOS * 11.0) * 0.3;
                    float edgeWidth = 0.22;
                    float dissolveThreshold = materialize * (1.0 + edgeWidth * 2.0) - edgeWidth;
                    float solidMask = smoothstep(noiseVal - edgeWidth, noiseVal + edgeWidth, dissolveThreshold);
                    float holoEdgeGlow = solidMask * (1.0 - solidMask) * 4.0;

                    float holoFactor = saturate(lerp(1.0 - solidMask, saturate(_HologramBlend), 0.35));
                    finalColor = lerp(finalColor, holoFinal, holoFactor);
                    finalColor += _HologramColor.rgb * (holoEdgeGlow * 0.65);
                }

                if (_FadeGlowIntensity > 0.001 && _FadeAlpha > 0.001 && _FadeAlpha < 0.999)
                {
                    float pulse = sin(_FadeAlpha * 3.14159265);
                    finalColor += _FadeGlowColor.rgb * (_FadeGlowIntensity * pulse);
                }

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DeepSpaceAmbient;
                float4 _PlanetDirection;
                float4 _PlanetBounceColor;
                float _PlanetBounceIntensity;
                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float4 _NightRimColor;
                float _NightRimPower;
                float _NightRimIntensity;
                float _NightRimFloor;
                float4 _EdgeMaskColor;
                float _EdgeMaskIntensity;
                float _EdgeMaskContrast;
                float _EdgeMaskRimBoost;
                float4 _EmissionColor;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                float4 _FadeGlowColor;
                float _HologramBlend;
                float4 _HologramColor;
            CBUFFER_END

            float4 CustomGetShadowPositionHClip(float3 positionOS, float3 normalWS)
            {
                float3 positionWS = TransformObjectToWorld(positionOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            static const float dither8x8[64] = {
                 0.0/64.0, 32.0/64.0,  8.0/64.0, 40.0/64.0,  2.0/64.0, 34.0/64.0, 10.0/64.0, 42.0/64.0,
                48.0/64.0, 16.0/64.0, 56.0/64.0, 24.0/64.0, 50.0/64.0, 18.0/64.0, 58.0/64.0, 26.0/64.0,
                12.0/64.0, 44.0/64.0,  4.0/64.0, 36.0/64.0, 14.0/64.0, 46.0/64.0,  6.0/64.0, 38.0/64.0,
                60.0/64.0, 28.0/64.0, 52.0/64.0, 20.0/64.0, 62.0/64.0, 30.0/64.0, 54.0/64.0, 22.0/64.0,
                 3.0/64.0, 35.0/64.0, 11.0/64.0, 43.0/64.0,  1.0/64.0, 33.0/64.0,  9.0/64.0, 41.0/64.0,
                51.0/64.0, 19.0/64.0, 59.0/64.0, 27.0/64.0, 49.0/64.0, 17.0/64.0, 57.0/64.0, 25.0/64.0,
                15.0/64.0, 47.0/64.0,  7.0/64.0, 39.0/64.0, 13.0/64.0, 45.0/64.0,  5.0/64.0, 37.0/64.0,
                63.0/64.0, 31.0/64.0, 55.0/64.0, 23.0/64.0, 61.0/64.0, 29.0/64.0, 53.0/64.0, 21.0/64.0
            };

            void ApplyDitherFade(float4 positionCS)
            {
                if (_FadeAlpha >= 0.999) return;
                if (_FadeAlpha <= 0.001) clip(-1.0);

                uint2 pixelPos = uint2(positionCS.xy) % 8;
                float threshold = dither8x8[pixelPos.y * 8 + pixelPos.x];
                clip(_FadeAlpha - threshold);
            }

            float HoloHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float HoloNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = HoloHash31(i + float3(0, 0, 0));
                float n100 = HoloHash31(i + float3(1, 0, 0));
                float n010 = HoloHash31(i + float3(0, 1, 0));
                float n110 = HoloHash31(i + float3(1, 1, 0));
                float n001 = HoloHash31(i + float3(0, 0, 1));
                float n101 = HoloHash31(i + float3(1, 0, 1));
                float n011 = HoloHash31(i + float3(0, 1, 1));
                float n111 = HoloHash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, float4(1,0,0,1));
                output.positionCS = CustomGetShadowPositionHClip(input.positionOS.xyz, normalInput.normalWS);
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DeepSpaceAmbient;
                float4 _PlanetDirection;
                float4 _PlanetBounceColor;
                float _PlanetBounceIntensity;
                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float4 _NightRimColor;
                float _NightRimPower;
                float _NightRimIntensity;
                float _NightRimFloor;
                float4 _EdgeMaskColor;
                float _EdgeMaskIntensity;
                float _EdgeMaskContrast;
                float _EdgeMaskRimBoost;
                float4 _EmissionColor;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                float4 _FadeGlowColor;
                float _HologramBlend;
                float4 _HologramColor;
            CBUFFER_END

            static const float dither8x8[64] = {
                 0.0/64.0, 32.0/64.0,  8.0/64.0, 40.0/64.0,  2.0/64.0, 34.0/64.0, 10.0/64.0, 42.0/64.0,
                48.0/64.0, 16.0/64.0, 56.0/64.0, 24.0/64.0, 50.0/64.0, 18.0/64.0, 58.0/64.0, 26.0/64.0,
                12.0/64.0, 44.0/64.0,  4.0/64.0, 36.0/64.0, 14.0/64.0, 46.0/64.0,  6.0/64.0, 38.0/64.0,
                60.0/64.0, 28.0/64.0, 52.0/64.0, 20.0/64.0, 62.0/64.0, 30.0/64.0, 54.0/64.0, 22.0/64.0,
                 3.0/64.0, 35.0/64.0, 11.0/64.0, 43.0/64.0,  1.0/64.0, 33.0/64.0,  9.0/64.0, 41.0/64.0,
                51.0/64.0, 19.0/64.0, 59.0/64.0, 27.0/64.0, 49.0/64.0, 17.0/64.0, 57.0/64.0, 25.0/64.0,
                15.0/64.0, 47.0/64.0,  7.0/64.0, 39.0/64.0, 13.0/64.0, 45.0/64.0,  5.0/64.0, 37.0/64.0,
                63.0/64.0, 31.0/64.0, 55.0/64.0, 23.0/64.0, 61.0/64.0, 29.0/64.0, 53.0/64.0, 21.0/64.0
            };

            void ApplyDitherFade(float4 positionCS)
            {
                if (_FadeAlpha >= 0.999) return;
                if (_FadeAlpha <= 0.001) clip(-1.0);

                uint2 pixelPos = uint2(positionCS.xy) % 8;
                float threshold = dither8x8[pixelPos.y * 8 + pixelPos.x];
                clip(_FadeAlpha - threshold);
            }

            float HoloHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float HoloNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = HoloHash31(i + float3(0, 0, 0));
                float n100 = HoloHash31(i + float3(1, 0, 0));
                float n010 = HoloHash31(i + float3(0, 1, 0));
                float n110 = HoloHash31(i + float3(1, 1, 0));
                float n001 = HoloHash31(i + float3(0, 0, 1));
                float n101 = HoloHash31(i + float3(1, 0, 1));
                float n011 = HoloHash31(i + float3(0, 1, 1));
                float n111 = HoloHash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
