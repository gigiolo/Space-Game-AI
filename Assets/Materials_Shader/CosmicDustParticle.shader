Shader "Aetheris/CosmicDustParticle"
{
    Properties
    {
        [MainTexture] _MainTex ("Dust Texture", 2D) = "white" {}
        [MainColor] _Color ("Dust Color", Color) = (0.65, 0.68, 0.72, 0.85)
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
        
        Blend SrcAlpha OneMinusSrcAlpha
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
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                fixed4 vCol = (dot(v.color, fixed4(1, 1, 1, 1)) < 0.001) ? fixed4(1, 1, 1, 1) : v.color;
                o.color = vCol * _Color;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                // Salvaguardia circolare per particelle: se la texture fosse priva di alpha periferico,
                // assicura una decadenza radiale morbida evitando qualsiasi spigolo squadrato
                float2 centered = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float r2 = dot(centered, centered);
                float radialFalloff = saturate(1.0 - r2);
                float a = tex.a * ((tex.a < 0.99) ? 1.0 : radialFalloff);
                return fixed4(i.color.rgb * tex.rgb, i.color.a * a);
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
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                fixed4 vCol = (dot(v.color, fixed4(1, 1, 1, 1)) < 0.001) ? fixed4(1, 1, 1, 1) : v.color;
                o.color = vCol * _Color;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                float2 centered = (i.texcoord - float2(0.5, 0.5)) * 2.0;
                float r2 = dot(centered, centered);
                float radialFalloff = saturate(1.0 - r2);
                float a = tex.a * ((tex.a < 0.99) ? 1.0 : radialFalloff);
                return fixed4(i.color.rgb * tex.rgb, i.color.a * a);
            }
            ENDCG
        }
    }
    FallBack "Sprites/Default"
}
