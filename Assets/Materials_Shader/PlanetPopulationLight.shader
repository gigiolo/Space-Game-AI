Shader "Aetheris/PlanetPopulationLight_Procedural"
{
    Properties
    {
        [Header(Colors)]
        [HDR]_NightColor ("Night Glow Base Color", Color) = (0.2, 0.85, 1.0, 1.0)
        [HDR]_CoreColor ("Incandescent Core Color", Color) = (3.0, 3.0, 3.0, 1.0)
        _DayColor ("Day Outpost Color", Color) = (0.15, 0.15, 0.18, 0.8)
        
        [Header(System)]
        _SunDirection ("Sun Direction", Vector) = (0,0,1,0)
        _PlanetPosition ("Planet Position", Vector) = (0,0,0,0)
        
        [Header(Node Light Profile)]
        _CoreSize ("Core Radius Ratio", Range(0.05, 0.6)) = 0.25
        _CoreIntensity ("Core Brightness", Range(0.5, 6.0)) = 2.8
        _HaloFalloff ("Halo Falloff", Range(0.5, 4.0)) = 1.8
        _PulseScintillation ("Atmospheric Twinkle", Range(0.0, 0.5)) = 0.08
        
        [Header(Terminator)]
        _TerminatorBias ("Day/Night Shift", Range(-1, 1)) = -0.05
        _TerminatorSoftness ("Day/Night Blend", Range(0.01, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -3, -3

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
            float _CoreSize;
            float _CoreIntensity;
            float _HaloFalloff;
            float _PulseScintillation;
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
                // Calcolo distanza radiale dal centro del billboard (0 al centro, 1 al perimetro)
                float2 centeredUV = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float dist = length(centeredUV);

                if (dist > 1.0) discard;

                // Maschera circolare morbida antialiased
                float circleEdge = smoothstep(1.0, 0.85, dist);

                // Alone luminoso diffuso (atmosferico)
                float halo = pow(saturate(1.0 - dist), _HaloFalloff) * circleEdge;

                // Core centrale incandescente
                float coreDist = dist / max(_CoreSize, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.5);

                // Scintillio atmosferico (twinkle)
                float twinkle = 1.0 + _PulseScintillation * sin(_Time.y * 6.0 + i.worldPos.x * 77.0 + i.worldPos.z * 133.0);

                // Colore base del nodo (ereditato dal vertex color passato dallo script)
                float3 baseLightColor = i.color.rgb;
                if (max(max(baseLightColor.r, baseLightColor.g), baseLightColor.b) < 0.05) {
                    baseLightColor = _NightColor.rgb;
                }

                // Il core conserva lucentezza HDR ma riflette la tonalità scelta
                float3 coreTinted = lerp(_CoreColor.rgb, baseLightColor * _CoreColor.rgb, 0.35);
                float3 nightGlow = (baseLightColor * halo + coreTinted * (core * _CoreIntensity)) * twinkle;
                float nightAlpha = saturate(halo * 0.9 + core * 0.8);

                // Terminatore Giorno/Notte
                float3 normalDir = normalize(i.worldPos - _PlanetPosition);
                float3 sunDir = normalize(_SunDirection);
                float NdotL = dot(normalDir, sunDir);
                float dayMask = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // Di giorno: cupola visibile sulla roccia
                float dayDome = smoothstep(0.7, 0.5, dist);
                float3 dayColor = _DayColor.rgb;
                float dayAlpha = dayDome * _DayColor.a;

                float4 finalColor;
                finalColor.rgb = lerp(nightGlow, dayColor, dayMask);
                finalColor.a = lerp(nightAlpha, dayAlpha, dayMask) * i.color.a;

                return finalColor;
            }
            ENDCG
        }
    }
}
