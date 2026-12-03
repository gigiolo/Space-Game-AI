Shader "Aetheris/ProbeGlowParticle"
{
    Properties
    {
        [Header(Colors and Glow)]
        [HDR]_BaseColor ("Halo / Base Color", Color) = (1.0, 0.75, 0.15, 1.0)
        [HDR]_CoreColor ("Core Incandescent Color", Color) = (3.0, 2.8, 2.0, 1.0)
        _Intensity ("Master Glow Multiplier", Range(0.1, 10.0)) = 1.8

        [Header(Radial Profile)]
        _CoreSize ("Core Radius Ratio", Range(0.01, 0.8)) = 0.32
        _CoreIntensity ("Core Brightness", Range(0.0, 6.0)) = 2.6
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 5.0)) = 1.8
        _EdgeSoftness ("Outer Edge Softness", Range(0.01, 0.6)) = 0.25
    }
    SubShader
    {
        Tags 
        { 
            "Queue"="Transparent+50" 
            "IgnoreProjector"="True" 
            "RenderType"="Transparent" 
            "RenderPipeline"="UniversalPipeline"
            "PreviewType"="Plane"
        }
        
        Blend SrcAlpha One
        ColorMask RGB
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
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
            };

            float4 _BaseColor;
            float4 _CoreColor;
            float _Intensity;
            float _CoreSize;
            float _CoreIntensity;
            float _HaloFalloff;
            float _EdgeSoftness;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                // Se il particle system non fornisce un colore valido, usa bianco pieno
                fixed4 vCol = (dot(v.color, fixed4(1, 1, 1, 1)) < 0.001) ? fixed4(1, 1, 1, 1) : v.color;
                o.color = vCol;
                o.texcoord = v.texcoord;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Coordinate radiali centrate: (0,0) al centro, 1.0 al bordo
                float2 centeredUV = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float dist = length(centeredUV);

                if (dist > 1.0)
                {
                    discard;
                }

                // Maschera circolare morbida antialiased al perimetro
                float circleEdge = smoothstep(1.0, 1.0 - _EdgeSoftness, dist);

                // Alone esterno diffuso
                float halo = pow(saturate(1.0 - dist), _HaloFalloff) * circleEdge;

                // Nucleo interno incandescente
                float coreDist = dist / max(_CoreSize, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.2);

                // Tintura con vertex color del ParticleSystem
                float4 pCol = i.color;
                float3 baseGlow = _BaseColor.rgb * pCol.rgb;
                float3 coreGlow = _CoreColor.rgb * lerp(float3(1.0, 1.0, 1.0), pCol.rgb, 0.35);

                float3 finalRgb = (baseGlow * halo + coreGlow * (core * _CoreIntensity)) * _Intensity;
                float finalAlpha = saturate(halo * 0.8 + core) * circleEdge * _BaseColor.a * pCol.a;

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }

        Pass
        {
            Name "SRPDefaultUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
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
            };

            float4 _BaseColor;
            float4 _CoreColor;
            float _Intensity;
            float _CoreSize;
            float _CoreIntensity;
            float _HaloFalloff;
            float _EdgeSoftness;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                fixed4 vCol = (dot(v.color, fixed4(1, 1, 1, 1)) < 0.001) ? fixed4(1, 1, 1, 1) : v.color;
                o.color = vCol;
                o.texcoord = v.texcoord;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 centeredUV = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float dist = length(centeredUV);

                if (dist > 1.0)
                {
                    discard;
                }

                float circleEdge = smoothstep(1.0, 1.0 - _EdgeSoftness, dist);
                float halo = pow(saturate(1.0 - dist), _HaloFalloff) * circleEdge;

                float coreDist = dist / max(_CoreSize, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.2);

                float4 pCol = i.color;
                float3 baseGlow = _BaseColor.rgb * pCol.rgb;
                float3 coreGlow = _CoreColor.rgb * lerp(float3(1.0, 1.0, 1.0), pCol.rgb, 0.35);

                float3 finalRgb = (baseGlow * halo + coreGlow * (core * _CoreIntensity)) * _Intensity;
                float finalAlpha = saturate(halo * 0.8 + core) * circleEdge * _BaseColor.a * pCol.a;

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }
    }
}
