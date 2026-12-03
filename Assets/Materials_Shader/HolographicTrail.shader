Shader "Aetheris/HolographicTrail"
{
    Properties
    {
        [Header(Holographic Beam Colors)]
        [HDR]_BaseColor ("Halo / Aura Color", Color) = (1.0, 0.75, 0.15, 1.0)
        [HDR]_CoreColor ("Core Incandescent Center", Color) = (3.5, 3.2, 2.2, 1.0)
        _Intensity ("Master Glow Multiplier", Range(0.1, 10.0)) = 2.0

        [Header(Beam Profile Across Width)]
        _CoreWidth ("Core Width Ratio", Range(0.02, 0.8)) = 0.25
        _CoreIntensity ("Core Brightness", Range(0.5, 6.0)) = 2.5
        _HaloFalloff ("Halo Falloff Sharpness", Range(0.5, 5.0)) = 1.8
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.8)) = 0.4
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
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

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
            float _CoreWidth;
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
                // In TrailRenderer, texcoord.y va da 0.0 a 1.0 attraverso la LARGHEZZA della linea.
                // Il centro della linea è esattamente a y = 0.5.
                float distAcross = abs(i.texcoord.y - 0.5) * 2.0;

                if (distAcross > 1.0)
                {
                    discard;
                }

                // Maschera morbida antialiased ai bordi laterali
                float edgeMask = smoothstep(1.0, 1.0 - _EdgeSoftness, distAcross);

                // Alone luminoso diffuso laterale
                float halo = pow(saturate(1.0 - distAcross), _HaloFalloff) * edgeMask;

                // Core centrale incandescente (filamento laser / plasma puro)
                float coreDist = distAcross / max(_CoreWidth, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.5);

                float4 vCol = i.color;
                float3 baseGlow = _BaseColor.rgb * vCol.rgb;
                float3 coreGlow = _CoreColor.rgb * lerp(float3(1.0, 1.0, 1.0), vCol.rgb, 0.3);

                float3 finalRgb = (baseGlow * halo + coreGlow * (core * _CoreIntensity)) * _Intensity;
                float finalAlpha = saturate(halo * 0.85 + core) * edgeMask * _BaseColor.a * vCol.a;

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }

        Pass
        {
            Name "SRPDefaultUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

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
            float _CoreWidth;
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
                float distAcross = abs(i.texcoord.y - 0.5) * 2.0;

                if (distAcross > 1.0)
                {
                    discard;
                }

                float edgeMask = smoothstep(1.0, 1.0 - _EdgeSoftness, distAcross);
                float halo = pow(saturate(1.0 - distAcross), _HaloFalloff) * edgeMask;

                float coreDist = distAcross / max(_CoreWidth, 0.001);
                float core = pow(saturate(1.0 - coreDist), 2.5);

                float4 vCol = i.color;
                float3 baseGlow = _BaseColor.rgb * vCol.rgb;
                float3 coreGlow = _CoreColor.rgb * lerp(float3(1.0, 1.0, 1.0), vCol.rgb, 0.3);

                float3 finalRgb = (baseGlow * halo + coreGlow * (core * _CoreIntensity)) * _Intensity;
                float finalAlpha = saturate(halo * 0.85 + core) * edgeMask * _BaseColor.a * vCol.a;

                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }
    }
}
