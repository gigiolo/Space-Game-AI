Shader "SpaceGame/NeutronStar/PulsarJet"
{
    Properties
    {
        [Header(Relativistic Beam Palette)]
        [HDR] _CoreColor ("Beam Core Blinding White-Cyan (HDR)", Color) = (5.0, 5.8, 7.2, 1.0)
        [HDR] _MidColor ("Beam Plasma Sapphire Blue (HDR)", Color) = (1.2, 2.7, 6.2, 1.0)
        [HDR] _OuterColor ("Radiation Sheath Ultraviolet (HDR)", Color) = (1.4, 0.55, 3.8, 1.0)

        [Header(Collimation and Falloff)]
        _Intensity ("Jet Emission Intensity", Range(0.0, 8.0)) = 2.6
        _EdgeSoftness ("Silhouette Volumetric Softness (NdotV Power)", Range(0.5, 6.0)) = 2.15
        _BaseFadeEnd ("Base Emergence Fade (UV.y)", Range(0.005, 0.25)) = 0.055
        _TipFadePower ("Axial Tip Decay Power", Range(0.6, 5.0)) = 1.95

        [Header(Relativistic Helical Flow)]
        _FlowSpeed ("Outflow Speed (Base to Tip)", Range(0.0, 12.0)) = 3.8
        _HelixTwist ("Magnetic Helical Twist", Range(-12.0, 12.0)) = 3.2
        _StreakFrequency ("Azimuthal Streak Frequency", Range(1.0, 24.0)) = 7.0
        _ShockKnotFrequency ("Relativistic Shock Knot Frequency", Range(1.0, 20.0)) = 6.5
        _RelativisticBeaming ("Viewer Axis Beaming Boost", Range(0.0, 3.0)) = 1.15
        _PulseAmplitude ("High-Energy Flicker", Range(0.0, 0.5)) = 0.14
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

        Pass
        {
            Name "NeutronStarPulsarJetPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float3 axisDirWS  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _MidColor;
                float4 _OuterColor;

                float _Intensity;
                float _EdgeSoftness;
                float _BaseFadeEnd;
                float _TipFadePower;

                float _FlowSpeed;
                float _HelixTwist;
                float _StreakFrequency;
                float _ShockKnotFrequency;
                float _RelativisticBeaming;
                float _PulseAmplitude;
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
                output.axisDirWS = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), true);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float lenN = length(input.normalWS);
                float3 normalWS = (lenN > 1e-4) ? (input.normalWS / lenN) : float3(0.0, 1.0, 0.0);

                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Coordinate del getto: u = angolo azimutale [0,1] continuo, v = distanza normalizzata base->punta [0,1]
                float u = input.uv.x;
                float v = saturate(input.uv.y);

                // Sfumatura volumetrica ai bordi del cono: massimo al centro visivo, zero al profilo tangente
                float ndotv = abs(dot(normalWS, viewDirWS));
                float volumetricEdge = pow(max(1e-4, ndotv), _EdgeSoftness);

                // Dissolvenza fluida alla radice polare e decadimento lungo verso la punta
                float baseFade = smoothstep(0.0, max(0.005, _BaseFadeEnd), v);
                float tipFade = pow(max(1e-4, 1.0 - v), _TipFadePower);
                float axialEnvelope = baseFade * tipFade;

                // Flusso elicoidale ad alta velocità verso l'esterno (sin/cos periodici in 2*PI*u -> zero cuciture!)
                float angle = u * 6.2831853;
                float tFlow = _Time.y * _FlowSpeed;

                float twistAngle = angle + v * _HelixTwist;
                float s1 = sin(twistAngle * _StreakFrequency - tFlow * 0.9);
                float s2 = cos((angle * (_StreakFrequency + 3.0) - v * _HelixTwist * 1.6) - tFlow * 1.45);
                float streaks = saturate(0.58 + 0.28 * s1 + 0.22 * s2);

                // Nodi d'urto relativistici che viaggiano lungo l'asse del getto (base -> punta)
                float k1 = sin(v * _ShockKnotFrequency * 6.2831853 - tFlow * 2.2) * 0.5 + 0.5;
                float k2 = sin(v * (_ShockKnotFrequency * 1.9) * 6.2831853 - tFlow * 3.4 + twistAngle) * 0.5 + 0.5;
                float knots = lerp(0.55, 1.45, k1 * 0.65 + k2 * 0.35);

                // Effetto beaming relativistico quando il fascio spazza direttamente verso la telecamera
                float cosBeam = saturate(dot(input.axisDirWS, viewDirWS));
                float beamBoost = 1.0 + pow(max(1e-4, cosBeam), 4.0) * _RelativisticBeaming;

                // Flicker energetico rapido stile pulsar millisecondo
                float flicker = 1.0 + _PulseAmplitude * (0.65 * sin(_Time.y * 19.3) + 0.35 * cos(_Time.y * 31.7 + 0.9));

                // Gradiente cromatico: bianco-ciano al nucleo e alla base, blu elettrico lungo il corpo, violetto ai bordi
                float coreMask = saturate(pow(max(1e-4, ndotv), 1.6) * (1.0 - v * 0.55) + (1.0 - v) * 0.45);
                float3 col = lerp(_OuterColor.rgb, _MidColor.rgb, smoothstep(0.08, 0.62, coreMask));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.52, 0.98, coreMask));

                // Decadimento lieve extra vicino alla telecamera per evitare clipping brusco attraversando il fascio
                float camFade = smoothstep(0.05, 0.45, camDist);

                float energy = volumetricEdge * axialEnvelope * streaks * knots * beamBoost * flicker * camFade * _Intensity;
                float3 finalColor = clamp(col * energy, float3(0.0, 0.0, 0.0), float3(12.0, 12.0, 12.0));

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                finalColor.r = (finalColor.r >= 0.0 && finalColor.r <= 12.0) ? finalColor.r : ((finalColor.r > 12.0) ? 12.0 : 0.0);
                finalColor.g = (finalColor.g >= 0.0 && finalColor.g <= 12.0) ? finalColor.g : ((finalColor.g > 12.0) ? 12.0 : 0.0);
                finalColor.b = (finalColor.b >= 0.0 && finalColor.b <= 12.0) ? finalColor.b : ((finalColor.b > 12.0) ? 12.0 : 0.0);

                return half4((half3)finalColor, 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
