Shader "Aetheris/SuperCondenserCore"
{
    Properties
    {
        [Header(Core Base and Thermal Palette)]
        [MainColor] _BaseColor ("Base Containment Tint", Color) = (0.08, 0.14, 0.22, 1.0)
        [HDR] _EmissionColor ("Energy Body Color (HDR)", Color) = (0.35, 1.19, 1.40, 1.0)
        [HDR] _CoreHotColor ("Incandescent Center Color (HDR)", Color) = (1.65, 2.25, 2.60, 1.0)

        [Header(Volumetric Depth Profile)]
        _CorePower ("Center Focus Power", Range(0.8, 6.0)) = 2.6
        _CoreHotStrength ("Center Hot Strength", Range(0.0, 2.5)) = 1.05
        _BodyContrast ("Plasma Depth Contrast", Range(0.2, 2.0)) = 0.85
        _RimPower ("Containment Rim Power", Range(1.2, 8.0)) = 3.2
        _RimStrength ("Containment Rim Strength", Range(0.0, 2.0)) = 0.58

        [Header(Animated Plasma and Flow)]
        _PlasmaScale ("Plasma Noise Scale", Range(1.5, 10.0)) = 3.8
        _PlasmaSpeed ("Plasma Rotation Speed", Range(0.0, 4.0)) = 0.65
        _EnergyLevel ("Energy Activity (Script)", Range(0.0, 1.0)) = 0.35
        _EfficiencyFactor ("Thermal Efficiency (Script)", Range(0.0, 1.0)) = 1.0
        _FlowWavePhase ("Upward Flow Wave Phase (Script)", Float) = 0.0
        _AbsorptionPulse ("Absorption Pulse (Script)", Range(0.0, 1.5)) = 0.0

        [Header(Directional Lighting and Planetshine)]
        _SpecularStrength ("Containment Specular Strength", Range(0.0, 1.5)) = 0.55
        _SpecularPower ("Containment Specular Sharpness", Range(8.0, 128.0)) = 44.0
        _PlanetDirection ("Planet Direction (World)", Vector) = (0, -1, 0, 0)
        _PlanetBounceColor ("Planet Bounce Color", Color) = (0.28, 0.52, 0.72, 1.0)
        _PlanetBounceIntensity ("Planet Bounce Intensity", Range(0.0, 2.0)) = 0.42

        [Header(Power State)]
        _PowerProgress ("Power Progress (0=Dark Base, 1=Fully Lit)", Range(0.0, 1.0)) = 1.0

        [Header(Fade Transparency)]
        _FadeAlpha ("Fade Alpha", Range(0.0, 1.0)) = 1.0
        _FadeGlowIntensity ("Fade Glow Intensity", Float) = 0.0
        [HDR] _FadeGlowColor ("Fade Glow Color", Color) = (0.0, 0.85, 1.0, 1.0)

        [Header(Hologram Mode)]
        _HologramBlend ("Hologram Blend", Range(0.0, 1.0)) = 0.0
        [HDR] _HologramColor ("Hologram Color", Color) = (0.0, 0.85, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry+5"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite On
        ZTest LEqual
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _CoreHotColor;
            float _CorePower;
            float _CoreHotStrength;
            float _BodyContrast;
            float _RimPower;
            float _RimStrength;
            float _PlasmaScale;
            float _PlasmaSpeed;
            float _EnergyLevel;
            float _EfficiencyFactor;
            float _FlowWavePhase;
            float _AbsorptionPulse;
            float _SpecularStrength;
            float _SpecularPower;
            float4 _PlanetDirection;
            float4 _PlanetBounceColor;
            float _PlanetBounceIntensity;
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

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float Noise3D(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);

            float n000 = Hash31(i + float3(0, 0, 0));
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));

            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);

            float nxy0 = lerp(nx00, nx10, f.y);
            float nxy1 = lerp(nx01, nx11, f.y);

            return lerp(nxy0, nxy1, f.z);
        }

        float3 RotateY(float3 p, float angle)
        {
            float s = sin(angle);
            float c = cos(angle);
            return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 viewDirWS  : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 dirOS      : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, float4(1, 0, 0, 1));

                output.positionCS = posInputs.positionCS;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                output.positionWS = posInputs.positionWS;
                output.dirOS = normalize(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);

                float3 normalWS = SafeNormalize(input.normalWS);
                float3 viewDirWS = SafeNormalize(input.viewDirWS);
                float3 dirOS = SafeNormalize(input.dirOS);
                float ndotv = saturate(dot(normalWS, viewDirWS));

                // --- 1. Illuminazione direzionale reale + specular + planetshine ---
                Light mainLight = GetMainLight();
                float3 lightDir = SafeNormalize(mainLight.direction);
                float ndotl = saturate(dot(normalWS, lightDir));
                float wrapDiffuse = saturate(ndotl * 0.65 + 0.35);
                float shadowAtten = mainLight.shadowAttenuation;

                float3 halfDir = SafeNormalize(lightDir + viewDirWS);
                float ndoth = saturate(dot(normalWS, halfDir));
                float spec = pow(ndoth, _SpecularPower) * (0.25 + 0.75 * ndotl) * shadowAtten * _SpecularStrength;

                float3 planetDir = SafeNormalize(_PlanetDirection.xyz);
                if (dot(planetDir, planetDir) < 0.1)
                {
                    planetDir = float3(0.0, -1.0, 0.0);
                }
                float planetDot = saturate(dot(normalWS, planetDir) * 0.5 + 0.5);
                float3 planetBounce = _PlanetBounceColor.rgb * (planetDot * _PlanetBounceIntensity);

                float3 unpoweredLit = _BaseColor.rgb * (mainLight.color * (ndotl * shadowAtten * 0.72 + 0.28) + planetBounce * 0.6 + float3(0.04, 0.05, 0.06))
                                    + mainLight.color * (spec * 0.55);

                // --- 2. Profondità volumetrica (centro incandescente -> fascia profonda -> rim contenimento) ---
                float energy = saturate(_EnergyLevel);
                float eff = saturate(_EfficiencyFactor);
                float speedMult = lerp(0.85, 2.35, energy) * lerp(0.45, 1.0, eff);
                float t = _Time.y * _PlasmaSpeed * speedMult;

                // Due strati di plasma 3D contro-rotanti con leggera deriva verso il Polo Nord
                float3 pA = RotateY(dirOS, t) * _PlasmaScale + float3(0.0, -t * 0.55, 0.0);
                float nA = Noise3D(pA);

                float3 pB = RotateY(dirOS, -t * 0.72 + 1.7) * (_PlasmaScale * 1.95) + float3(nA * 0.85, -t * 0.85, 2.1);
                float nB = Noise3D(pB);

                float plasmaField = saturate(nA * 0.58 + nB * 0.42);
                // Filamenti incandescenti contrastati contro sacche più dense
                float filament = smoothstep(0.32, 0.82, plasmaField);
                float vein = 1.0 - abs(plasmaField * 2.0 - 1.0);
                vein = pow(saturate(vein), 4.0);

                // Profilo radiale sferico: centro caldo, corpo più profondo al medio raggio, rim Fresnel definito
                float coreFocus = pow(ndotv, _CorePower);
                float midDepth = smoothstep(0.10, 0.88, ndotv);
                float rim = pow(1.0 - ndotv, _RimPower);
                // Leggero "scavo" attorno ai bordi intermedi per staccare il nucleo dalla sfera piatta
                float sphericalSculpt = lerp(0.36, 1.0, midDepth) * lerp(0.55, 1.15, wrapDiffuse);

                // --- 3. Onde energetiche ascendenti dal Polo Sud (flusso in ingresso dal pianeta) ---
                float wave1 = sin(dirOS.y * 5.6 - _FlowWavePhase + nA * 1.4);
                float wave2 = sin(dirOS.y * 10.5 - _FlowWavePhase * 1.6 - nB * 1.2);
                float upwardWave = pow(saturate(wave1 * 0.5 + 0.5), 5.0) * 0.72
                                 + pow(saturate(wave2 * 0.5 + 0.5), 7.0) * 0.40;
                float waveWeight = (0.22 + 0.78 * energy) + _AbsorptionPulse * 0.65;

                // Bagliore di assorbimento sull'emisfero inferiore (punto di impatto delle particelle)
                float southIntake = pow(saturate(-dirOS.y * 0.65 + 0.35), 2.0) * (_AbsorptionPulse * 0.75);

                // --- 4. Composizione cromatica coerente ---
                float3 deepBodyColor = _BaseColor.rgb * 0.65 + _EmissionColor.rgb * 0.28;
                float bodyMod = lerp(1.0 - _BodyContrast * 0.48, 1.0 + _BodyContrast * 0.42, filament);
                float3 plasmaBody = lerp(deepBodyColor, _EmissionColor.rgb, saturate(midDepth * 0.65 + filament * 0.55))
                                  * bodyMod * sphericalSculpt;

                // Vene e onde energetiche
                float veinEnergy = vein * (0.30 + 0.45 * energy) + upwardWave * waveWeight * 0.55 + southIntake;
                float3 energyStreaks = lerp(_EmissionColor.rgb, _CoreHotColor.rgb, 0.45) * veinEnergy;

                // Centro incandescente + modulazione dal plasma
                float hotMask = coreFocus * (0.72 + 0.38 * plasmaField) * _CoreHotStrength * lerp(0.55, 1.15, eff);
                float3 hotCore = _CoreHotColor.rgb * hotMask;

                // Rim di contenimento leggermente più luminoso sul lato illuminato, ma leggibile anche sul lato in ombra
                float rimLightFactor = lerp(0.42, 1.18, ndotl * 0.75 + planetDot * 0.35);
                float3 rimGlow = _EmissionColor.rgb * (rim * _RimStrength * rimLightFactor);

                // Speculare del campo magnetico di contenimento + leggero bounce del pianeta
                float3 poweredColor = plasmaBody
                                    + energyStreaks
                                    + hotCore
                                    + rimGlow
                                    + _PlanetBounceColor.rgb * (planetDot * _PlanetBounceIntensity * 0.28)
                                    + lerp(mainLight.color, _CoreHotColor.rgb, 0.35) * (spec * (0.65 + 0.35 * rim));

                float power = saturate(_PowerProgress);
                float3 finalColor = lerp(unpoweredLit, poweredColor, power);

                // Compatibilità transizione cantiere (StationConstructionVisualController)
                if (_HologramBlend > 0.001)
                {
                    float scanline = sin(input.positionWS.y * 25.0 + _Time.y * 5.0) * 0.15 + 0.85;
                    float3 holoLight = _HologramColor.rgb * (_BaseColor.rgb * 0.4 + 0.5) * scanline;

                    float materialize = 1.0 - saturate(_HologramBlend);
                    float noiseVal = Noise3D(input.dirOS * 3.5) * 0.7 + Noise3D(input.dirOS * 11.0) * 0.3;
                    float edgeWidth = 0.22;
                    float dissolveThreshold = materialize * (1.0 + edgeWidth * 2.0) - edgeWidth;
                    float solidMask = smoothstep(noiseVal - edgeWidth, noiseVal + edgeWidth, dissolveThreshold);
                    float edgeGlow = solidMask * (1.0 - solidMask) * 4.0;

                    float holoFactor = saturate(lerp(1.0 - solidMask, saturate(_HologramBlend), 0.25));
                    finalColor = lerp(finalColor, holoLight, holoFactor);
                    finalColor += _HologramColor.rgb * (edgeGlow * 0.75);
                }

                if (_FadeGlowIntensity > 0.001 && _FadeAlpha > 0.001 && _FadeAlpha < 0.999)
                {
                    float pulse = sin(_FadeAlpha * 3.14159265);
                    finalColor += _FadeGlowColor.rgb * (_FadeGlowIntensity * pulse);
                }

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float4 CustomGetShadowPositionHClip(float3 positionOS, float3 normalWS)
            {
                float3 positionWS = TransformObjectToWorld(positionOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, float4(1, 0, 0, 1));
                output.positionCS = CustomGetShadowPositionHClip(input.positionOS.xyz, normalInput.normalWS);
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                ApplyDitherFade(input.positionCS);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
