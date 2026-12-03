Shader "Aetheris/CityBaseGround"
{
    Properties
    {
        _MainTex ("City Footprint Texture", 2D) = "white" {}
        [HDR]_CityNightColor ("City Night Glow", Color) = (1.8, 1.35, 0.8, 1.0)
        [HDR]_CityCoreColor ("Downtown Core Color", Color) = (2.8, 2.4, 1.9, 1.0)
        _CoreRadius ("Downtown Core Radius", Range(0.05, 0.8)) = 0.35
        _RadialFalloff ("Radial Edge Falloff", Range(0.2, 5.0)) = 1.8
        _DensityPower ("Suburban Density Decay", Range(0.5, 4.0)) = 1.5
        _MicroDetail ("Street Lights Detail", Range(0.0, 1.0)) = 0.5
        _Intensity ("Glow Intensity", Range(0.5, 5.0)) = 2.2
        
        [Header(Day Settings)]
        _CityDayColor ("City Day Ground", Color) = (0.22, 0.22, 0.25, 0.6)
        
        [Header(Sun Alignment)]
        _SunDirection ("Sun Direction", Vector) = (0,0,1,0)
        _PlanetPosition ("Planet Position", Vector) = (0,0,0,0)
        _TerminatorBias ("Day/Night Shift", Range(-1, 1)) = -0.1
        _TerminatorSoftness ("Day/Night Blend", Range(0.01, 1)) = 0.25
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

                // 2. Campionamento texture e luminosità silhouette
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                float mask = max(tex.r, max(tex.g, tex.b));
                if (tex.a > 0.0) mask = max(mask, tex.a);

                // Se la texture ha alpha o colore nullo, scarta subito
                if (mask <= 0.005 || radialEdge <= 0.001) discard;

                // 3. Decadimento organico della densità urbana dal centro verso le periferie
                float suburbanDensity = saturate(pow(saturate(1.0 - dist * 0.85), _DensityPower));

                // 4. Micro-struttura delle luci urbane (griglia di strade e blocchi illuminati)
                float2 gridCoord = i.texcoord * 50.0;
                float streetGrid = sin(gridCoord.x * 3.14159) * sin(gridCoord.y * 3.14159);
                streetGrid = smoothstep(0.1, 0.7, streetGrid * 0.5 + 0.5);
                float microNoise = frac(sin(dot(floor(gridCoord), float2(12.9898, 78.233))) * 43758.5453);
                float streetPattern = lerp(1.0, (streetGrid * 0.6 + microNoise * 0.7), _MicroDetail);

                // 5. Downtown Core (centro pulsante e luminoso ad alta intensità)
                float coreDist = saturate(1.0 - (dist / max(_CoreRadius, 0.001)));
                float coreFactor = smoothstep(0.0, 1.0, coreDist);
                float3 cityGlowColor = lerp(_CityNightColor.rgb, _CityCoreColor.rgb, coreFactor * 0.75);

                // 6. Terminatore Giorno/Notte rispetto al Sole
                float3 normalDir = normalize(i.worldPos - _PlanetPosition);
                float NdotL = dot(normalDir, _SunDirection);
                float dayMask = smoothstep(_TerminatorBias - _TerminatorSoftness, _TerminatorBias + _TerminatorSoftness, NdotL);

                // 7. Notte: luci cittadine organiche e calde
                float nightLum = mask * suburbanDensity * streetPattern * _Intensity;
                float3 nightRGB = cityGlowColor * nightLum;
                float nightA = saturate(mask * suburbanDensity * radialEdge * 1.6) * _CityNightColor.a;

                // 8. Giorno: terreno urbanizzato/industriale
                float3 dayRGB = _CityDayColor.rgb * tex.rgb;
                float dayA = mask * _CityDayColor.a * radialEdge;

                float4 finalColor;
                finalColor.rgb = lerp(nightRGB, dayRGB, dayMask);
                finalColor.a = lerp(nightA, dayA, dayMask) * i.color.a;

                return finalColor;
            }
            ENDCG
        }
    }
}
