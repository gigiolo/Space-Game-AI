Shader "SpaceGame/NeutronStar/MagneticField"
{
    Properties
    {
        [Header(Dipolar Magnetosphere Palette)]
        [HDR] _PoleColor ("Polar Anchor Glow (HDR White-Cyan)", Color) = (2.8, 4.4, 6.4, 1.0)
        [HDR] _ArcColor ("Field Line Core (HDR Electric Cyan)", Color) = (0.75, 2.2, 5.2, 1.0)
        [HDR] _OuterArcColor ("Equatorial Loop Tint (HDR Violet-Blue)", Color) = (1.35, 0.55, 4.2, 1.0)

        [Header(Pulse and Flow Dynamics)]
        _Intensity ("Global Arc Intensity", Range(0.0, 5.0)) = 0.95
        _BaseOpacity ("Steady Line Visibility", Range(0.0, 1.0)) = 0.34
        _PulseSpeed ("Particle Pulse Speed", Range(-8.0, 8.0)) = 1.65
        _PulseFrequency ("Pulse Count per Arc", Range(1.0, 12.0)) = 3.0
        _PulseSharpness ("Pulse Concentration", Range(1.0, 16.0)) = 5.5
        _EdgeFadePower ("Tube Rim Softness", Range(0.5, 5.0)) = 1.35
        _PoleFadeMargin ("Polar Anchor Fade", Range(0.01, 0.25)) = 0.06
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+12"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NeutronStarMagneticFieldPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _PoleColor;
                float4 _ArcColor;
                float4 _OuterArcColor;

                float _Intensity;
                float _BaseOpacity;
                float _PulseSpeed;
                float _PulseFrequency;
                float _PulseSharpness;
                float _EdgeFadePower;
                float _PoleFadeMargin;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float lenN = length(input.normalWS);
                float3 normalWS = (lenN > 1e-4) ? (input.normalWS / lenN) : float3(0.0, 1.0, 0.0);

                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Coordinate lungo il dipolo: u = 0 polo nord -> 0.5 equatore -> 1 polo sud
                float u = saturate(input.uv.x);
                float lineIntensity = max(0.2, input.color.r);
                float linePhase = input.color.g;
                float eqBulge = saturate(input.color.b);

                // Sfumatura morbida sui bordi del tubo sottile
                float ndotv = saturate(dot(normalWS, viewDirWS));
                float tubeSoft = pow(max(1e-4, ndotv), _EdgeFadePower);

                // Dissolvenza dolce in prossimità dei punti di ancoraggio polari
                float margin = max(0.01, _PoleFadeMargin);
                float poleFade = smoothstep(0.0, margin, u) * (1.0 - smoothstep(1.0 - margin, 1.0, u));

                // Impulsi di plasma energetico che viaggiano lungo le linee di campo magnetico
                float waveArg = (u * _PulseFrequency - _Time.y * _PulseSpeed + linePhase) * 6.2831853;
                float pulseRaw = 0.5 + 0.5 * sin(waveArg);
                float pulse = pow(max(1e-4, pulseRaw), _PulseSharpness);

                // Secondo impulso contro-propagante più debole
                float waveArg2 = (-u * (_PulseFrequency * 0.7) - _Time.y * _PulseSpeed * 0.8 + linePhase * 1.77) * 6.2831853;
                float pulse2 = pow(max(1e-4, 0.5 + 0.5 * sin(waveArg2)), _PulseSharpness * 1.15) * 0.55;

                // Gradiente cromatico dai poli ciano-bianchi all'equatore violetto-blu
                float3 col = lerp(_PoleColor.rgb, _ArcColor.rgb, smoothstep(0.0, 0.55, eqBulge));
                col = lerp(col, _OuterArcColor.rgb, smoothstep(0.45, 1.0, eqBulge) * 0.78);

                float alphaFactor = _BaseOpacity + (pulse + pulse2) * 1.45;
                float camFade = smoothstep(0.08, 0.45, camDist);

                float3 finalColor = col * (tubeSoft * poleFade * alphaFactor * lineIntensity * camFade * _Intensity);
                finalColor = clamp(finalColor, float3(0.0, 0.0, 0.0), float3(8.0, 8.0, 8.0));

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                finalColor.r = (finalColor.r >= 0.0 && finalColor.r <= 8.0) ? finalColor.r : ((finalColor.r > 8.0) ? 8.0 : 0.0);
                finalColor.g = (finalColor.g >= 0.0 && finalColor.g <= 8.0) ? finalColor.g : ((finalColor.g > 8.0) ? 8.0 : 0.0);
                finalColor.b = (finalColor.b >= 0.0 && finalColor.b <= 8.0) ? finalColor.b : ((finalColor.b > 8.0) ? 8.0 : 0.0);

                return half4((half3)finalColor, 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
