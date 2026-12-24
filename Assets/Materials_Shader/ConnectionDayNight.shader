Shader "Aetheris/ConnectionDayNight_Procedural"
{
    Properties
    {
        [Header(Colors)]
        [HDR]_NightColor ("Night Plasma Color (Glow)", Color) = (0.2, 0.85, 1.0, 1.0)
        [HDR]_CoreColor ("Energy Core Multiplier (Hot Center)", Color) = (2.0, 2.0, 2.0, 1.0)
        _DayColor ("Day Conduit Color (Physical)", Color) = (0.12, 0.12, 0.14, 0.85)
        
        [Header(System)]
        _SunDirection ("Sun Direction", Vector) = (0,0,1,0)
        _PlanetPosition ("Planet Position", Vector) = (0,0,0,0)
        
        [Header(Beam Profile)]
        _NightIntensity ("Master Night Intensity", Range(0.0, 5.0)) = 1.0
        _CoreWidth ("Core Width Ratio", Range(0.02, 0.8)) = 0.22
        _CoreIntensity ("Core Intensity", Range(0.0, 5.0)) = 1.2
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 4.0)) = 1.6
        _EdgeSoftness ("Line Edge Softness", Range(0.0, 1.0)) = 0.6
        
        [Header(Energy Flow Dynamics)]
        _PulseSpeed ("Energy Pulse Speed", Float) = 3.5
        _PulseFrequency ("Energy Pulse Frequency", Float) = 16.0
        _PulseIntensity ("Energy Pulse Intensity", Range(0.0, 2.0)) = 0.4
        _JitterSpeed ("Plasma Jitter Speed", Float) = 16.0
        
        [Header(Fading Settings)]
        _TerminatorBias ("Day/Night Shift", Range(-1, 1)) = -0.05
        _TerminatorSoftness ("Day/Night Blend", Range(0.01, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        
        Blend SrcAlpha OneMinusSrcAlpha 
        ZWrite Off
        Cull Off
        Offset -2, -2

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

            float4 _NightColor;
            float4 _CoreColor;
            float4 _DayColor;
            float3 _SunDirection;
            float3 _PlanetPosition;
            float _NightIntensity;
            float _CoreWidth;
            float _CoreIntensity;
            float _HaloFalloff;
            float _EdgeSoftness;
            float _PulseSpeed;
            float _PulseFrequency;
            float _PulseIntensity;
            float _JitterSpeed;
            float _TerminatorBias;
            float _TerminatorSoftness;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 1. Profilo trasversale (0 al centro del fascio, 1 ai bordi)
                float distFromCenter = abs(i.texcoord.y - 0.5) * 2.0;

                // 2. Raccordo longitudinale morbido ai nodi estremi
                float sinX = sin(saturate(i.texcoord.x) * 3.14159265);
                float endCapFade = pow(sinX, 0.35);

                // 3. Caduta morbida dell'alone di plasma
                float edgeFade = smoothstep(1.0, 1.0 - _EdgeSoftness, distFromCenter);
                float halo = pow(saturate(1.0 - distFromCenter), _HaloFalloff) * edgeFade;

                // 4. Filamento centrale incandescente (Core)
                float coreDist = distFromCenter / max(_CoreWidth, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.5);

                // 5. Onde ed impulsi di energia in movimento lungo il condotto
                float wave1 = sin(i.texcoord.x * _PulseFrequency - _Time.y * _PulseSpeed);
                float wave2 = sin(i.texcoord.x * (_PulseFrequency * 0.618) - _Time.y * (_PulseSpeed * 1.382) + 1.8);
                // Onde morbide non aggressive (senza blocchi bianchi duri)
                float packet = saturate(pow(max(0.0, wave1), 3.0) * 0.7 + pow(max(0.0, wave2), 4.0) * 0.6);
                
                // Micro-vibrazione del plasma
                float jitter = 0.95 + 0.05 * sin(_Time.y * _JitterSpeed + i.texcoord.x * 50.0);

                // 6. Colore Notturno: TUTTI gli elementi (core, alone e onde) scalano proporzionalmente con _NightColor e _NightIntensity!
                float3 baseNight = _NightColor.rgb * _NightIntensity;
                
                // Alone di plasma colorato
                float3 plasmaHalo = baseNight * halo * jitter;
                
                // Core interno: sfuma verso _CoreColor ma SCALA con baseNight (se baseNight è scuro o spento, il core si spegne!)
                float3 hotCore = lerp(baseNight, baseNight * _CoreColor.rgb, 0.7) * (core * _CoreIntensity);
                
                // Onde d'energia: racchiuse organicamente nel fascio (core + halo) invece di essere strisce piatte uniformi
                float pulseCrossProfile = saturate(core * 0.85 + halo * 0.35);
                float3 pulse = lerp(baseNight, baseNight * _CoreColor.rgb, 0.5) * (packet * _PulseIntensity * pulseCrossProfile);

                float3 nightGlow = (plasmaHalo + hotCore + pulse);
                float nightAlpha = saturate(halo * 0.95 + core * 0.85 + packet * _PulseIntensity * 0.25) * endCapFade;

                // 7. Calcolo Giorno / Notte rispetto al Sole
                float3 normalDir = normalize(i.worldPos - _PlanetPosition);
                float3 sunDir = normalize(_SunDirection);
                float NdotL = dot(normalDir, sunDir);
                float dayMask = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // 8. Aspetto Diurno (Condotto fisico opaco sul terreno)
                float conduitProfile = smoothstep(1.0, 0.25, distFromCenter) * endCapFade;
                float3 dayColor = _DayColor.rgb;
                float dayAlpha = conduitProfile * _DayColor.a;

                // 9. Miscelazione finale
                float4 finalColor;
                finalColor.rgb = lerp(nightGlow, dayColor, dayMask);
                finalColor.a = lerp(nightAlpha, dayAlpha, dayMask) * i.color.a;

                return finalColor;
            }
            ENDCG
        }
    }
}
