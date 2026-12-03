Shader "Aetheris/PlanetClouds"
{
    Properties
    {
        [Header(Cloud Texture and Color)]
        [MainTexture] _BaseMap ("Cloud Texture (RGBA)", 2D) = "white" {}
        [HideInInspector] _MainTex ("Texture Alias", 2D) = "white" {}
        [MainColor] _BaseColor ("Cloud Tint & Max Opacity", Color) = (0.9, 0.9, 0.9, 0.85)
        [HideInInspector] _CloudColor ("Color Alias", Color) = (0.9, 0.9, 0.9, 0.85)
        
        [Header(Day Night Lighting)]
        _SunDirection ("Sun Direction Override (Auto)", Vector) = (0, 0, 0, 0)
        _PlanetPosition ("Planet Center (Auto)", Vector) = (0, 0, 0, 0)
        _SunIntensity ("Sun Diffuse Brightness", Range(0.2, 1.5)) = 0.8
        _TerminatorBias ("Day/Night Shift", Range(-0.4, 0.4)) = -0.05
        _TerminatorSoftness ("Terminator Softness", Range(0.05, 0.8)) = 0.35
        _NightAmbient ("Night Visibility (0 = Dark)", Range(0.0, 0.1)) = 0.005

        [Header(Limb Scattering)]
        _RimPower ("Limb Fresnel Power", Range(1.0, 6.0)) = 2.5
        _RimIntensity ("Limb Glow Intensity", Range(0.0, 1.0)) = 0.2

        [Header(Cloud Density and Rarefaction)]
        _CloudCoverage ("Cloud Coverage (0 = None, 1 = Dense)", Range(0.0, 1.0)) = 0.5
        _CloudDensityExponent ("Cloud Softness / Contrast", Range(0.5, 3.0)) = 1.0
        _AlphaCutoff ("Alpha Cutoff", Range(0.0, 0.1)) = 0.015
    }

    SubShader
    {
        Tags 
        { 
            "Queue" = "Transparent+10" 
            "RenderType" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline" 
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "ForwardLitClouds"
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
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float3 positionWS   : TEXCOORD2;
                float3 viewDirWS    : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _SunDirection;
                float4 _PlanetPosition;
                float _SunIntensity;
                float _TerminatorBias;
                float _TerminatorSoftness;
                float _NightAmbient;
                float _RimPower;
                float _RimIntensity;
                float _CloudCoverage;
                float _CloudDensityExponent;
                float _AlphaCutoff;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vertexInput.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                output.positionWS = vertexInput.positionWS;
                output.viewDirWS = _WorldSpaceCameraPos.xyz - vertexInput.positionWS;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Campionamento texture nuvole con supporto universale (Alpha e Grayscale)
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half rawDensity = (texCol.a < 0.99) ? texCol.a : texCol.r;

                // Rarefazione e copertura dinamica:
                // Quando _CloudCoverage scende, i veli sottili vengono eliminati lasciando visibile il pianeta
                half minThresh = saturate(1.0 - _CloudCoverage * 1.5);
                half shapedDensity = smoothstep(minThresh, 1.0, rawDensity);

                // Contrasto e opacità finale (scalata dall'alpha di _BaseColor)
                shapedDensity = pow(saturate(shapedDensity), _CloudDensityExponent);
                half finalAlpha = saturate(shapedDensity * _BaseColor.a);

                if (finalAlpha <= _AlphaCutoff)
                {
                    discard;
                }

                // 2. Vettori normali e di direzione luce
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                // Determinazione direzione della luce solare
                float3 lightDir;
                if (length(_SunDirection.xyz) > 0.01)
                {
                    lightDir = normalize(_SunDirection.xyz);
                }
                else
                {
                    Light mainLight = GetMainLight();
                    lightDir = mainLight.direction;
                }

                // 3. Diffusione Giorno / Notte con terminatore morbido e realistico
                float NdotL = dot(normalWS, lightDir);
                float dayFactor = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // Luce diffusa avvolgente per simulare lo scattering translucido nelle nuvole
                float wrapDiffuse = saturate((NdotL + 0.25) / 1.25);
                
                // Diffusa diurna calibrata: rispetta fedelmente la tinta _BaseColor (cloudColor)
                float3 dayLit = _BaseColor.rgb * (wrapDiffuse * _SunIntensity);

                // Notte: oscurità (nuvole oscurate nello spazio notturno)
                float3 nightLit = _BaseColor.rgb * _NightAmbient;

                float3 finalColor = lerp(nightLit, dayLit, dayFactor);

                // 4. Bagliore di bordo (Fresnel): tinto con il colore delle nuvole (evita lo sbiancamento a calce)
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float rim = pow(1.0 - NdotV, _RimPower) * _RimIntensity * dayFactor;
                finalColor += _BaseColor.rgb * rim;

                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
