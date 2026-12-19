Shader "SpaceGame/NeutronStar/Atmosphere"
{
    Properties
    {
        [Header(Magnetospheric Glow Sheath)]
        [HDR] _InnerRimColor ("Inner Plasma Sheath (HDR Cyan-White)", Color) = (2.6, 4.2, 6.2, 1.0)
        [HDR] _OuterHaloColor ("Outer Corona Haze (HDR Electric Blue-Violet)", Color) = (0.7, 1.3, 4.2, 1.0)
        _MagneticAxisOS ("Magnetic Axis (Object Space Unit Dir)", Vector) = (-0.469, 0.883, 0.0, 0.0)
        _FresnelPower ("Rim Sharpness", Range(1.0, 8.0)) = 2.6
        _OuterFadePower ("Outer Edge Softness", Range(1.0, 8.0)) = 2.1
        _PolarBoost ("Polar Coronal Boost", Range(0.0, 3.0)) = 1.25
        _WispSpeed ("Coronal Wisp Speed", Range(0.0, 3.0)) = 0.85
        _Intensity ("Global Atmosphere Intensity", Range(0.0, 5.0)) = 1.45
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+5"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NeutronStarAtmospherePass"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Front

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
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _InnerRimColor;
                float4 _OuterHaloColor;
                float4 _MagneticAxisOS;
                float _FresnelPower;
                float _OuterFadePower;
                float _PolarBoost;
                float _WispSpeed;
                float _Intensity;
            CBUFFER_END

            float FastHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = FastHash31(b + float3(0, 0, 0));
                float n100 = FastHash31(b + float3(1, 0, 0));
                float n010 = FastHash31(b + float3(0, 1, 0));
                float n110 = FastHash31(b + float3(1, 1, 0));
                float n001 = FastHash31(b + float3(0, 0, 1));
                float n101 = FastHash31(b + float3(1, 0, 1));
                float n011 = FastHash31(b + float3(0, 1, 1));
                float n111 = FastHash31(b + float3(1, 1, 1));

                return lerp(
                    lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                    lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y),
                    u.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float lenN = length(input.normalWS);
                float3 normalWS = (lenN > 1e-4) ? (input.normalWS / lenN) : float3(0.0, 1.0, 0.0);

                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Cull Front: la normale punta lontano dalla camera, quindi usiamo abs / (-dot)
                float ndotv = saturate(dot(-normalWS, viewDirWS));

                // Profilo atmosferico: per guscio r=0.548 attorno a nucleo r=0.500 (Cull Front),
                // ndotv visibile varia da ~0.41 al limbo fino a 0.0 sul bordo esterno. Normalizziamo su [0, 1].
                float rimT = saturate(ndotv * 2.45);
                float outerFade = pow(max(1e-4, rimT), _OuterFadePower);
                float innerGlow = pow(max(1e-4, rimT), _FresnelPower);

                float lenOS = length(input.positionOS);
                float3 p = (lenOS > 1e-4) ? (input.positionOS / lenOS) : float3(0.0, 1.0, 0.0);

                float magLen = length(_MagneticAxisOS.xyz);
                float3 magAxis = (magLen > 1e-4) ? (_MagneticAxisOS.xyz / magLen) : float3(0.0, 1.0, 0.0);
                float magLat = abs(dot(p, magAxis));
                float polarEnh = 1.0 + pow(max(1e-4, magLat), 4.0) * _PolarBoost;

                // Sottili streamer coronali dinamici
                float t = _Time.y * _WispSpeed;
                float wisp = ValueNoise3D(p * 7.5 + float3(t * 0.4, -t * 0.7, t * 0.3));
                wisp = lerp(0.72, 1.38, wisp);

                float3 col = lerp(_OuterHaloColor.rgb, _InnerRimColor.rgb, innerGlow);
                float3 finalColor = col * (outerFade * polarEnh * wisp * _Intensity);
                finalColor = clamp(finalColor, float3(0.0, 0.0, 0.0), float3(10.0, 10.0, 10.0));

                // Protezione anti-NaN / anti-Inf resistente a fast-math per singolo canale (senza isnan/isinf ridondanti che generano warning FXC)
                finalColor.r = (finalColor.r >= 0.0 && finalColor.r <= 10.0) ? finalColor.r : ((finalColor.r > 10.0) ? 10.0 : 0.0);
                finalColor.g = (finalColor.g >= 0.0 && finalColor.g <= 10.0) ? finalColor.g : ((finalColor.g > 10.0) ? 10.0 : 0.0);
                finalColor.b = (finalColor.b >= 0.0 && finalColor.b <= 10.0) ? finalColor.b : ((finalColor.b > 10.0) ? 10.0 : 0.0);

                return half4((half3)finalColor, 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
