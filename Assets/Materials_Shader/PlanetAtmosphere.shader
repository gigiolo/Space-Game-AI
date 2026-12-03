Shader "Aetheris/PlanetAtmosphere"
{
    Properties
    {
        [Header(Atmosphere Colors)]
        [MainColor] _BaseColor ("Day Atmosphere Color", Color) = (0.35, 0.65, 1.0, 0.95)
        _SunsetColor ("Terminator Sunset Color", Color) = (1.0, 0.45, 0.2, 1.0)
        _AtmosphereIntensity ("Master Intensity", Range(0.2, 3.0)) = 1.25
        _SunsetIntensity ("Sunset Scatter Intensity", Range(0.0, 2.0)) = 1.1

        [Header(Day Night Lighting)]
        _SunDirection ("Sun Direction (Auto)", Vector) = (0, 0, 0, 0)
        _PlanetPosition ("Planet Center (Auto)", Vector) = (0, 0, 0, 0)
        _TerminatorBias ("Day/Night Shift", Range(-0.5, 0.5)) = -0.08
        _TerminatorSoftness ("Terminator Softness", Range(0.05, 0.8)) = 0.35
        _NightAmbient ("Night Visibility", Range(0.0, 0.1)) = 0.0

        [Header(Atmosphere Density and Scale)]
        _AtmosphereHeight ("Atmosphere Scale (Auto)", Range(1.01, 1.15)) = 1.028
        _DensityFalloff ("Space Air Falloff", Range(1.0, 10.0)) = 3.5
        _FresnelPower ("Horizon Fresnel Exponent", Range(1.0, 10.0)) = 3.5
        
        [Header(Forward Mie Scattering)]
        _SunHaloPower ("Sun Forward Glow Focus", Range(1.0, 30.0)) = 8.0
        _SunHaloIntensity ("Sun Forward Glow Boost", Range(0.0, 2.0)) = 0.5
    }

    SubShader
    {
        Tags 
        { 
            "Queue" = "Transparent+20" 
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
            Name "ForwardLitAtmosphere"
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
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 viewDirWS    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SunsetColor;
                float4 _SunDirection;
                float4 _PlanetPosition;
                float _AtmosphereIntensity;
                float _SunsetIntensity;
                float _TerminatorBias;
                float _TerminatorSoftness;
                float _NightAmbient;
                float _AtmosphereHeight;
                float _DensityFalloff;
                float _FresnelPower;
                float _SunHaloPower;
                float _SunHaloIntensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vertexInput.positionCS;
                output.normalWS = normalInput.normalWS;
                output.positionWS = vertexInput.positionWS;
                output.viewDirWS = _WorldSpaceCameraPos.xyz - vertexInput.positionWS;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                // 1. Determinazione direzione luce solare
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

                // 2. Profilo di densità atmosferica fisica (decadimento graduale nello spazio)
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float sinTheta = sqrt(saturate(1.0 - NdotV * NdotV));
                float surfaceRatio = 1.0 / max(_AtmosphereHeight, 1.005);

                float opticalThickness;
                if (sinTheta >= surfaceRatio)
                {
                    // Nello spazio aperto sopra la superficie: quota h da 0 (al suolo) a 1 (vuoto cosmico)
                    float altitude = saturate((sinTheta - surfaceRatio) / (1.0 - surfaceRatio));
                    // L'aria si dirada con continuità ed eleganza man mano che ci si allontana dal pianeta
                    opticalThickness = pow(1.0 - altitude, _DensityFalloff);
                }
                else
                {
                    // Davanti al disco del pianeta: trasparente al centro, densa verso l'orizzonte
                    float groundT = saturate(sinTheta / surfaceRatio);
                    opticalThickness = pow(groundT, _FresnelPower);
                }

                // 3. Illuminazione direzionale del Sole
                float NdotL = dot(normalWS, lightDir);
                float dayFactor = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // 4. Scattering di Rayleigh al tramonto/alba (arrossamento del terminatore)
                float twilightRange = smoothstep(-0.15, 0.18, NdotL) * (1.0 - smoothstep(0.12, 0.55, NdotL));
                float3 scatterColor = lerp(_BaseColor.rgb, _SunsetColor.rgb, saturate(twilightRange * _SunsetIntensity));

                // 5. Forward Mie Scattering (bagliore intenso guardando verso il sole)
                float VdotL = saturate(dot(viewDirWS, lightDir));
                float forwardScatter = pow(VdotL, _SunHaloPower) * _SunHaloIntensity * dayFactor;

                // 6. Colore finale e Alpha
                float3 dayLit = (scatterColor + _SunsetColor.rgb * forwardScatter) * _AtmosphereIntensity;
                float3 nightLit = _BaseColor.rgb * _NightAmbient;
                float3 finalColor = lerp(nightLit, dayLit, dayFactor);

                float finalAlpha = saturate(opticalThickness * lerp(_NightAmbient, _BaseColor.a, dayFactor));

                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
