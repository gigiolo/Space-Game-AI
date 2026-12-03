Shader "Aetheris/SpaceStationEmissive"
{
    Properties
    {
        [Header(Surface Textures Unpowered Base)]
        [MainTexture] _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color Tint", Color) = (0.8, 0.8, 0.8, 1.0)

        [Header(Emission Powered)]
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Power State)]
        _PowerProgress ("Power Progress (0=Dark Base, 1=Fully Lit)", Range(0.0, 1.0)) = 1.0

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
            "Queue" = "Geometry+5" 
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
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float3 positionWS   : TEXCOORD2;
                float3 positionOS   : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _PowerProgress;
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

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, float4(1, 0, 0, 1));

                output.positionCS = vertexInput.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.positionWS = vertexInput.positionWS;
                output.positionOS = input.positionOS.xyz;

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

            half4 frag(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);

                // Sample base albedo (dark gray aerospace metal texture)
                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 baseAlbedo = albedoTex.rgb * _BaseColor.rgb;

                // Subtle diffuse lighting for when unpowered
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float NdotL = saturate(dot(normalize(input.normalWS), lightDir));
                float shadowAtten = mainLight.shadowAttenuation;
                float3 diffuse = baseAlbedo * (mainLight.color * (NdotL * shadowAtten * 0.7 + 0.3) + float3(0.04, 0.04, 0.04));

                // Sample emission (HDR light color)
                float4 emissiveTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv);
                float3 emission = emissiveTex.rgb * _EmissionColor.rgb;

                // Power state:
                // 0.0 = completely unpowered dark gray base texture
                // 1.0 = fully illuminated HDR glowing light
                float power = saturate(_PowerProgress);
                float3 finalColor = lerp(diffuse, baseAlbedo * 0.15 + emission, power);

                // Hologram blend with progressive 3D dissolve into structure surface
                if (_HologramBlend > 0.001)
                {
                    float scanline = sin(input.positionWS.y * 25.0 + _Time.y * 5.0) * 0.15 + 0.85;
                    float3 holoLight = _HologramColor.rgb * (baseAlbedo * 0.4 + 0.5) * scanline;

                    float materialize = 1.0 - saturate(_HologramBlend);
                    float noiseVal = HoloNoise3D(input.positionOS * 3.5) * 0.7 + HoloNoise3D(input.positionOS * 11.0) * 0.3;
                    float edgeWidth = 0.22;
                    float dissolveThreshold = materialize * (1.0 + edgeWidth * 2.0) - edgeWidth;
                    float solidMask = smoothstep(noiseVal - edgeWidth, noiseVal + edgeWidth, dissolveThreshold);
                    float edgeGlow = solidMask * (1.0 - solidMask) * 4.0;

                    float holoFactor = saturate(lerp(1.0 - solidMask, saturate(_HologramBlend), 0.25));
                    finalColor = lerp(finalColor, holoLight, holoFactor);
                    finalColor += _HologramColor.rgb * (edgeGlow * 0.75);
                }

                // Optional holographic glow pulse during fade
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
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _PowerProgress;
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
                float4 _EmissionColor;
                float _PowerProgress;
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