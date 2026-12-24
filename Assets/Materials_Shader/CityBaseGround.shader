Shader "Aetheris/CityBaseGround"
{
    Properties
    {
        _MainTex ("AI Footprint Mask", 2D) = "white" {}
        [HDR]_CityNightColor ("AI Lattice Night Glow", Color) = (0.20, 0.78, 0.95, 0.85)
        [HDR]_CityCoreColor ("AI Node Core Glow", Color) = (0.55, 0.95, 1.0, 1.0)
        _CoreRadius ("Node Core Radius", Range(0.05, 0.8)) = 0.28
        _RadialFalloff ("Radial Edge Falloff", Range(0.2, 5.0)) = 0.85
        _DensityPower ("Lattice Density Decay", Range(0.5, 4.0)) = 1.15
        _MicroDetail ("AI Circuit Lattice Detail", Range(0.0, 1.0)) = 0.85
        _Intensity ("Night Glow Intensity", Range(0.2, 5.0)) = 1.65
        
        [Header(Day Settings)]
        _CityDayColor ("AI Day Surface Tint", Color) = (0.52, 0.55, 0.60, 0.72)
        _PlanetColorBlend ("Planet Color Blend (Day)", Range(0.0, 1.0)) = 0.70
        _PlanetNightTint ("Planet Color Blend (Night)", Range(0.0, 0.5)) = 0.15
        
        [Header(Sun Alignment)]
        _SunDirection ("Sun Direction", Vector) = (0,0,1,0)
        _PlanetPosition ("Planet Position", Vector) = (0,0,0,0)
        _TerminatorBias ("Day/Night Shift", Range(-1, 1)) = -0.05
        _TerminatorSoftness ("Day/Night Blend", Range(0.01, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _CityNightColor;
            float4 _CityCoreColor;
            float _CoreRadius;
            float _RadialFalloff;
            float _DensityPower;
            float _MicroDetail;
            float _Intensity;

            float4 _CityDayColor;
            float _PlanetColorBlend;
            float _PlanetNightTint;
            float3 _SunDirection;
            float3 _PlanetPosition;
            float _TerminatorBias;
            float _TerminatorSoftness;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Distanza radiale normalizzata dal centro della quad (0 al centro, 1 ai bordi)
                float2 centeredUV = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float dist = length(centeredUV);

                // 1. Sfumatura radiale perimetrale configurabile tramite _RadialFalloff
                float radialEdge = saturate(pow(saturate(1.0 - dist), _RadialFalloff));

                // 2. Campionamento maschera esterna con boost morbido sui filamenti esterni + inviluppo esagonale
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                float texLum = max(tex.r, max(tex.g, tex.b));
                float rawTexMask = texLum * tex.a;
                float boostedTexMask = pow(saturate(rawTexMask), 0.45);

                float2 ap = abs(centeredUV);
                float hexDist = max(ap.x * 0.8660254 + ap.y * 0.5, ap.y);
                float hexEnvelope = smoothstep(0.98, 0.30, hexDist);

                float mask = saturate(max(boostedTexMask, hexEnvelope * 0.55));

                // Se la maschera o il bordo radiale sono nulli, scarta subito
                if (mask <= 0.005 || radialEdge <= 0.001) discard;

                // 3. Decadimento della densità dal nodo centrale verso il perimetro
                float latticeDensity = saturate(pow(saturate(1.0 - dist * 0.80), _DensityPower));

                // 4. Micro-struttura sintetica/IA: reticolo esagonale-polare e condotti concentrici
                float angle = atan2(centeredUV.y, centeredUV.x);
                float hexSector = abs(frac((angle / 6.2831853) * 6.0 + 0.5) - 0.5) * 2.0;
                float subSector = abs(frac((angle / 6.2831853) * 18.0 + 0.5) - 0.5) * 2.0;
                float radialConduits = smoothstep(0.16, 0.02, hexSector) * 0.85 +
                                       smoothstep(0.12, 0.015, subSector) * smoothstep(0.18, 0.45, dist) * 0.45;

                float ringPhase = frac(hexDist * 4.5);
                float hexRings = smoothstep(0.15, 0.025, abs(ringPhase - 0.5) * 2.0);
                float junctionNodes = saturate(hexRings * smoothstep(0.24, 0.03, hexSector) * 1.4);

                float rawCircuit = saturate(radialConduits * 0.70 + hexRings * 0.65 + junctionNodes * 0.65);
                float aiPattern = lerp(0.35, rawCircuit, _MicroDetail);
                float dataPulse = 0.90 + 0.10 * sin(_Time.y * 1.8 - hexDist * 9.0 + i.worldPos.x * 7.0 + i.worldPos.z * 7.0);

                // 5. Nucleo sintetico attorno all'emitter
                float coreDist = saturate(1.0 - (dist / max(_CoreRadius, 0.001)));
                float coreFactor = smoothstep(0.0, 1.0, coreDist);
                float3 nightBaseTint = lerp(_CityNightColor.rgb, i.color.rgb, _PlanetNightTint);
                float3 aiGlowColor = lerp(nightBaseTint, _CityCoreColor.rgb, coreFactor * 0.70);

                // 6. Terminatore Giorno/Notte rispetto al Sole
                float3 normalDir = normalize(i.worldPos - _PlanetPosition);
                float3 sunDir = normalize(_SunDirection);
                float NdotL = dot(normalDir, sunDir);
                float dayMask = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // 7. Notte: tracce energetiche IA con spazi vuoti trasparenti (nessuna chiazza nera)
                float nightLum = mask * latticeDensity * aiPattern * _Intensity * dataPulse;
                float3 nightRGB = aiGlowColor * nightLum;
                float nightA = saturate((aiPattern * 0.85 + coreFactor * 0.55) * mask * latticeDensity * radialEdge * 1.45) * _CityNightColor.a;

                // 8. Giorno: tracce IA in tenue grigio-acciaio tinto con i colori del pianeta, leggibili anche su ghiaccio chiaro
                float3 blendedDayTint = lerp(_CityDayColor.rgb, i.color.rgb, _PlanetColorBlend);
                float3 dayRGB = blendedDayTint * lerp(1.08, 0.78, rawCircuit);
                float dayPad = smoothstep(0.95, 0.15, dist) * 0.20;
                float dayLines = (rawCircuit * 0.90 + coreFactor * 0.50) * radialEdge;
                float dayA = saturate(max(dayPad * mask, dayLines * saturate(mask * 1.35))) * _CityDayColor.a;

                float4 finalColor;
                finalColor.rgb = lerp(nightRGB, dayRGB, dayMask);
                finalColor.a = lerp(nightA, dayA, dayMask) * i.color.a;

                return finalColor;
            }
            ENDCG
        }
    }
}
