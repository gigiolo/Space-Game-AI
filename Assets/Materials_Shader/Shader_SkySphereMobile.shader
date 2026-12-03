Shader "SpaceGame/SkySphereMobile"
{
    Properties
    {
        [Header(Texture and Core Mapping)]
        _BaseMap ("Sky Texture (Equirectangular / Panorama)", 2D) = "black" {}
        [HideInInspector] _MainTex ("Texture Alias (Compatibility)", 2D) = "black" {}

        [Header(Color and Exposure Adaptation)]
        _BaseColor ("Base Color Tint (Exposure Dimming)", Color) = (1, 1, 1, 1)
        [HDR] _NebulaColor ("Nebula Color Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Master Exposure Multiplier", Range(0.1, 4.0)) = 1.0

        [Header(Deep Space Visual Contrast and HDR)]
        _Contrast ("Deep Void Contrast Curve", Range(0.5, 2.5)) = 1.15
        _NebulaHDRBoost ("Nebula Core HDR Bloom Boost", Range(0.0, 3.0)) = 0.45

        [Header(Mobile Anti Banding)]
        _DitherStrength ("Anti-Banding Dither (Mobile OLED)", Range(0.0, 1.0)) = 0.65

        [Header(Interplanetary Transit Dynamics)]
        _VelocityOffset ("Velocity UV Offset", Vector) = (0, 0, 0, 0)
        _TransitStreak ("Transit Directional Stretch", Range(0.0, 1.0)) = 0.0

        [Header(Render State Options)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (1=Front for standard, 2=Back for inverted)", Float) = 1
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Opaque" 
            "Queue" = "Geometry+500" 
            "RenderPipeline" = "UniversalPipeline" 
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SkySphereMobilePass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _NebulaColor;
                half   _Exposure;
                half   _Contrast;
                half   _NebulaHDRBoost;
                half   _DitherStrength;
                float4 _VelocityOffset;
                half   _TransitStreak;
                half   _Cull;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                // Posizionamento sulla sfera a raggio infinito ottico
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                // Applicazione tiling, scorrimento cinetico UV e offset di transito
                float2 dynamicUV = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw + _VelocityOffset.xy;

                // Allungamento anamorfico opzionale lungo la direzione di crociera durante il transito
                if (_TransitStreak > 0.001)
                {
                    float2 velDir = length(_VelocityOffset.xy) > 1e-5 ? normalize(_VelocityOffset.xy) : float2(0.0, 1.0);
                    float streakFactor = dot(dynamicUV, velDir) * _TransitStreak * 0.04;
                    dynamicUV += velDir * streakFactor;
                }

                output.uv = dynamicUV;
                return output;
            }

            // Matrice di Bayer 4x4 deterministica per eliminare il color banding su mobile a costo 0
            half GetBayerDither4x4(uint2 pixelPos)
            {
                const half bayer[16] = {
                     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
                };
                uint index = (pixelPos.y & 3) * 4 + (pixelPos.x & 3);
                return bayer[index] - 0.5;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Campionamento texture spazio profondo
                half4 rawSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 col = rawSample.rgb;

                // 1. Curva di contrasto: elimina il velo grigio e sprofonda il nero dello spazio nel vuoto cosmico
                col = pow(max(col, half3(0.0001, 0.0001, 0.0001)), half3(_Contrast, _Contrast, _Contrast));

                // 2. Modulazione esposizione solare (SolarExposureAdapter) e tinta nebulosa
                col *= _BaseColor.rgb * _NebulaColor.rgb * _Exposure;

                // 3. HDR Boost sulle regioni più dense/luminose di gas stellare per far innescare il Bloom
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col += col * smoothstep(0.35, 0.85, luma) * _NebulaHDRBoost;

                // 4. Dithering anti-banding (maschera i gradoni a 8-bit sui neri profondi)
                uint2 pixelPos = uint2(input.positionCS.xy);
                half dither = GetBayerDither4x4(pixelPos) * (_DitherStrength / 255.0);
                col += dither;

                return half4(max(col, half3(0.0, 0.0, 0.0)), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
