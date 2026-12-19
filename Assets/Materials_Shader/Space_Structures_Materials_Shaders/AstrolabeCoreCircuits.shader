Shader "Aetheris/AstrolabeCoreCircuits"
{
    Properties
    {
        [Header(Dark Core Surface)]
        _BaseColor ("Dark Core Color", Color) = (0.035, 0.045, 0.065, 1.0)
        _RimColor ("Core Edge Rim", Color) = (0.05, 0.35, 0.55, 1.0)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.5

        [Header(Neon Integrated Circuits)]
        [HDR] _CircuitColor ("Neon Cyan Circuit", Color) = (0.0, 1.85, 2.40, 1.0)
        [HDR] _PulseColor ("Data Surge HDR Color", Color) = (0.55, 3.80, 4.50, 1.0)
        _CircuitScale ("Circuit Density", Range(3.0, 24.0)) = 9.0
        _TraceWidth ("Trace Width", Range(0.02, 0.16)) = 0.065
        _BaseCircuitGlow ("Static Trace Glow", Range(0.0, 0.5)) = 0.08

        [Header(Current Flow and Data Surge)]
        _IdleFlowSpeed ("Idle Current Speed", Range(0.0, 4.0)) = 0.75
        _IdleFlowStrength ("Idle Current Strength", Range(0.0, 1.5)) = 0.35
        _PulseLevel ("Data Surge Level (Script)", Range(0.0, 1.0)) = 0.0
        _PulsePhase ("Data Surge Phase (Script)", Float) = 0.0

        [Header(Station Construction Compatibility)]
        _PowerProgress ("Power Progress", Range(0.0, 1.0)) = 1.0
        _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        _FadeGlowIntensity ("Fade Glow Intensity", Float) = 0.0
        [HDR] _FadeGlowColor ("Fade Glow Color", Color) = (0.0, 0.85, 1.0, 1.0)
        _HologramBlend ("Construction Holo Blend", Range(0.0, 1.0)) = 0.0
        [HDR] _HologramColor ("Construction Holo Color", Color) = (0.0, 0.85, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posOS      : TEXCOORD0;
                float3 normalOS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;

                half4 _CircuitColor;
                half4 _PulseColor;
                float _CircuitScale;
                float _TraceWidth;
                half _BaseCircuitGlow;

                float _IdleFlowSpeed;
                half _IdleFlowStrength;
                float _PulseLevel;
                float _PulsePhase;

                float _PowerProgress;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                half4 _FadeGlowColor;
                float _HologramBlend;
                half4 _HologramColor;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Genera tracce PCB ortogonali e diagonali + piazzole (vias) in 2D
            // Restituisce x = maschera circuito [0..1], y = coordinata flusso lungo la traccia
            float2 CircuitPattern2D(float2 uv, float scale)
            {
                float2 p = uv * scale;
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;

                float rnd = Hash21(cell);
                float rnd2 = Hash21(cell + 17.3);

                // Orientamento traccia: orizzontale, verticale o a L (angolo 90°)
                float dTrace = 1.0;
                float flowCoord = 0.0;

                if (rnd < 0.35)
                {
                    // Traccia orizzontale con eventuale deviazione
                    dTrace = abs(f.y);
                    flowCoord = p.x + rnd2 * 4.0;
                }
                else if (rnd < 0.70)
                {
                    // Traccia verticale
                    dTrace = abs(f.x);
                    flowCoord = p.y + rnd2 * 4.0;
                }
                else
                {
                    // Angolo a L (PCB bend)
                    float sx = (rnd2 > 0.5) ? 1.0 : -1.0;
                    float sy = (rnd > 0.85) ? 1.0 : -1.0;
                    float2 q = float2(f.x * sx, f.y * sy);
                    float dA = max(abs(q.y), -q.x);
                    float dB = max(abs(q.x), -q.y);
                    dTrace = min(dA, dB);
                    flowCoord = (q.x + q.y) + cell.x * 0.7 + cell.y * 1.1;
                }

                // Traccia secondaria sottile parallela su alcune celle
                float subMask = 0.0;
                if (rnd2 > 0.62)
                {
                    float offset = (rnd > 0.5) ? 0.24 : -0.24;
                    float dSub = abs(((rnd < 0.5) ? f.y : f.x) - offset);
                    subMask = smoothstep(_TraceWidth * 0.75, _TraceWidth * 0.25, dSub) * 0.65;
                }

                // Nodo/Via circolare al centro di alcune celle
                float viaMask = 0.0;
                if (rnd > 0.55)
                {
                    float dCenter = length(f);
                    float outerPad = smoothstep(_TraceWidth * 1.9, _TraceWidth * 1.2, dCenter);
                    float innerHole = smoothstep(_TraceWidth * 0.55, _TraceWidth * 0.85, dCenter);
                    viaMask = outerPad * innerHole;
                }

                float traceMask = smoothstep(_TraceWidth, _TraceWidth * 0.35, dTrace);
                float mask = saturate(max(max(traceMask, subMask), viaMask));
                return float2(mask, flowCoord);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.posOS = normalize(input.positionOS.xyz);
                output.normalOS = normalize(input.normalOS);
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalOS);
                float3 absN = abs(n);
                float3 blend = pow(absN, 4.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);

                // Proiezione triplanare per circuiti nitidi senza distorsioni ai poli
                float2 cx = CircuitPattern2D(input.posOS.yz, _CircuitScale);
                float2 cy = CircuitPattern2D(input.posOS.xz, _CircuitScale);
                float2 cz = CircuitPattern2D(input.posOS.xy, _CircuitScale);

                float circuitMask = cx.x * blend.x + cy.x * blend.y + cz.x * blend.z;
                float flowCoord = cx.y * blend.x + cy.y * blend.y + cz.y * blend.z;

                // Scia continua discreta a riposo
                float idleWave = sin(flowCoord * 3.2 - _Time.y * _IdleFlowSpeed * 4.0);
                float idleSignal = pow(saturate(idleWave * 0.5 + 0.5), 4.0) * _IdleFlowStrength;

                // Impulsi velocissimi di corrente quando arrivano dati
                float surgeWave1 = sin(flowCoord * 5.0 - _PulsePhase);
                float surgeWave2 = sin(flowCoord * 8.5 + _PulsePhase * 1.35);
                float surgePacket = pow(saturate(surgeWave1 * 0.5 + 0.5), 6.0) * 0.75
                                  + pow(saturate(surgeWave2 * 0.5 + 0.5), 8.0) * 0.55;
                float surgeSignal = surgePacket * _PulseLevel;

                // Colore base scuro + rim fresnel sottile
                float ndv = saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                float rim = pow(1.0 - ndv, _RimPower);
                half3 surfaceCol = _BaseColor.rgb + _RimColor.rgb * (rim * 0.45);

                // Emissione dei circuiti integrati
                half3 neonIdle = _CircuitColor.rgb * (_BaseCircuitGlow + idleSignal);
                half3 neonSurge = _PulseColor.rgb * surgeSignal;
                half3 circuitCol = (neonIdle + neonSurge) * circuitMask * _PowerProgress;

                half3 finalCol = surfaceCol + circuitCol;

                // Compatibilità costruzione stazione
                finalCol = lerp(finalCol, _HologramColor.rgb * 1.4, _HologramBlend);
                finalCol += _FadeGlowColor.rgb * _FadeGlowIntensity;

                return half4(finalCol, saturate(_FadeAlpha));
            }
            ENDHLSL
        }
    }
}
