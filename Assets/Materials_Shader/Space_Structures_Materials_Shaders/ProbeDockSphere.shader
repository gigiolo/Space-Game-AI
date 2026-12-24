Shader "Aetheris/ProbeDockSphere"
{
    Properties
    {
        [Header(Surface Textures)]
        [MainTexture] _BaseMap ("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color Tint (Dark Hull)", Color) = (0.42, 0.44, 0.48, 1.0)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 0.35
        _MaskMap ("Mask Map (R:Met, G:AO, B:Det, A:Smooth)", 2D) = "white" {}

        [Header(Dark Aerospace PBR)]
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.18
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.22
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        _DeepSpaceAmbient ("Deep Space Ambient Floor", Range(0.0, 0.2)) = 0.055

        [Header(Planetshine Secondary Bounce)]
        _PlanetDirection ("Planet Direction (World)", Vector) = (0, -1, 0, 0)
        _PlanetBounceColor ("Planet Bounce Color", Color) = (0.35, 0.28, 0.22, 1.0)
        _PlanetBounceIntensity ("Planet Bounce Intensity", Range(0.0, 1.0)) = 0.22

        [Header(Subtle Silhouette Rim)]
        _RimColor ("Rim Light Color", Color) = (0.72, 0.76, 0.82, 1.0)
        _RimPower ("Rim Fresnel Power", Range(1.0, 10.0)) = 4.6
        _RimIntensity ("Rim Intensity", Range(0.0, 1.0)) = 0.24

        [Header(Outer Hull Panel Seams)]
        _OuterLonSegments ("Outer Meridian Seams", Range(4, 24)) = 12
        _OuterSeamStrength ("Outer Seam Darkening", Range(0.0, 0.6)) = 0.26

        [Header(Collar and Bore Interior)]
        _CollarTint ("Fillet Collar Tint", Color) = (0.70, 0.74, 0.78, 1.0)
        _BoreInteriorTint ("Bore Interior Tint", Color) = (0.10, 0.11, 0.14, 1.0)

        [Header(Inner Longitudinal Amber Stripes)]
        [HDR] _AccentColor ("Inner Stripe Color (Warm Amber)", Color) = (1.15, 0.78, 0.18, 1.0)
        _ApertureRingWidth ("Aperture Ring Width", Range(0.015, 0.14)) = 0.055
        _ApertureRingIntensity ("Aperture Ring Intensity (Closed)", Range(0.0, 4.0)) = 1.60
        _SecondaryRingPos ("Secondary Outer Ring Position", Range(0.60, 0.96)) = 0.87
        _SecondaryRingWidth ("Secondary Outer Ring Width", Range(0.006, 0.06)) = 0.020
        _SecondaryRingIntensity ("Secondary Outer Ring Intensity", Range(0.0, 2.0)) = 0.60
        _EqDashCount ("Equatorial Dash Count", Range(4, 32)) = 12
        _EqDashDuty ("Equatorial Dash Fill Ratio", Range(0.15, 0.80)) = 0.42
        _EqDashWidth ("Equatorial Dash Half Width", Range(0.010, 0.10)) = 0.032
        _EqDashIntensity ("Equatorial Dash Intensity", Range(0.0, 2.0)) = 0.50
        _StripeCount ("Longitudinal Stripe Count", Range(4, 24)) = 12
        _StripeWidth ("Longitudinal Stripe Width", Range(0.04, 0.30)) = 0.12
        _StripeBaseIntensity ("Stripe Base Intensity (Open)", Range(0.0, 2.5)) = 1.125
        _StripeActiveBoost ("Stripe Transit Pulse Boost", Range(0.0, 3.0)) = 0.85
        _PulseSpeed ("Gentle Pulse Speed", Range(0.2, 6.0)) = 2.2

        [Header(Transit Pulse Boost)]
        _TransitActive ("Transit Active (0..1)", Range(0.0, 1.0)) = 0.0

        [Header(Planet Facing Asymmetry)]
        _PlanetFacingEnabled ("Enable Planet Facing Split", Range(0.0, 1.0)) = 1.0
        _FacingSoftness ("Transition Softness", Range(0.10, 1.0)) = 0.45
        _InnerDashDuty ("Inner Arc Fill (1 = Solid)", Range(0.25, 1.0)) = 1.0
        _InnerEqWidthScale ("Inner Arc Width Scale", Range(1.0, 4.0)) = 1.85
        _InnerEqIntensityScale ("Inner Arc Intensity Scale", Range(0.5, 3.5)) = 1.65
        _OuterDashDutyScale ("Outer Dash Fill Scale", Range(0.15, 1.0)) = 0.55
        _OuterEqWidthScale ("Outer Dash Width Scale", Range(0.25, 1.2)) = 0.65
        _OuterEqIntensityScale ("Outer Dash Intensity Scale", Range(0.0, 1.2)) = 0.50
        _InnerPolarRingScale ("Inner Polar Ring Scale", Range(0.5, 3.0)) = 1.65
        _OuterPolarRingScale ("Outer Polar Ring Scale", Range(0.0, 1.2)) = 0.45
        _DockCenterWS ("Dock Center WS (Auto)", Vector) = (0, 0, 0, 0)
        _ToPlanetDirWS ("To Planet Dir WS (Auto)", Vector) = (0, 0, 0, 0)

        [Header(Station Construction Compatibility)]
        _PowerProgress ("Power Progress", Range(0.0, 1.0)) = 1.0
        _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        _FadeGlowIntensity ("Fade Glow Intensity", Float) = 0.0
        [HDR] _FadeGlowColor ("Fade Glow Color", Color) = (0.0, 0.85, 1.0, 1.0)
        _HologramBlend ("Hologram Blend", Range(0.0, 1.0)) = 0.0
        [HDR] _HologramColor ("Hologram Color", Color) = (0.0, 0.85, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite On
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv0          : TEXCOORD0;
                float2 uv1          : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float3 tangentWS    : TEXCOORD3;
                float3 bitangentWS  : TEXCOORD4;
                float3 positionWS   : TEXCOORD5;
                float3 viewDirWS    : TEXCOORD6;
                float3 geomNormalWS : TEXCOORD7;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DeepSpaceAmbient;

                float4 _PlanetDirection;
                float4 _PlanetBounceColor;
                float _PlanetBounceIntensity;

                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;

                float _OuterLonSegments;
                float _OuterSeamStrength;

                float4 _CollarTint;
                float4 _BoreInteriorTint;

                float4 _AccentColor;
                float _ApertureRingWidth;
                float _ApertureRingIntensity;
                float _SecondaryRingPos;
                float _SecondaryRingWidth;
                float _SecondaryRingIntensity;
                float _EqDashCount;
                float _EqDashDuty;
                float _EqDashWidth;
                float _EqDashIntensity;
                float _StripeCount;
                float _StripeWidth;
                float _StripeBaseIntensity;
                float _StripeActiveBoost;
                float _PulseSpeed;

                float _TransitActive;

                float _PlanetFacingEnabled;
                float _FacingSoftness;
                float _InnerDashDuty;
                float _InnerEqWidthScale;
                float _InnerEqIntensityScale;
                float _OuterDashDutyScale;
                float _OuterEqWidthScale;
                float _OuterEqIntensityScale;
                float _InnerPolarRingScale;
                float _OuterPolarRingScale;
                float4 _DockCenterWS;
                float4 _ToPlanetDirWS;

                float _PowerProgress;
                float _FadeAlpha;
                float _FadeGlowIntensity;
                float4 _FadeGlowColor;
                float _HologramBlend;
                float4 _HologramColor;
            CBUFFER_END

            static const float dither8x8[64] = {
                 0.0/64.0, 32.0/64.0,  8.0/64.0, 40.0/64.0,  2.0/64.0, 34.0/64.0, 10.0/64.0, 42.0/64.0,
                48.0/64.0, 16.0/64.0, 56.0/64.0, 24.0/64.0, 50.0/64.0, 18.0/64.0, 58.0/64.0, 26.0/64.0,
                12.0/64.0, 44.0/64.0,  4.0/64.0, 36.0/64.0, 14.0/64.0, 46.0/64.0,  6.0/64.0, 38.0/64.0,
                60.0/64.0, 28.0/64.0, 52.0/64.0, 20.0/64.0, 62.0/64.0, 30.0/64.0, 54.0/64.0, 22.0/64.0,
                 3.0/64.0, 35.0/64.0, 11.0/64.0, 43.0/64.0,  1.0/64.0, 33.0/64.0,  9.0/64.0, 41.0/64.0,
                51.0/64.0, 19.0/64.0, 59.0/64.0, 27.0/64.0, 49.0/64.0, 17.0/64.0, 57.0/64.0, 25.0/64.0,
                15.0/64.0, 47.0/64.0,  7.0/64.0, 39.0/64.0, 13.0/64.0, 45.0/64.0,  5.0/64.0, 37.0/64.0,
                63.0/64.0, 31.0/64.0, 55.0/64.0, 23.0/64.0, 61.0/64.0, 29.0/64.0, 53.0/64.0, 21.0/64.0
            };

            void ApplyDitherFade(float4 positionCS)
            {
                if (_FadeAlpha >= 0.999) return;
                if (_FadeAlpha <= 0.001) clip(-1.0);

                uint2 pixelPos = uint2(positionCS.xy) % 8;
                float threshold = dither8x8[pixelPos.y * 8 + pixelPos.x];
                clip(_FadeAlpha - threshold);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.uv0 = TRANSFORM_TEX(input.uv0, _BaseMap);
                output.uv1 = input.uv1;
                output.normalWS = normInputs.normalWS;
                output.geomNormalWS = normInputs.normalWS;
                output.tangentWS = normInputs.tangentWS;
                output.bitangentWS = normInputs.bitangentWS;
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);

                float zoneId = input.uv1.x;
                float localParam = input.uv1.y; // 0:[-1..1] lat, 1:[0..1] sfera->cilindro, 2:[-1..1] y/yLip

                bool isOuter = zoneId < 0.5;
                bool isCollar = (zoneId >= 0.5) && (zoneId < 1.5);
                bool isBore = zoneId >= 1.5;

                // -------------------------------------------------------------
                // 1. Normali, Albedo e Maschere PBR (Scafo Scuro come Anello)
                // -------------------------------------------------------------
                float3 normalWS = normalize(input.normalWS);
                float3 geomNormalWS = normalize(input.geomNormalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                float4 bumpSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv0);
                if (_BumpScale > 0.001 && !isBore)
                {
                    float3 normalTS = UnpackNormalScale(bumpSample, _BumpScale);
                    float3x3 tbn = float3x3(input.tangentWS, input.bitangentWS, normalWS);
                    normalWS = SafeNormalize(TransformTangentToWorld(normalTS, tbn));
                }

                float4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv0);
                float3 surfaceAlbedo = albedoTex.rgb * _BaseColor.rgb;
                float4 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv0);

                float metallic = maskSample.r * _Metallic;
                float ao = lerp(1.0, maskSample.g, _OcclusionStrength);
                float smoothness = maskSample.a * _Smoothness;

                float3 emission = float3(0.0, 0.0, 0.0);
                float powerVis = saturate(_PowerProgress) * (1.0 - saturate(_HologramBlend));
                float transitBoostMask = saturate(_TransitActive);

                // Maschera direzionale in world space: +1 = faccia rivolta verso il pianeta, 0 = lato esterno
                float3 toPlanet = _ToPlanetDirWS.xyz;
                float hasPlanetDir = step(0.1, dot(toPlanet, toPlanet));
                float3 fromDockCenter = input.positionWS - _DockCenterWS.xyz;
                float distSq = dot(fromDockCenter, fromDockCenter);
                float3 dirFromCenterWS = distSq > 1e-6 ? fromDockCenter * rsqrt(distSq) : float3(0.0, 0.0, 0.0);
                float planetDotRaw = dot(dirFromCenterWS, toPlanet * (hasPlanetDir > 0.5 ? rsqrt(max(1e-6, dot(toPlanet, toPlanet))) : 1.0));
                float facingBlend = smoothstep(-_FacingSoftness, _FacingSoftness, planetDotRaw) * saturate(_PlanetFacingEnabled) * hasPlanetDir;
                float asymActive = saturate(_PlanetFacingEnabled) * hasPlanetDir;

                // Parametri dinamici differenziati tra lato pianeta (ampio/continuo) e lato esterno (minimale)
                float polarRingScale = lerp(1.0, lerp(_OuterPolarRingScale, _InnerPolarRingScale, facingBlend), asymActive);
                float effEqWidth = lerp(_EqDashWidth, lerp(_EqDashWidth * _OuterEqWidthScale, _EqDashWidth * _InnerEqWidthScale, facingBlend), asymActive);
                float effEqDuty = lerp(_EqDashDuty, lerp(_EqDashDuty * _OuterDashDutyScale, _InnerDashDuty, facingBlend), asymActive);
                float effEqIntensity = lerp(_EqDashIntensity, lerp(_EqDashIntensity * _OuterEqIntensityScale, _EqDashIntensity * _InnerEqIntensityScale, facingBlend), asymActive);

                // Derivate calcolate fuori dai rami dinamici (sicuro su D3D11 / Vulkan / GLES3)
                float lonU = frac(input.uv0.x * 0.5 * max(4.0, round(_OuterLonSegments)));
                float lonDist = min(lonU, 1.0 - lonU);
                float lonAA = max(0.012, fwidth(lonDist) * 1.4);

                float eqDist = abs(localParam);
                float eqAA = max(0.015, fwidth(eqDist) * 1.4);

                float secRingDist = abs(eqDist - _SecondaryRingPos);
                float secRingAA = max(0.008, fwidth(eqDist) * 1.4);

                float eqDashCount = max(4.0, round(_EqDashCount));
                float eqDashCoord = input.uv0.x * 0.5 * eqDashCount;
                float eqDashDist = abs(frac(eqDashCoord) - 0.5);
                float eqDashAA = max(0.015, fwidth(eqDashCoord) * 1.35);

                float collarRingDist = abs(localParam - 0.07);
                float collarAA = max(0.015, fwidth(localParam) * 1.4);

                float stripeCount = max(4.0, round(_StripeCount));
                float stripeCoord = input.uv0.x * 0.5 * stripeCount;
                float stripeU = frac(stripeCoord);
                float stripeDist = abs(stripeU - 0.5);
                float stripeAA = max(0.015, fwidth(stripeCoord) * 1.35);

                if (isOuter)
                {
                    // Sfera scura liscia/pannellata + secondo anello concentrico sottile attorno al bordo di apertura
                    float lonSeam = 1.0 - smoothstep(0.022 - lonAA, 0.022 + lonAA, lonDist);
                    float eqSeam = 1.0 - smoothstep(0.022 - eqAA, 0.022 + eqAA, eqDist);
                    float seamMask = saturate(max(lonSeam, eqSeam));

                    surfaceAlbedo *= lerp(1.0, 1.0 - _OuterSeamStrength, seamMask);
                    ao *= lerp(1.0, 0.74, seamMask);

                    // Doppio anello concentrico esterno: più evidente verso il pianeta, minimale verso lo spazio
                    float secRingMask = 1.0 - smoothstep(_SecondaryRingWidth - secRingAA, _SecondaryRingWidth + secRingAA, secRingDist);
                    float secBreath = 0.85 + 0.15 * sin(_Time.y * (_PulseSpeed * 0.75) - 0.6);
                    float secOpenBoost = lerp(1.0, 1.25, transitBoostMask);
                    emission += _AccentColor.rgb * (secRingMask * _SecondaryRingIntensity * polarRingScale * secBreath * secOpenBoost * powerVis);

                    // Corona equatoriale: fusa in un ampio arco continuo verso il pianeta, tacche minimali all'esterno
                    float eqBandMask = 1.0 - smoothstep(effEqWidth - eqAA, effEqWidth + eqAA, eqDist);
                    float eqDashHalf = effEqDuty * 0.5;
                    float eqSegMask = (effEqDuty >= 0.99)
                        ? 1.0
                        : (1.0 - smoothstep(eqDashHalf - eqDashAA, eqDashHalf + eqDashAA, eqDashDist));
                    float eqOpenBoost = lerp(1.0, 1.30, transitBoostMask);
                    float eqBreath = 0.88 + 0.12 * sin(_Time.y * (_PulseSpeed * 0.6));
                    emission += _AccentColor.rgb * (eqBandMask * eqSegMask * effEqIntensity * eqBreath * eqOpenBoost * powerVis);
                }
                else if (isCollar)
                {
                    // Fillet scuro satinato di transizione sfera -> cilindro
                    surfaceAlbedo *= _CollarTint.rgb;
                    metallic = saturate(metallic + 0.14);
                    smoothness = saturate(smoothness + 0.05);

                    float outerGroove = 1.0 - smoothstep(0.02, 0.07, abs(localParam - 0.07));
                    surfaceAlbedo *= lerp(1.0, 0.60, outerGroove);

                    // Sottile anello luminoso sul bordo dell'apertura (più marcato verso il pianeta)
                    float apRingMask = 1.0 - smoothstep(_ApertureRingWidth - collarAA, _ApertureRingWidth + collarAA, collarRingDist);
                    float apBreath = 0.85 + 0.15 * sin(_Time.y * (_PulseSpeed * 0.75));
                    float apOpenBoost = lerp(1.0, 1.35, transitBoostMask);
                    emission += _AccentColor.rgb * (apRingMask * _ApertureRingIntensity * polarRingScale * apBreath * apOpenBoost * powerVis);
                }
                else
                {
                    // Faccia interna del toroide: scura opaca + STRISCE LONGITUDINALI AMBRA pulsanti
                    surfaceAlbedo = _BoreInteriorTint.rgb * lerp(0.78, 1.08, albedoTex.r);
                    metallic = 0.28;
                    smoothness = 0.24;

                    // Profondità del canale
                    ao *= lerp(0.55, 1.0, abs(localParam));

                    // Maschera strisce longitudinali (raggi verticali)
                    float halfW = _StripeWidth * 0.5;
                    float stripeMask = 1.0 - smoothstep(halfW - stripeAA, halfW + stripeAA, stripeDist);

                    // Dissolvenza morbida alle estremità del tunnel così restano contenute nella faccia interna
                    float verticalFade = smoothstep(0.98, 0.72, abs(localParam));

                    // Pulsazione dolce e sobria (leggero sfasamento per striscia per un effetto organico da hangar)
                    float stripeId = floor(stripeCoord);
                    float breathe = 0.72 + 0.28 * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed + stripeId * 0.55));
                    float activeBoost = 1.0 + transitBoostMask * _StripeActiveBoost;
                    float intensity = _StripeBaseIntensity * breathe * activeBoost;

                    emission += _AccentColor.rgb * (stripeMask * verticalFade * intensity * powerVis);
                }

                // -------------------------------------------------------------
                // 2. Illuminazione PBR Diretta + Planetshine (stesso stile Anello)
                // -------------------------------------------------------------
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float3 lightColor = min(mainLight.color, float3(1.35, 1.35, 1.35));

                float NdotL = saturate(dot(normalWS, lightDir));
                float shadowAtten = isBore ? 0.30 : mainLight.shadowAttenuation;
                float directDiffuse = NdotL * shadowAtten;

                float3 halfDir = SafeNormalize(lightDir + viewDirWS);
                float NdotH = saturate(dot(normalWS, halfDir));
                float specPower = exp2(8.0 * smoothness + 1.0);
                float specNorm = (specPower + 8.0) / (8.0 * 3.14159265);
                float spec = pow(NdotH, specPower) * specNorm * NdotL * shadowAtten;

                float3 f0 = lerp(float3(0.04, 0.04, 0.04), surfaceAlbedo, metallic);
                float3 directSpecular = min(spec * lightColor * f0 * ao, float3(0.50, 0.50, 0.50));

                float3 planetDir = SafeNormalize(_PlanetDirection.xyz);
                if (dot(planetDir, planetDir) < 0.1)
                {
                    planetDir = float3(0.0, -1.0, 0.0);
                }
                float planetDot = saturate(dot(normalWS, -planetDir) * 0.5 + 0.5);
                float3 planetLight = _PlanetBounceColor.rgb * (planetDot * _PlanetBounceIntensity * (isBore ? 0.35 : 1.0));

                float3 spaceAmbient = float3(_DeepSpaceAmbient, _DeepSpaceAmbient, _DeepSpaceAmbient);
                float3 totalDiffuse = surfaceAlbedo * ((lightColor * directDiffuse) + planetLight + spaceAmbient) * ao;

                float geomNdotV = saturate(dot(geomNormalWS, viewDirWS));
                float oneMinusNdotV = max(0.0001, 1.0 - geomNdotV);

                float3 rimLighting = float3(0.0, 0.0, 0.0);
                if (!isBore && _RimIntensity > 0.001)
                {
                    float fresnel = pow(oneMinusNdotV, _RimPower);
                    float rimLightFactor = saturate(NdotL * 0.6 + 0.4);
                    rimLighting = _RimColor.rgb * (fresnel * _RimIntensity * rimLightFactor * ao);
                }

                float3 finalColor = totalDiffuse + directSpecular + rimLighting + emission;

                // -------------------------------------------------------------
                // 3. Compatibilità Ologramma Cantiere & Fade Glow
                // -------------------------------------------------------------
                if (_HologramBlend > 0.001)
                {
                    float holoFresnel = pow(oneMinusNdotV, 2.0);
                    float scanline = sin(input.positionWS.y * 28.0 + _Time.y * 5.0) * 0.15 + 0.85;
                    float3 holoTint = _HologramColor.rgb * (surfaceAlbedo * 0.45 + 0.25);
                    float3 holoGlow = _HologramColor.rgb * (holoFresnel * 1.4 + 0.25) * scanline;
                    float3 holoFinal = holoTint + holoGlow;

                    float materialize = 1.0 - saturate(_HologramBlend);
                    finalColor = lerp(holoFinal, finalColor, materialize);
                }

                if (_FadeGlowIntensity > 0.001)
                {
                    float fadeFresnel = pow(oneMinusNdotV, 2.5);
                    finalColor += _FadeGlowColor.rgb * (fadeFresnel * _FadeGlowIntensity);
                }

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
