Shader "Aetheris/IridiumVaultSphere"
{
    Properties
    {
        [Header(Surface Textures)]
        [MainTexture] _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color Tint", Color) = (1.55, 1.58, 1.65, 1.0)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 0.85
        _MaskMap ("Mask Map (R:Met, G:AO, B:Det, A:Smooth)", 2D) = "white" {}
        
        [Header(Matte Aerospace PBR)]
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.30
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.38
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        _DeepSpaceAmbient ("Deep Space Ambient Floor", Range(0.0, 0.5)) = 0.06

        [Header(Planetshine Secondary Bounce)]
        _PlanetDirection ("Planet Direction (World)", Vector) = (0, -1, 0, 0)
        _PlanetBounceColor ("Planet Bounce Color", Color) = (0.22, 0.22, 0.26, 1.0)
        _PlanetBounceIntensity ("Planet Bounce Intensity", Range(0.0, 2.0)) = 0.15

        [Header(Subtle Silhouette Rim)]
        _RimColor ("Rim Light Color", Color) = (0.80, 0.84, 0.92, 1.0)
        _RimPower ("Rim Fresnel Power", Range(1.0, 10.0)) = 4.2
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.0

        [Header(Night Side Silhouette Rim)]
        [HDR] _NightRimColor ("Night Rim Color", Color) = (0.55, 0.35, 0.95, 1.0)
        _NightRimPower ("Night Rim Fresnel Power", Range(1.0, 10.0)) = 3.2
        _NightRimIntensity ("Night Rim Intensity", Range(0.0, 2.0)) = 0.0
        _NightRimFloor ("Night Rim Min Floor", Range(0.0, 1.0)) = 0.45

        [Header(Emission and Tile Borders)]
        _EmissionMap ("Emission Map (Optional Tint)", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0.735, 0.196, 1.155, 1.0)
        _TileBorderWidth ("Tile Purple Border Width", Range(0.01, 0.20)) = 0.042

        [Header(Sliding Tile Aperture System)]
        _SphereCenterOS ("Sphere Center (Object Space)", Vector) = (0, 0, 0, 0)
        _Aperture1_DirRadius ("Aperture 1 (DirOS.xyz, RadiusRad.w)", Vector) = (0, 1, 0, 0)
        _Aperture2_DirRadius ("Aperture 2 (DirOS.xyz, RadiusRad.w)", Vector) = (0, 1, 0, 0)
        _Aperture3_DirRadius ("Aperture 3 (DirOS.xyz, RadiusRad.w)", Vector) = (0, 1, 0, 0)
        _Aperture4_DirRadius ("Aperture 4 (DirOS.xyz, RadiusRad.w)", Vector) = (0, 1, 0, 0)
        _ApertureFlashWeights ("Aperture Flash Weights (1..4)", Vector) = (0, 0, 0, 0)
        _TilePileMargin ("Tile Pileup Margin Rad", Range(0.0, 0.20)) = 0.065
        _TileLiftAmount ("Tile Overlap Lift Ratio", Range(0.005, 0.12)) = 0.072
        _TileEdgeEmissionBoost ("Open Rim Tile Emission Boost", Range(0.0, 5.0)) = 0.0
        _TileFloatAmplitude ("Tile Radial Oscillation Amplitude", Range(0.0, 0.80)) = 0.15
        _TileFloatSpeed ("Tile Radial Oscillation Speed", Range(0.0, 5.0)) = 1.25
        [HDR] _PlasmaBorderColor ("Plasma Border Color", Color) = (2.5, 0.45, 3.2, 1.0)
        _PlasmaBorderIntensity ("Plasma Border Intensity", Range(1.0, 15.0)) = 6.5
        _ApertureOuterHaloIntensity ("Aperture Outer Halo Intensity", Range(0.0, 5.0)) = 1.4
        _InteriorTint ("Interior Hull Tint", Color) = (0.18, 0.14, 0.24, 1.0)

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
        Cull Off // Double-sided so looking inside reveals the interior cavity

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IridiumVaultCommon.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                float4 tileInfo     : TEXCOORD1; // xyz = tileCenterDir, w = checkerLayer
                float2 hullUV       : TEXCOORD2; // sub-pannello 3x3 SpaceHull
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float4 uv           : TEXCOORD0; // xy = tileUV [0..1], zw = hullUV
                float3 normalWS     : TEXCOORD1;
                float3 positionWS   : TEXCOORD2;
                float3 viewDirWS    : TEXCOORD3;
                float3 tangentWS    : TEXCOORD4;
                float3 bitangentWS  : TEXCOORD5;
                float4 geomNormalWS : TEXCOORD6; // xyz = geomNormalWS, w = rimFlash
                float4 positionOS   : TEXCOORD7; // xyz = displaced posOS, w = rimHighlight
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 dispPosOS = input.positionOS.xyz;
                float3 dispNormalOS = input.normalOS;
                float3 dispTangentOS = input.tangentOS.xyz;
                float rimHighlight, rimFlash;

                DisplaceTileVertexOS(input.tileInfo, dispPosOS, dispNormalOS, dispTangentOS, rimHighlight, rimFlash);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(dispPosOS);
                VertexNormalInputs normalInput = GetVertexNormalInputs(dispNormalOS, float4(dispTangentOS, input.tangentOS.w));

                output.positionCS = vertexInput.positionCS;
                output.uv.xy = input.uv;
                output.uv.zw = TRANSFORM_TEX(input.hullUV, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.geomNormalWS = float4(normalInput.normalWS, rimFlash);
                output.positionWS = vertexInput.positionWS;
                output.viewDirWS = GetWorldSpaceViewDir(vertexInput.positionWS);
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;
                output.positionOS = float4(dispPosOS, rimHighlight);

                return output;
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

            half4 frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                ApplyDitherFade(input.positionCS);

                float2 tileUV = input.uv.xy;
                float2 hullUV = input.uv.zw;
                float rimHighlight = input.positionOS.w;
                float rimFlash = input.geomNormalWS.w;

                // -------------------------------------------------------------
                // 1. Interior / Exterior Normal & Albedo Setup
                // -------------------------------------------------------------
                float3 normalWS = normalize(input.normalWS);
                float3 geomNormalWS = normalize(input.geomNormalWS.xyz);
                float3 viewDirWS = normalize(input.viewDirWS);

                bool isInterior = IS_FRONT_VFACE(facing, false, true);
                if (isInterior)
                {
                    normalWS = -normalWS;
                    geomNormalWS = -geomNormalWS;
                }

                if (_BumpScale > 0.001)
                {
                    float4 bumpSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, hullUV);
                    float3 normalTS = UnpackNormalScale(bumpSample, _BumpScale);
                    float3x3 tangentToWorld = float3x3(input.tangentWS, input.bitangentWS, normalWS);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tangentToWorld));
                }

                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, hullUV);
                float3 surfaceAlbedo = albedoTex.rgb * _BaseColor.rgb;
                if (isInterior)
                {
                    surfaceAlbedo *= _InteriorTint.rgb;
                }

                float4 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, hullUV);
                float metallic = maskSample.r * _Metallic;
                float ao = lerp(1.0, maskSample.g, _OcclusionStrength);
                float smoothness = maskSample.a * _Smoothness;

                // -------------------------------------------------------------
                // 2. Direct Lighting & Specular
                // -------------------------------------------------------------
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float3 lightColor = mainLight.color;

                float NdotL = saturate(dot(normalWS, lightDir));
                float shadowAtten = mainLight.shadowAttenuation;
                float directDiffuse = NdotL * shadowAtten;

                float3 halfDir = SafeNormalize(lightDir + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float specPower = exp2(8.0 * smoothness + 1.0);
                float specNorm = (specPower + 8.0) / (8.0 * 3.14159265);
                float spec = pow(NdotH, specPower) * specNorm * NdotL * shadowAtten;

                float3 f0 = lerp(float3(0.04, 0.04, 0.04), surfaceAlbedo, metallic);
                float3 directSpecular = spec * lightColor * f0 * ao;

                // -------------------------------------------------------------
                // 3. Ambient & Planetshine
                // -------------------------------------------------------------
                float3 planetDir = SafeNormalize(_PlanetDirection.xyz);
                if (dot(planetDir, planetDir) < 0.1)
                {
                    planetDir = float3(0.0, -1.0, 0.0);
                }
                float planetDot = saturate(dot(normalWS, planetDir) * 0.5 + 0.5);
                float3 planetLight = _PlanetBounceColor.rgb * (planetDot * _PlanetBounceIntensity);

                float3 spaceAmbient = float3(_DeepSpaceAmbient, _DeepSpaceAmbient, _DeepSpaceAmbient);
                float3 totalDiffuse = surfaceAlbedo * ((lightColor * directDiffuse) + planetLight + spaceAmbient) * ao;

                // -------------------------------------------------------------
                // 4. Silhouette Rim (opzionale, 0 di default)
                // -------------------------------------------------------------
                float geomNdotV = saturate(dot(geomNormalWS, viewDirWS));
                float oneMinusNdotV = max(0.0001, 1.0 - geomNdotV);
                float3 rimLighting = float3(0.0, 0.0, 0.0);
                if (_RimIntensity > 0.001 || _NightRimIntensity > 0.001)
                {
                    float fresnel = pow(oneMinusNdotV, _RimPower);
                    float rimLightFactor = saturate(NdotL * 0.6 + 0.4);
                    float3 dayRim = _RimColor.rgb * (fresnel * _RimIntensity * rimLightFactor * ao);

                    float nightMask = saturate(1.0 - NdotL);
                    float nightWeight = lerp(_NightRimFloor, 1.0, nightMask);
                    float nightFresnel = pow(oneMinusNdotV, _NightRimPower);
                    float3 nightRim = _NightRimColor.rgb * (nightFresnel * _NightRimIntensity * nightWeight * lerp(0.5, 1.0, ao));
                    rimLighting = dayRim + nightRim;
                }

                // -------------------------------------------------------------
                // 5. Contorno Viola Emissivo Fisso su ogni Tessera Quadrata
                // -------------------------------------------------------------
                float edgeDist = min(min(tileUV.x, 1.0 - tileUV.x), min(tileUV.y, 1.0 - tileUV.y));
                float borderAA = max(0.006, fwidth(edgeDist) * 1.35);
                float borderMask = 1.0 - smoothstep(_TileBorderWidth - borderAA, _TileBorderWidth + borderAA, edgeDist);

                float4 emissiveTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, TRANSFORM_TEX(tileUV, _EmissionMap));
                float seamVisibility = (isInterior ? 0.22 : 1.0) * (1.0 - saturate(_HologramBlend));

                // Luminosità uniforme e costante anche sulle tessere che scorrono all'apertura dei varchi
                float3 tileBorderEmission = borderMask * emissiveTex.rgb * _EmissionColor.rgb * seamVisibility;

                float3 finalColor = totalDiffuse + directSpecular + rimLighting + tileBorderEmission;

                if (_HologramBlend > 0.001)
                {
                    float holoFresnel = pow(oneMinusNdotV, 2.0);
                    float scanline = sin(input.positionWS.y * 25.0 + _Time.y * 5.0) * 0.15 + 0.85;
                    float3 holoTint = _HologramColor.rgb * (surfaceAlbedo * 0.45 + 0.25);
                    float3 holoGlow = _HologramColor.rgb * (holoFresnel * 1.8 + 0.35) * scanline;
                    float3 holoFinal = holoTint + holoGlow;

                    float materialize = 1.0 - saturate(_HologramBlend);
                    float noiseVal = HoloNoise3D(input.positionOS.xyz * 3.5) * 0.7 + HoloNoise3D(input.positionOS.xyz * 11.0) * 0.3;
                    float edgeWidth = 0.22;
                    float dissolveThreshold = materialize * (1.0 + edgeWidth * 2.0) - edgeWidth;
                    float solidMask = smoothstep(noiseVal - edgeWidth, noiseVal + edgeWidth, dissolveThreshold);
                    float edgeGlow = solidMask * (1.0 - solidMask) * 4.0;

                    float holoFactor = saturate(lerp(1.0 - solidMask, saturate(_HologramBlend), 0.35));
                    finalColor = lerp(finalColor, holoFinal, holoFactor);
                    finalColor += _HologramColor.rgb * (edgeGlow * 0.65);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "IridiumVaultCommon.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tileInfo     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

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

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 dispPosOS = input.positionOS.xyz;
                float3 dispNormalOS = input.normalOS;
                float3 dummyTan = float3(1, 0, 0);
                float h, f;
                DisplaceTileVertexOS(input.tileInfo, dispPosOS, dispNormalOS, dummyTan, h, f);

                VertexNormalInputs normalInput = GetVertexNormalInputs(dispNormalOS, float4(1,0,0,1));
                output.positionCS = CustomGetShadowPositionHClip(dispPosOS, normalInput.normalWS);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "IridiumVaultCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tileInfo   : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                float3 dispPosOS = input.positionOS.xyz;
                float3 dispNormalOS = input.normalOS;
                float3 dummyTan = float3(1, 0, 0);
                float h, f;
                DisplaceTileVertexOS(input.tileInfo, dispPosOS, dispNormalOS, dummyTan, h, f);

                output.positionCS = TransformObjectToHClip(dispPosOS);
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
