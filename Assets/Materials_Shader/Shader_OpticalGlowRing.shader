Shader "Aetheris/OpticalGlowRing"
{
    Properties
    {
        [Header(Optical Ring Colors HDR)]
        [HDR] _InnerColor ("Inner Rim Color (HDR)", Color) = (0.14, 0.32, 1.25, 1.0)
        [HDR] _CoreColor ("Ring Crest Color (HDR)", Color) = (0.20, 0.40, 1.40, 1.0)
        [HDR] _OuterColor ("Outer Halo Color (HDR)", Color) = (0.06, 0.14, 0.90, 1.0)
        _ChromaticShift ("Chromatic Dispersion", Range(0.0, 1.0)) = 0.16

        [Header(Ring Geometry)]
        _RingRadius ("Ring Radius (UV Fraction)", Range(0.15, 0.90)) = 0.76
        _RingThickness ("Ring Half-Thickness", Range(0.01, 0.25)) = 0.056
        _AspectRatio ("Aspect Ratio (X / Y)", Range(0.5, 2.0)) = 1.0
        _EdgeSharpness ("Radial Profile Sharpness", Range(1.2, 5.0)) = 2.45
        _ApronStrength ("Soft Glow Apron", Range(0.0, 1.0)) = 0.18
        _InnerAmbientGlow ("Standalone Inner Glow", Range(0.0, 0.5)) = 0.0

        [Header(Radial Striations)]
        _StriationDensity ("Striation Density (Cycles)", Range(24.0, 540.0)) = 300.0
        _StriationStrength ("Striation Contrast", Range(0.0, 1.0)) = 0.52
        _StriationLengthVar ("Fiber Tip Feathering", Range(0.0, 1.0)) = 0.25
        _MicroRingStrength ("Concentric Micro-Ring", Range(0.0, 0.5)) = 0.0
        _AngleOffset ("Angular Seed Offset (Rad)", Float) = 0.0

        [Header(Intensity and Directional Modulation)]
        _OverallIntensity ("Overall Intensity", Range(0.0, 8.0)) = 1.05
        _DirectionalBias ("Directional Side Bias", Range(0.0, 1.0)) = 0.15
        _DirectionalAngle ("Directional Axis Angle (Deg)", Range(0.0, 180.0)) = 0.0
        _Visibility ("Visibility Multiplier", Range(0.0, 1.0)) = 1.0

        [Header(Subtle Animation)]
        _RotationSpeed ("Striation Drift Speed (Rad/s)", Range(-1.0, 1.0)) = 0.02
        _ShimmerSpeed ("Shimmer Speed", Range(0.0, 3.0)) = 0.35
        _PulseSpeed ("Pulse Speed", Range(0.0, 5.0)) = 0.6
        _PulseStrength ("Pulse Amplitude", Range(0.0, 0.5)) = 0.04

        [Header(Orientation and Depth)]
        [Enum(CameraBillboard,0,WorldPlane,1,ScreenSpaceOptics,2)] _BillboardMode ("Orientation Mode", Float) = 2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test (8=Always, 4=LEqual)", Float) = 8
        _MaintainAngularSize ("Maintain Angular Size", Range(0.0, 1.0)) = 0.0
        _ReferenceDistance ("Angular Size Ref Distance", Float) = 20.0

        [Header(SpaceEngine Off Axis Optics)]
        _ScreenHaloScale ("Screen Halo Scale (Mode 2)", Range(0.1, 1.2)) = 0.42
        _OffAxisRampEnd ("Off Axis Ramp End (Dist)", Range(0.15, 1.5)) = 0.72
        _OffAxisParallax ("Off Axis Parallax Shift", Range(-1.0, 1.0)) = 0.24
        _EllipseDeformStrength ("Elliptical Tilt Strength", Range(0.0, 1.0)) = 0.34
        _RadialChromaticAberration ("Radial Chromatic Aberration", Range(0.0, 1.5)) = 0.35
        _OffAxisRadiusVar ("Off Axis Radius Variation", Range(-0.3, 0.5)) = 0.08
        _OffAxisSoftnessVar ("Off Axis Edge Softness Var", Range(0.0, 1.0)) = 0.30
        _EdgeFadeStart ("Screen Edge Fade Start", Range(0.4, 1.2)) = 0.85
        _EdgeFadeEnd ("Screen Edge Fade End", Range(0.6, 2.0)) = 1.25

        [Header(Arc Clipping and Aperture Mask)]
        _ArcSign ("Arc Visible Side (+1 Outer, -1 Center)", Float) = 1.0
        _ArcStartDist ("Arc Start Dist", Range(0.0, 0.5)) = 0.04
        _ArcEndDist ("Arc End Dist", Range(0.05, 1.2)) = 0.35
        _ArcMaxCutoff ("Arc Max Cutoff (0=Half, 0.3-0.5=Crescent)", Range(-0.8, 0.9)) = 0.25
        _ArcFeather ("Arc Edge Feather", Range(0.01, 0.6)) = 0.20
        _ApertureClipStrength ("Aperture Clip Strength", Range(0.0, 1.0)) = 0.50
        _ApertureRadius ("Aperture Radius (AR)", Range(0.15, 1.5)) = 0.42
        _ApertureFeather ("Aperture Feather", Range(0.01, 0.5)) = 0.12

        [Header(Secondary Optical Ghosts)]
        _GhostIntensity ("Secondary Ghost Intensity", Range(0.0, 2.0)) = 0.22
        _GhostScale ("Secondary Ghost Scale", Range(0.1, 3.0)) = 1.0
        _GhostFactors ("Ghost Axis Factors (k0..k3)", Vector) = (0.35, 0.72, 1.18, 1.65)

        [Header(Distance and Framing Adaptation)]
        _DistanceFadeEnabled ("Enable Distance Fade (0/1)", Float) = 0.0
        _NearFadeEnd ("Near Fade End (Invisible)", Float) = 1.5
        _NearFadeStart ("Near Fade Start (Full)", Float) = 6.0
        _FarFadeStart ("Far Fade Start (Full)", Float) = 150.0
        _FarFadeEnd ("Far Fade End (Invisible)", Float) = 400.0
        _ProximityScaleMin ("Min Proximity Billboard Scale", Range(0.1, 1.0)) = 0.25
        _FramingDamping ("Center Framing Damping", Range(0.0, 0.9)) = 0.18
        _MaxOutputLuma ("Max Output Luminance Clamp", Range(0.5, 20.0)) = 8.0

        [Header(Analytic Sphere Occlusion)]
        _OccluderEnabled ("Sphere Occlusion Enabled (0/1)", Float) = 0.0
        _OccluderCenterWS ("Occluder Center (World Space)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _OccluderRadius ("Occluder Radius", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend One One
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Name "OpticalGlowRingPass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS       : SV_POSITION;
                float2 uv               : TEXCOORD0;
                float3 posVS            : TEXCOORD1;
                float3 occluderCenterVS : TEXCOORD2;
                float  camDist          : TEXCOORD3;
                float  framingFactor    : TEXCOORD4;
                float4 lightOptics      : TEXCOORD5; // xy = lightUV [0..1], z = cosTheta, w = aspect
                float2 screenNDC        : TEXCOORD6; // xy = fragNDC [-1..1] (ScreenSpaceOptics)
                float  sourceOccFade    : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _InnerColor;
                float4 _CoreColor;
                float4 _OuterColor;
                float  _ChromaticShift;

                float  _RingRadius;
                float  _RingThickness;
                float  _AspectRatio;
                float  _EdgeSharpness;
                float  _ApronStrength;
                float  _InnerAmbientGlow;

                float  _StriationDensity;
                float  _StriationStrength;
                float  _StriationLengthVar;
                float  _MicroRingStrength;
                float  _AngleOffset;

                float  _OverallIntensity;
                float  _DirectionalBias;
                float  _DirectionalAngle;
                float  _Visibility;

                float  _RotationSpeed;
                float  _ShimmerSpeed;
                float  _PulseSpeed;
                float  _PulseStrength;

                float  _BillboardMode;
                float  _ZTest;
                float  _MaintainAngularSize;
                float  _ReferenceDistance;

                float  _ScreenHaloScale;
                float  _OffAxisRampEnd;
                float  _OffAxisParallax;
                float  _EllipseDeformStrength;
                float  _RadialChromaticAberration;
                float  _OffAxisRadiusVar;
                float  _OffAxisSoftnessVar;
                float  _EdgeFadeStart;
                float  _EdgeFadeEnd;

                float  _ArcSign;
                float  _ArcStartDist;
                float  _ArcEndDist;
                float  _ArcMaxCutoff;
                float  _ArcFeather;
                float  _ApertureClipStrength;
                float  _ApertureRadius;
                float  _ApertureFeather;

                float  _GhostIntensity;
                float  _GhostScale;
                float4 _GhostFactors;

                float  _DistanceFadeEnabled;
                float  _NearFadeEnd;
                float  _NearFadeStart;
                float  _FarFadeStart;
                float  _FarFadeEnd;
                float  _ProximityScaleMin;
                float  _FramingDamping;
                float  _MaxOutputLuma;

                float  _OccluderEnabled;
                float4 _OccluderCenterWS;
                float  _OccluderRadius;
            CBUFFER_END

            // Hash sin-free stabile su GPU mobile (GLES3 / Vulkan / Metal) e desktop
            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // Rumore angolare periodico 1D privo di cucitura su [0, 1) (wrap esatto su bucketCount interi)
            float PeriodicAngleNoise(float theta01, float bucketCount, float seed)
            {
                float n = max(4.0, round(bucketCount));
                float u = frac(theta01) * n;
                float i0 = floor(u);
                float f = u - i0;
                f = f * f * (3.0 - 2.0 * f);

                float w0 = i0 - n * floor(i0 / n);
                if (w0 >= n) w0 -= n;
                if (w0 < 0.0) w0 += n;
                float w1 = w0 + 1.0;
                if (w1 >= n) w1 -= n;

                return lerp(Hash11(w0 + seed), Hash11(w1 + seed), f);
            }

            // Profilo radiale morbido a campana con gonna diffusa (privo di pow(0,x) e overflow)
            float EvaluateRingBand(float radialOffset, float halfWidth, float sharpness, float apronStrength)
            {
                float w = max(0.005, halfWidth);
                float x = radialOffset / w;
                float absX = clamp(abs(x), 0.0001, 4.5);
                float exponent = min(24.0, pow(absX, sharpness) * 1.38);
                float core = exp(-exponent);
                float apron = exp(-min(24.0, x * x * 0.42)) * apronStrength;
                return core + apron;
            }

            // Occlusione analitica sferica morbida sul raggio camera -> sorgente luminosa
            float EvaluateSourceSphereOcclusion(float3 centerVS, float3 occluderCenterVS, float occR)
            {
                if (occR <= 0.001) return 1.0;
                float lenPos = length(centerVS);
                if (lenPos <= 0.001) return 1.0;
                float3 rayDirVS = centerVS / lenPos;
                float r2 = occR * occR;
                float cLen2 = dot(occluderCenterVS, occluderCenterVS);
                float tProj = dot(occluderCenterVS, rayDirVS);
                if (tProj <= 0.0 || cLen2 <= r2) return 1.0;

                float d2 = max(0.0, cLen2 - tProj * tProj);
                float edgeSoft = min(occR * 0.5, max(0.015, occR * 0.12));
                float maxR = occR + edgeSoft;
                if (d2 >= maxR * maxR) return 1.0;

                float tNear = tProj - sqrt(max(0.0, r2 - min(d2, r2)));
                if (d2 < r2 && tNear >= lenPos) return 1.0;

                float d = sqrt(d2);
                return smoothstep(max(0.0, occR - edgeSoft), occR + edgeSoft, d);
            }

            // Valuta un ghost ottico secondario lungo l'asse radiale (con schiacciamento cat's-eye e split RGB)
            float3 EvaluateOpticalGhost(
                float2 fragAR,
                float2 ghostCenterAR,
                float2 axisDir,
                float2 perpDir,
                float radius,
                float offAxis,
                float offAxis2,
                float ellipseStrength,
                float caAmount,
                float peripheralNorm,
                float3 tintCol)
            {
                float2 local = fragAR - ghostCenterAR;
                float gAlong = dot(local, axisDir);
                float gAcross = dot(local, perpDir);

                // Schiacciamento radiale piu' marcato sui ghost periferici
                float squash = clamp(ellipseStrength * (0.55 + 0.55 * peripheralNorm) * offAxis2, 0.0, 0.62);
                float scaleAlong = max(0.38, 1.0 - squash);
                float scaleAcross = 1.0 + squash * 0.35;
                float2 warped = axisDir * (gAlong / scaleAlong) + perpDir * (gAcross / scaleAcross);

                float safeR = max(0.004, radius);
                float caShift = caAmount * (0.65 + 0.55 * peripheralNorm) * offAxis2;
                float rR = length(warped - axisDir * caShift) / safeR;
                float rG = length(warped) / safeR;
                float rB = length(warped + axisDir * caShift) / safeR;

                if (min(rR, min(rG, rB)) > 1.65)
                {
                    return float3(0.0, 0.0, 0.0);
                }

                // Disco bokeh morbido con bordo rifrangente delicato
                float discR = (1.0 - smoothstep(0.62, 1.06, rR)) * 0.42 + exp(-pow(clamp(abs(rR - 0.86) / 0.14, 0.0001, 4.0), 2.0)) * 0.58;
                float discG = (1.0 - smoothstep(0.62, 1.06, rG)) * 0.42 + exp(-pow(clamp(abs(rG - 0.86) / 0.14, 0.0001, 4.0), 2.0)) * 0.58;
                float discB = (1.0 - smoothstep(0.62, 1.06, rB)) * 0.42 + exp(-pow(clamp(abs(rB - 0.86) / 0.14, 0.0001, 4.0), 2.0)) * 0.58;

                float gLen = length(warped);
                float2 gDir = (gLen > 1e-4) ? (warped / gLen) : float2(1.0, 0.0);
                float catCos = dot(gDir, -axisDir);
                float gCatAmt = smoothstep(max(0.0, _ArcStartDist), max(_ArcStartDist + 0.02, _ArcEndDist), length(ghostCenterAR)) * (0.35 + 0.45 * peripheralNorm);
                float gCatMask = lerp(1.0, smoothstep(-0.75 + gCatAmt * 0.85, 0.75, catCos), saturate(gCatAmt * 0.75));

                return float3(discR, discG, discB) * tintCol * gCatMask;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 camPosWS = GetCameraPositionWS();
                float3 centerVS = TransformWorldToView(centerWS);
                float3 occluderVS = TransformWorldToView(_OccluderCenterWS.xyz);
                float3 toLightWS = centerWS - camPosWS;
                float camDist = length(toLightWS);
                output.camDist = camDist;
                output.occluderCenterVS = occluderVS;

                // Direzione camera -> luce in world space e cosTheta PRIMA della proiezione prospettica
                float3 camForwardWS = normalize(-UNITY_MATRIX_V[2].xyz);
                float3 lightDirWS = (camDist > 1e-4) ? (toLightWS / camDist) : camForwardWS;
                float cosTheta = dot(camForwardWS, lightDirWS);

                // Proiezione sicura della sorgente in NDC / screen UV [0, 1]
                float4 centerCS = TransformWViewToHClip(centerVS);
                float safeW = max(1e-4, abs(centerCS.w));
                float2 lightNDC = (cosTheta > 0.0) ? (centerCS.xy / safeW) : float2(0.0, 0.0);
                float2 lightUV = lightNDC * 0.5 + 0.5;
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                output.lightOptics = float4(lightUV, cosTheta, aspect);

                // Occlusione morbida del centro sorgente (usata in modalita' ScreenSpaceOptics)
                output.sourceOccFade = (_OccluderEnabled > 0.5 && _OccluderRadius > 0.001)
                    ? EvaluateSourceSphereOcclusion(centerVS, occluderVS, _OccluderRadius)
                    : 1.0;

                float proxScale = 1.0;
                if (_DistanceFadeEnabled > 0.5)
                {
                    float nEnd = max(0.0, _NearFadeEnd);
                    float nStart = max(nEnd + 0.05, _NearFadeStart);
                    float proxT = smoothstep(nEnd, nStart, camDist);
                    proxScale = lerp(saturate(_ProximityScaleMin), 1.0, proxT);
                }

                // Adattamento opzionale dimensione angolare rispetto a una distanza di riferimento
                float refDist = max(0.1, _ReferenceDistance);
                float angularFactor = clamp(camDist / refDist, 0.1, 20.0);
                float sizeAdapt = lerp(1.0, angularFactor, saturate(_MaintainAngularSize));

                float3 posVS;
                float2 fragNDC = float2(0.0, 0.0);
                if (_BillboardMode > 1.5)
                {
                    // Modalita' ScreenSpaceOptics: espande il quad a tutto schermo in clip space
                    // cosi' halo off-axis, parallasse e ghost opposti non vengono mai tagliati.
                    fragNDC = input.positionOS.xy * 2.0;
                    float depthNDC = centerCS.z / safeW;
                #if defined(UNITY_REVERSED_Z)
                    depthNDC = clamp(depthNDC, 0.0, 1.0);
                #else
                    depthNDC = clamp(depthNDC, UNITY_NEAR_CLIP_VALUE, 1.0);
                #endif
                    if (cosTheta <= 0.0)
                    {
                        depthNDC = 0.0;
                    }
                    output.positionCS = float4(fragNDC, depthNDC, 1.0);
                    posVS = centerVS;
                }
                else if (_BillboardMode < 0.5)
                {
                    // Billboard puro in View Space (immune da gimbal lock e ribaltamenti)
                    float scaleX = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                    float scaleY = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                    posVS = centerVS;
                    posVS.xy += input.positionOS.xy * float2(scaleX, scaleY) * (proxScale * sizeAdapt);
                    output.positionCS = TransformWViewToHClip(posVS);
                    fragNDC = output.positionCS.xy / max(1e-4, abs(output.positionCS.w));
                }
                else
                {
                    // Modalita' piano nel mondo (rispetta l'orientamento del Transform)
                    float3 worldPos = TransformObjectToWorld(input.positionOS.xyz * sizeAdapt);
                    posVS = TransformWorldToView(worldPos);
                    output.positionCS = TransformWViewToHClip(posVS);
                    fragNDC = output.positionCS.xy / max(1e-4, abs(output.positionCS.w));
                }

                output.posVS = posVS;
                output.uv = input.uv;
                output.screenNDC = fragNDC;

                // Adattamento ottico iris quando la sorgente luminosa e' centrata in schermo
                float screenDist = length(lightNDC);
                float framingT = smoothstep(0.05, 0.85, screenDist);
                float framingFactor = lerp(1.0 - saturate(_FramingDamping), 1.0, framingT);

                // Dissolvenza continua dietro la camera (cosTheta <= 0 -> esattamente 0)
                if (_BillboardMode < 0.5 || _BillboardMode > 1.5)
                {
                    float behindFade = smoothstep(0.0, 0.14, cosTheta);
                    float inFrontFade = smoothstep(0.0, 0.35, -centerVS.z);
                    framingFactor *= behindFade * inFrontFade;
                }

                output.framingFactor = framingFactor;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                bool isScreenOptics = (_BillboardMode > 1.5);
                bool isDynamicOptics = (isScreenOptics || _BillboardMode < 0.5);

                // Grandezze ottiche fuori asse (stile SpaceEngine)
                float2 lightUV = input.lightOptics.xy;
                float cosTheta = input.lightOptics.z;
                float screenAspect = max(0.25, input.lightOptics.w);
                float2 screenCenter = float2(0.5, 0.5);
                float2 offsetUV = lightUV - screenCenter;
                float2 offsetAR = float2(offsetUV.x * screenAspect, offsetUV.y);
                float dist = length(offsetAR);
                float offAxis = smoothstep(0.0, max(0.05, _OffAxisRampEnd), dist);
                float offAxis2 = offAxis * offAxis;
                float2 axisDir = (dist > 1e-4) ? (offsetAR / dist) : float2(1.0, 0.0);
                float2 perpDir = float2(-axisDir.y, axisDir.x);

                // Falloff continuo oltre i bordi [0, 1] dello schermo + cutoff netto dietro la camera
                float edgeMetric = max(abs(offsetUV.x) * 2.0, abs(offsetUV.y) * 2.0);
                float eStart = max(0.1, _EdgeFadeStart);
                float eEnd = max(eStart + 0.05, _EdgeFadeEnd);
                float edgeFade = isDynamicOptics ? (1.0 - smoothstep(eStart, eEnd, edgeMetric)) : 1.0;
                float behindFade = isDynamicOptics ? smoothstep(0.0, 0.14, cosTheta) : 1.0;
                float opticsVis = edgeFade * behindFade;

                float refSpan = isScreenOptics ? min(1.0, screenAspect) : 1.0;
                float haloScale = isScreenOptics ? clamp(_ScreenHaloScale, 0.05, 1.5) : 1.0;

                // Coordinate schermo effettive del frammento (usate per arc clipping e aperture mask in TUTTE le modalita')
                float2 fragUV = input.screenNDC * 0.5 + 0.5;
                float2 pixelPosAR = float2((fragUV.x - screenCenter.x) * screenAspect, fragUV.y - screenCenter.y);
                float2 haloCenterAR = offsetAR;

                float2 rawP;
                float2 fragAR = pixelPosAR;
                float quadFade = 1.0;
                if (isScreenOptics)
                {
                    // Traslazione parallasse continua lungo axisDir (verso il lato opposto alla luce)
                    haloCenterAR = offsetAR - axisDir * (dist * _OffAxisParallax * offAxis);
                    rawP = pixelPosAR - haloCenterAR;
                }
                else
                {
                    float2 uv = input.uv * 2.0 - 1.0;
                    float safeAspect = clamp(_AspectRatio, 0.25, 4.0);
                    float2 aspectScale = (safeAspect >= 1.0)
                        ? float2(1.0, safeAspect)
                        : float2(1.0 / safeAspect, 1.0);
                    rawP = uv * aspectScale;
                    if (isDynamicOptics)
                    {
                        // In modalita' Billboard applica un lieve decentramento interno contenuto nel quad
                        rawP += axisDir * (clamp(_OffAxisParallax * 0.28, -0.35, 0.35) * offAxis);
                    }
                    quadFade = 1.0 - smoothstep(0.92, 1.0, length(uv));
                }

                // Direzione angolare in coordinate schermo rispetto al centro dell'halo (protetta vicino a 0)
                float2 ringOffsetAR = pixelPosAR - haloCenterAR;
                float ringOffsetLen = length(ringOffsetAR);
                float2 ringDir = (ringOffsetLen > 1e-4) ? (ringOffsetAR / ringOffsetLen) : float2(1.0, 0.0);

                // Maschera d'arco a soglia mobile: a t = 0 e' esattamente 1.0 ovunque (360°),
                // fuori asse taglia rigorosamente a 0.0 il lato opposto senza alcun pavimento minimo.
                float arcSign = (_ArcSign >= 0.0) ? 1.0 : -1.0;
                float align = arcSign * dot(ringDir, axisDir);
                float arcStart = max(0.0, _ArcStartDist);
                float arcEnd = max(arcStart + 0.01, _ArcEndDist);
                float arcT = smoothstep(arcStart, arcEnd, dist);
                float arcFeather = max(0.001, _ArcFeather);
                float minThreshold = -1.0 - arcFeather;
                float threshold = lerp(minThreshold, _ArcMaxCutoff, arcT);
                float arcMask = isDynamicOptics
                    ? smoothstep(threshold - arcFeather, threshold + arcFeather, align)
                    : 1.0;

                // Maschera di pupilla/apertura circolare opzionale centrata sul centro ottico dello schermo
                float apertureDist = length(pixelPosAR);
                float apFeather = max(0.001, _ApertureFeather);
                float apRadius = max(0.01, _ApertureRadius);
                float apertureMask = 1.0 - smoothstep(apRadius - apFeather, apRadius + apFeather, apertureDist);
                float apertureFactor = isDynamicOptics
                    ? lerp(1.0, apertureMask, saturate(_ApertureClipStrength))
                    : 1.0;

                float haloClip = arcMask * apertureFactor;

                // Deformazione ellittica ("tilt" prospettico) lungo axisDir e perpDir
                float2 p = rawP;
                if (isDynamicOptics)
                {
                    float along = dot(rawP, axisDir);
                    float across = dot(rawP, perpDir);
                    float defAmt = saturate(_EllipseDeformStrength) * offAxis2;
                    float scaleAlong = max(0.35, 1.0 - defAmt * 0.48);
                    float scaleAcross = 1.0 + defAmt * 0.24;
                    p = axisDir * (along / scaleAlong) + perpDir * (across / scaleAcross);
                }
                float r = length(p);

                // Derivate screen-space calcolate PRIMA di qualsiasi branch/early-out (sicure su tutte le GPU)
                float pxFootprint = max(length(ddx(p)), length(ddy(p)));
                float angStep = pxFootprint / max(r, 0.05);
                float angStep01 = angStep * INV_TWO_PI;

                if (opticsVis <= 0.0005 || _Visibility <= 0.0005 || _OverallIntensity <= 0.0005)
                {
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);
                }
                if (!isScreenOptics && quadFade <= 0.0005)
                {
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);
                }

                // Variazione radiale parametrica di raggio e morbidezza del bordo fuori asse
                float baseRingRadius = clamp(_RingRadius, 0.1, 0.92) * haloScale * refSpan;
                float ringRadius = isDynamicOptics
                    ? max(0.03 * refSpan, baseRingRadius * (1.0 + _OffAxisRadiusVar * offAxis))
                    : baseRingRadius;

                float baseThickness = max(0.004, _RingThickness) * haloScale * refSpan;
                float thickness = isDynamicOptics
                    ? max(0.003 * refSpan, baseThickness * (1.0 + _OffAxisSoftnessVar * offAxis))
                    : baseThickness;

                float disp = _ChromaticShift * thickness * 0.35;
                float radialCA = isDynamicOptics
                    ? (_RadialChromaticAberration * 0.018 * refSpan * offAxis2)
                    : 0.0;
                float maxFeather = 1.0 + saturate(_StriationLengthVar) * 0.5 * saturate(_StriationStrength);
                float maxBandHalfWidth = thickness * 4.2 * maxFeather + abs(disp) + abs(radialCA) + 0.025 * haloScale * refSpan;

                float distToRing = abs(r - ringRadius);
                float hasInnerAmbient = (_InnerAmbientGlow > 0.001 && r < ringRadius) ? 1.0 : 0.0;
                bool evaluateHalo = (distToRing <= maxBandHalfWidth || hasInnerAmbient > 0.5);

                float time = _Time.y;
                float pulse = max(0.0, 1.0 + sin(time * _PulseSpeed) * _PulseStrength);

                // Fade progressivo per distanza camera
                float distFade = 1.0;
                if (_DistanceFadeEnabled > 0.5)
                {
                    float nEnd = max(0.0, _NearFadeEnd);
                    float nStart = max(nEnd + 0.05, _NearFadeStart);
                    float nearFade = smoothstep(nEnd, nStart, input.camDist);

                    float farFade = 1.0;
                    if (_FarFadeEnd > 0.001)
                    {
                        float fStart = max(0.0, _FarFadeStart);
                        float fEnd = max(fStart + 0.05, _FarFadeEnd);
                        farFade = 1.0 - smoothstep(fStart, fEnd, input.camDist);
                    }
                    distFade = nearFade * farFade;
                }

                float3 col = float3(0.0, 0.0, 0.0);
                float haloAlpha = 0.0;
                float ghostAlpha = 0.0;

                if (evaluateHalo && haloClip > 0.0)
                {
                    float centerSafeMask = smoothstep(0.0, 0.08 * haloScale * refSpan, r);
                    float2 safeDir = (r > 1e-4) ? (p / r) : float2(1.0, 0.0);
                    float angle = atan2(safeDir.y, safeDir.x);

                    float theta01 = frac((angle + _AngleOffset + time * _RotationSpeed) * INV_TWO_PI + 0.5);
                    float shimmerPhase = time * _ShimmerSpeed;

                    // Multi-scala striature radiali periodiche fitte e setose con attenuazione anti-aliasing (Nyquist)
                    float baseDensity = clamp(_StriationDensity, 12.0, 540.0);
                    float freqMacro = max(8.0, round(baseDensity * 0.12));
                    float freqMed   = max(24.0, round(baseDensity * 0.42));
                    float freqFine  = max(48.0, round(baseDensity * 1.00));
                    float freqMicro = max(96.0, round(baseDensity * 1.85));

                    float aaMacro = 1.0 - smoothstep(0.32, 0.75, freqMacro * angStep01);
                    float aaMed   = 1.0 - smoothstep(0.32, 0.75, freqMed   * angStep01);
                    float aaFine  = 1.0 - smoothstep(0.32, 0.75, freqFine  * angStep01);
                    float aaMicro = 1.0 - smoothstep(0.32, 0.75, freqMicro * angStep01);

                    float nMacro = lerp(0.5, PeriodicAngleNoise(theta01, freqMacro, 11.3), aaMacro);
                    float nMed   = lerp(0.5, PeriodicAngleNoise(theta01 + shimmerPhase * 0.004, freqMed, 47.7), aaMed);
                    float nFine  = lerp(0.5, PeriodicAngleNoise(theta01 - shimmerPhase * 0.007, freqFine, 131.9), aaFine);
                    float nMicro = lerp(0.5, PeriodicAngleNoise(theta01 + shimmerPhase * 0.011, freqMicro, 293.1), aaMicro);

                    float striationAmt = saturate(_StriationStrength);
                    float fiberRaw = nMacro * 0.08 + nMed * 0.14 + nFine * 0.36 + nMicro * 0.42;
                    float fiberCentered = (fiberRaw - 0.5) * 2.0;
                    float fiberMod = max(0.32, 1.0 + fiberCentered * striationAmt * 0.95);

                    float needleBase = saturate((nFine * 0.45 + nMicro * 0.55 - 0.46) * 2.2);
                    float needleHighlight = needleBase * needleBase * needleBase * striationAmt * 0.32;

                    float edgeFeatherVar = ((nMed - 0.5) * 0.32 + (nFine - 0.5) * 0.42 + (nMicro - 0.5) * 0.26) * striationAmt * saturate(_StriationLengthVar);
                    float arcTaper = lerp(1.0, 0.55 + 0.45 * saturate(align * 0.5 + 0.5), arcT * 0.65);
                    float localHalfWidth = max(0.002 * refSpan, thickness * (1.0 + edgeFeatherVar) * arcTaper);

                    // Micro-anelli concentrici opzionali
                    float microRing = 1.0;
                    if (_MicroRingStrength > 0.001)
                    {
                        float radNorm = (r - ringRadius) / max(0.003 * refSpan, thickness);
                        float wave = 0.5 + 0.5 * sin(radNorm * 14.0 - time * _ShimmerSpeed * 2.0);
                        microRing = lerp(1.0, 0.55 + 0.9 * wave, saturate(_MicroRingStrength));
                    }

                    // Profilo radiale a 3 canali con dispersione concentrica + aberrazione cromatica radiale lungo axisDir
                    float rR = length(p - axisDir * radialCA);
                    float rG = r;
                    float rB = length(p + axisDir * radialCA);

                    float baseSharp = clamp(_EdgeSharpness, 1.2, 5.0);
                    float sharpness = isDynamicOptics ? max(1.2, baseSharp * lerp(1.0, 0.78, offAxis)) : baseSharp;
                    float apron = max(0.0, _ApronStrength);
                    float bandR = EvaluateRingBand(rR - (ringRadius + disp), localHalfWidth, sharpness, apron);
                    float bandG = EvaluateRingBand(rG - ringRadius,          localHalfWidth, sharpness, apron);
                    float bandB = EvaluateRingBand(rB - (ringRadius - disp), localHalfWidth, sharpness, apron);

                    // Gradiente cromatico radiale: interno -> cresta -> esterno
                    float radT = (r - ringRadius) / max(0.003 * refSpan, localHalfWidth);
                    float innerMix = saturate(-radT * 0.95);
                    float outerMix = saturate(radT * 0.95);
                    float3 gradCol = _CoreColor.rgb;
                    gradCol = lerp(gradCol, _InnerColor.rgb, innerMix * innerMix);
                    gradCol = lerp(gradCol, _OuterColor.rgb, outerMix * outerMix);

                    float energyMod = (fiberMod + needleHighlight) * microRing;
                    float crestLift = saturate((bandG - 0.60) * 0.55 + needleHighlight * 0.65);
                    gradCol = lerp(gradCol, _CoreColor.rgb * 1.12, crestLift * 0.28);

                    float3 haloCol = float3(
                        gradCol.r * bandR,
                        gradCol.g * bandG,
                        gradCol.b * bandB
                    ) * energyMod;

                    // Alone interno opzionale per uso standalone (0.0 di default)
                    if (hasInnerAmbient > 0.5)
                    {
                        float innerNorm = saturate(r / max(0.05 * haloScale * refSpan, ringRadius));
                        float ambient = innerNorm * innerNorm * innerNorm * _InnerAmbientGlow;
                        haloCol += _InnerColor.rgb * ambient;
                    }

                    // Modulazione direzionale morbida opzionale
                    float dirRad = radians(_DirectionalAngle);
                    float dirAlign = abs(cos(angle - dirRad));
                    float dirMod = lerp(1.0, 0.58 + 0.65 * dirAlign * dirAlign, saturate(_DirectionalBias));

                    // Taglio netto a zero: arcMask * apertureFactor moltiplica tutto l'halo (incluso inner ambient), senza pavimento minimo
                    col += haloCol * dirMod * centerSafeMask * haloClip;
                    haloAlpha = saturate(max(bandR, max(bandG, bandB)) * centerSafeMask * haloClip);
                }

                // Ghost secondari lungo la retta lightUV <-> center (lato opposto alla sorgente: center - offset * k_i)
                if (isScreenOptics && _GhostIntensity > 0.001)
                {
                    float ghostPresence = smoothstep(0.02, 0.22, dist);
                    if (ghostPresence > 0.001)
                    {
                        float gScale = max(0.1, _GhostScale) * refSpan;
                        float gCA = _RadialChromaticAberration * 0.012 * refSpan;
                        float maxCoreC = max(0.001, max(_CoreColor.r, max(_CoreColor.g, _CoreColor.b)));
                        float3 baseSpectrum = lerp(float3(1.0, 1.0, 1.0), _CoreColor.rgb / maxCoreC, 0.45);

                        float3 ghostSum = float3(0.0, 0.0, 0.0);
                        ghostSum += EvaluateOpticalGhost(fragAR, -offsetAR * _GhostFactors.x, axisDir, perpDir, 0.036 * gScale, offAxis, offAxis2, _EllipseDeformStrength, gCA, 0.00, baseSpectrum * float3(0.62, 0.90, 1.12)) * 0.85;
                        ghostSum += EvaluateOpticalGhost(fragAR, -offsetAR * _GhostFactors.y, axisDir, perpDir, 0.058 * gScale, offAxis, offAxis2, _EllipseDeformStrength, gCA, 0.35, baseSpectrum * float3(1.05, 0.88, 0.65)) * 0.72;
                        ghostSum += EvaluateOpticalGhost(fragAR, -offsetAR * _GhostFactors.z, axisDir, perpDir, 0.028 * gScale, offAxis, offAxis2, _EllipseDeformStrength, gCA, 0.70, baseSpectrum * float3(0.75, 0.68, 1.18)) * 0.95;
                        ghostSum += EvaluateOpticalGhost(fragAR, -offsetAR * _GhostFactors.w, axisDir, perpDir, 0.088 * gScale, offAxis, offAxis2, _EllipseDeformStrength, gCA, 1.00, baseSpectrum * float3(0.55, 0.95, 0.85)) * 0.48;

                        float3 ghostContrib = ghostSum * (_GhostIntensity * ghostPresence);
                        col += ghostContrib;
                        ghostAlpha = saturate(max(ghostContrib.r, max(ghostContrib.g, ghostContrib.b)));
                    }
                }

                col *= pulse * distFade * input.framingFactor * quadFade * opticsVis;
                col *= max(0.0, _OverallIntensity) * saturate(_Visibility);

                // Occlusione analitica sferica: morbida sul centro sorgente in ScreenSpaceOptics,
                // taglio al limbo per-pixel in CameraBillboard / WorldPlane.
                float occFactor = 1.0;
                if (_OccluderEnabled > 0.5 && _OccluderRadius > 0.001)
                {
                    if (isScreenOptics)
                    {
                        occFactor = input.sourceOccFade;
                    }
                    else
                    {
                        float lenPos = length(input.posVS);
                        float3 rayDirVS = (lenPos > 0.001) ? (input.posVS / lenPos) : float3(0.0, 0.0, -1.0);
                        float3 occluderC = input.occluderCenterVS;
                        float occR = _OccluderRadius;
                        float r2 = occR * occR;
                        float cLen2 = dot(occluderC, occluderC);
                        float tProj = dot(occluderC, rayDirVS);

                        if (tProj > 0.0 && cLen2 > r2)
                        {
                            float d2 = max(0.0, cLen2 - tProj * tProj);
                            if (d2 < r2)
                            {
                                float tNear = tProj - sqrt(max(0.0, r2 - d2));
                                if (tNear < lenPos)
                                {
                                    float d = sqrt(d2);
                                    float edgeSoft = min(occR * 0.5, max(0.001, occR * 0.015));
                                    occFactor = smoothstep(occR - edgeSoft, occR, d);
                                }
                            }
                        }
                    }
                    col *= occFactor;
                }

                // Tetto massimo di luminanza anti-whiteout (protegge bloom mobile)
                float maxAllowed = max(0.5, _MaxOutputLuma);
                float maxLuma = max(col.r, max(col.g, col.b));
                if (maxLuma > maxAllowed)
                {
                    col *= (maxAllowed / max(0.0001, maxLuma));
                }

                // Guardia intervallare IEEE-754 anti-NaN / anti-Inf / anti-negativi (robusta contro fast-math)
                float safeMax = maxAllowed + 0.05;
                col.r = (col.r >= 0.0 && col.r <= safeMax) ? col.r : ((col.r > safeMax) ? maxAllowed : 0.0);
                col.g = (col.g >= 0.0 && col.g <= safeMax) ? col.g : ((col.g > safeMax) ? maxAllowed : 0.0);
                col.b = (col.b >= 0.0 && col.b <= safeMax) ? col.b : ((col.b > safeMax) ? maxAllowed : 0.0);

                if (isnan(col.r) || isinf(col.r) || col.r < 0.0) col.r = 0.0;
                if (isnan(col.g) || isinf(col.g) || col.g < 0.0) col.g = 0.0;
                if (isnan(col.b) || isinf(col.b) || col.b < 0.0) col.b = 0.0;

                float outAlpha = saturate(max(haloAlpha, ghostAlpha) * pulse * distFade * input.framingFactor * quadFade * opticsVis * occFactor * saturate(_Visibility));
                return half4((half3)col, (half)outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
