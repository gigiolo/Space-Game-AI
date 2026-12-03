Shader "SpaceGame/StarProminences"
{
    Properties
    {
        [Header(Prominence Flare Colors)]
        [HDR] _ProminenceColor ("Prominence H-Alpha Color (HDR Scarlet)", Color) = (3.5, 0.7, 0.25, 1.0)
        [HDR] _CoreFlareColor ("Flare Core High-Energy Color (HDR White)", Color) = (4.5, 3.8, 2.2, 1.0)
        [HDR] _CoronaMistColor ("Outer Coronal Plasma Mist", Color) = (1.2, 0.5, 0.1, 1.0)

        [Header(Eruption Geometry and Magnetic Loops)]
        _EruptionHeight ("Prominence Maximum Height", Range(0.01, 0.30)) = 0.08
        _LoopDensity ("Magnetic Loop Frequency", Range(2.0, 25.0)) = 10.0
        _FilamentSharpness ("Filament Contrast / Sharpness", Range(1.0, 10.0)) = 4.0
        _AnimationSpeed ("Plasma Flow and Eruption Speed", Range(0.05, 2.0)) = 0.35

        [Header(Limb Silhouette and Fade)]
        _LimbSharpness ("Silhouette Rim Focus Exponent", Range(1.0, 8.0)) = 3.2
        _ProminenceIntensity ("Global Prominence Intensity", Range(0.1, 8.0)) = 2.4
        _CameraFadeDistance ("Proximity Soft Fade Distance", Range(0.01, 5.0)) = 0.20
        _FarFadeDistance ("Far Distance Falloff Cutoff", Float) = 25.0
        _StarRadius ("Star Nominal Radius", Float) = 0.5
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

        Blend One One // Pure additive plasma
        ZWrite Off
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "StarProminencesPass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 positionOS   : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ProminenceColor;
                float4 _CoreFlareColor;
                float4 _CoronaMistColor;

                float _EruptionHeight;
                float _LoopDensity;
                float _FilamentSharpness;
                float _AnimationSpeed;

                float _LimbSharpness;
                float _ProminenceIntensity;
                float _CameraFadeDistance;
                float _FarFadeDistance;
                float _StarRadius;
            CBUFFER_END

            // Fast pseudo-random 3D hash
            half3 FastHash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Fast 3D Value Noise
            float Noise3D(float3 p)
            {
                float3 b = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = FastHash33(b + float3(0,0,0)).x;
                float n100 = FastHash33(b + float3(1,0,0)).x;
                float n010 = FastHash33(b + float3(0,1,0)).x;
                float n110 = FastHash33(b + float3(1,1,0)).x;
                float n001 = FastHash33(b + float3(0,0,1)).x;
                float n101 = FastHash33(b + float3(1,0,1)).x;
                float n011 = FastHash33(b + float3(0,1,1)).x;
                float n111 = FastHash33(b + float3(1,1,1)).x;

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                float lenOS = length(input.positionOS.xyz);
                float3 pNorm = (lenOS > 1e-4) ? (input.positionOS.xyz / lenOS) : float3(0.0, 1.0, 0.0);
                float t = _Time.y * _AnimationSpeed;

                // Procedural magnetic displacement along normal
                float n1 = Noise3D(pNorm * 4.2 + float3(t * 0.3, t * 0.2, 0.0));
                float n2 = Noise3D(pNorm * 8.5 - float3(0.0, t * 0.4, t * 0.3));
                float dispBase = saturate(n1 * 0.7 + n2 * 0.5 - 0.25);
                float displacement = (dispBase > 1e-4) ? (pow(max(1e-4, dispBase), 1.8) * _EruptionHeight) : 0.0;

                float3 displacedPosOS = input.positionOS.xyz + input.normalOS * displacement;

                VertexPositionInputs vertexInputs = GetVertexPositionInputs(displacedPosOS);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInputs.positionCS;
                output.positionWS = vertexInputs.positionWS;
                output.positionOS = displacedPosOS;
                output.normalWS = normalInputs.normalWS;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float lenNorm = length(input.normalWS);
                float3 normalWS = (lenNorm > 1e-4) ? (input.normalWS / lenNorm) : float3(0.0, 1.0, 0.0);

                float camDist = length(GetCameraPositionWS() - input.positionWS);
                float3 toCam = GetCameraPositionWS() - input.positionWS;
                float3 viewDirWS = (camDist > 1e-4) ? (toCam / camDist) : normalWS;

                // Silhouette limb masking: prominences are prominent where ray grazes the limb
                float ndotv = abs(dot(normalWS, viewDirWS));
                float oneMinusNdotV = saturate(1.0 - ndotv);

                // If facing directly to camera, prominence is completely transparent to not obscure photosphere
                // Controlla oneMinusNdotV PRIMA di pow() in modo da non valutare mai pow(0, sharpness) che produce NaN
                if (oneMinusNdotV < 0.005)
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);

                float limbSharp = max(0.1, _LimbSharpness);
                float limbMask = pow(max(1e-4, oneMinusNdotV), limbSharp);

                // Animated magnetic loop filaments
                float lenPOS = length(input.positionOS);
                float3 p = (lenPOS > 1e-4) ? (input.positionOS / lenPOS) : float3(0.0, 1.0, 0.0);
                float t = _Time.y * _AnimationSpeed;

                float loopNoise1 = Noise3D(p * _LoopDensity + float3(t * 0.25, -t * 0.35, t * 0.15));
                float loopNoise2 = Noise3D(p * (_LoopDensity * 2.2) - float3(t * 0.4, t * 0.2, -t * 0.3));

                // Arched loop profile
                float filBase = saturate(sin(loopNoise1 * 3.14159 * 2.5) * 0.6 + loopNoise2 * 0.6);
                float filSharp = max(0.1, _FilamentSharpness);
                float filament = (filBase > 1e-4) ? pow(max(1e-4, filBase), filSharp) : 0.0;

                // Plasma eruption color gradient: incandescent white-hot flare core to H-alpha crimson
                half3 plasma = lerp(_ProminenceColor.rgb, _CoreFlareColor.rgb, saturate(filament * 1.8 - 0.6));
                plasma = lerp(_CoronaMistColor.rgb, plasma, filament);

                // Continuous progressive distance fading:
                // 1. Soft near-camera dissolve: dissolves softly only at the immediate camera near-plane boundary (< 0.03m)
                //    so prominences remain 100% visible, sharp, and magnificent when inspecting the horizon up close!
                float nearFade = smoothstep(0.005, max(0.02, _CameraFadeDistance), camDist);

                // 2. Soft far-distance falloff: blends seamlessly into chromosphere rim glow at large distances
                float sRadius = max(0.1, _StarRadius);
                float farFadeStart = max(5.0, sRadius * 25.0);
                float farFadeEnd = max(farFadeStart + 5.0, _FarFadeDistance);
                float farFade = 1.0 - smoothstep(farFadeStart, farFadeEnd, camDist);

                float camFade = nearFade * farFade;

                half3 finalColor = plasma * (filament * limbMask * _ProminenceIntensity * camFade);

                // Safety max luma clamp
                half maxPromLuma = 25.0h;
                half currPromLuma = max(finalColor.r, max(finalColor.g, finalColor.b));
                if (currPromLuma > maxPromLuma)
                {
                    finalColor *= (maxPromLuma / max(0.001h, currPromLuma));
                }

                // Protezione totale anti-NaN / anti-Inf / anti-negativi:
                // I compilatori HLSL con ottimizzazioni aggressive fast-math eliminano isnan() ritenendolo sempre falso.
                // Il controllo intervallare (finalColor >= 0.0h && finalColor <= safePromMax) garantisce che qualunque
                // valore NaN (la cui comparazione produce SEMPRE false) venga azzerato in hardware in ogni condizione!
                half safePromMax = maxPromLuma + 0.05h;
                finalColor.r = (finalColor.r >= 0.0h && finalColor.r <= safePromMax) ? finalColor.r : ((finalColor.r > safePromMax) ? maxPromLuma : 0.0h);
                finalColor.g = (finalColor.g >= 0.0h && finalColor.g <= safePromMax) ? finalColor.g : ((finalColor.g > safePromMax) ? maxPromLuma : 0.0h);
                finalColor.b = (finalColor.b >= 0.0h && finalColor.b <= safePromMax) ? finalColor.b : ((finalColor.b > safePromMax) ? maxPromLuma : 0.0h);

                // Fallback esplicito isnan / isinf
                if (isnan(finalColor.r) || isinf(finalColor.r) || finalColor.r < 0.0h) finalColor.r = 0.0h;
                if (isnan(finalColor.g) || isinf(finalColor.g) || finalColor.g < 0.0h) finalColor.g = 0.0h;
                if (isnan(finalColor.b) || isinf(finalColor.b) || finalColor.b < 0.0h) finalColor.b = 0.0h;

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
