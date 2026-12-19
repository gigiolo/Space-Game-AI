Shader "Aetheris/DataTransferBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Base Color", Color) = (0.12, 0.85, 1.40, 1.0)
        [HDR] _HighlightColor ("Telemetry Dash Color", Color) = (0.75, 2.00, 2.60, 1.0)
        _Alpha ("Overall Alpha", Range(0.0, 1.0)) = 0.65
        _DashTiling ("Dash Frequency", Float) = 18.0
        _DashSpeed ("Dash Scroll Speed", Float) = 2.8
        _DashDuty ("Dash Fill Ratio", Range(0.1, 0.9)) = 0.48
        _HeadProgress ("Head Progress", Range(0.0, 1.0)) = 1.0
        _TailProgress ("Tail Progress", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+18"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half4 _HighlightColor;
                float _Alpha;
                float _DashTiling;
                float _DashSpeed;
                float _DashDuty;
                float _HeadProgress;
                float _TailProgress;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.x: lungo la curva [0..1] (0 = Dock Pad, 1 = Astrolabio)
                // uv.y: trasversale al fascio [0..1]
                float u = input.uv.x;
                float v = input.uv.y;

                // Profilo morbido trasversale con nucleo sottile brillante
                float crossDist = abs(v * 2.0 - 1.0);
                float radialMask = pow(saturate(1.0 - crossDist), 2.1);

                // Rivelazione direzionale (apertura testa + chiusura coda "tail-chase")
                float headMask = 1.0 - smoothstep(max(0.0, _HeadProgress - 0.06), _HeadProgress + 0.001, u);
                float tailMask = smoothstep(max(0.0, _TailProgress - 0.001), min(1.0, _TailProgress + 0.06), u);
                float revealMask = saturate(headMask * tailMask);

                // Dissolvenza morbida alle estremità fisiche per evitare tagli netti
                float endFade = smoothstep(0.0, 0.04, u) * smoothstep(1.0, 0.96, u);

                // Tratteggio asimmetrico di telemetria in scorrimento dal Dock verso l'Astrolabio
                float scroll = u * _DashTiling - _Time.y * _DashSpeed;
                float primaryWave = frac(scroll);
                float secondaryWave = frac(scroll * 0.43 + 0.27);

                float dashPrimary = smoothstep(0.0, 0.08, primaryWave) * (1.0 - smoothstep(_DashDuty, _DashDuty + 0.10, primaryWave));
                float dashSecondary = smoothstep(0.0, 0.06, secondaryWave) * (1.0 - smoothstep(_DashDuty * 0.65, _DashDuty * 0.65 + 0.08, secondaryWave));
                float dashPattern = saturate(dashPrimary * 0.75 + dashSecondary * 0.55);

                // Sottile guida continua di base + trattini luminosi sovrapposti
                float guide = 0.14;
                float energy = guide + dashPattern * 0.95;

                half3 col = lerp(_BeamColor.rgb, _HighlightColor.rgb, dashPattern * pow(radialMask, 1.5));
                col *= input.color.rgb;

                float finalAlpha = radialMask * revealMask * endFade * energy * _Alpha * input.color.a;
                return half4(col * finalAlpha, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
