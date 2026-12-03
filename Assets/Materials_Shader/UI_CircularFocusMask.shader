Shader "UI/CircularFocusMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Center ("Center (UV)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius", Range(0.0, 1.5)) = 0.0
        _Feather ("Edge Feather", Range(0.001, 0.2)) = 0.04
        _AspectRatio ("Aspect Ratio (H/W)", Float) = 1.777778
        _BlurIntensity ("Blur Intensity", Range(0.5, 8.0)) = 2.5
        _RingColor ("Focus Ring Color", Color) = (0.39, 0.88, 1.0, 0.85)
        _RingWidth ("Focus Ring Width", Range(0.0, 0.05)) = 0.008

        // UI Masking standard properties
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float4 _Center;
            float _Radius;
            float _Feather;
            float _AspectRatio;
            float _BlurIntensity;
            fixed4 _RingColor;
            float _RingWidth;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Calcolo della distanza radiale con correzione Aspect Ratio per garantire un cerchio perfetto
                float2 uvOffset = IN.texcoord - _Center.xy;
                uvOffset.y *= _AspectRatio;
                float dist = length(uvOffset);

                // DENTRO IL CERCHIO (dist < _Radius): la texture sfocata diventa trasparente (alpha = 0), svelando il gioco nitido
                // FUORI DAL CERCHIO (dist > _Radius): la texture sfocata rimane visibile (alpha = 1)
                float blurAlpha = smoothstep(_Radius, _Radius + _Feather, dist);

                half4 col = half4(0, 0, 0, 0);

                // Calcolo multi-tap solo dove l'immagine sfocata è effettivamente visibile
                if (dist > _Radius - 0.002)
                {
                    float2 texel = _MainTex_TexelSize.xy * _BlurIntensity;

                    half4 sum = 0;
                    // Campionamento 8-tap (4 diagonali + 4 assiali) per un blur ottico morbido ed evidente
                    sum += tex2D(_MainTex, IN.texcoord + float2(-texel.x, -texel.y));
                    sum += tex2D(_MainTex, IN.texcoord + float2( texel.x, -texel.y));
                    sum += tex2D(_MainTex, IN.texcoord + float2(-texel.x,  texel.y));
                    sum += tex2D(_MainTex, IN.texcoord + float2( texel.x,  texel.y));

                    sum += tex2D(_MainTex, IN.texcoord + float2(-texel.x * 2.0, 0.0));
                    sum += tex2D(_MainTex, IN.texcoord + float2( texel.x * 2.0, 0.0));
                    sum += tex2D(_MainTex, IN.texcoord + float2(0.0, -texel.y * 2.0));
                    sum += tex2D(_MainTex, IN.texcoord + float2(0.0,  texel.y * 2.0));

                    col = (sum * 0.125 + _TextureSampleAdd) * IN.color;

                    // L'alpha dell'overlay DEVE essere pilotata da blurAlpha e da IN.color.a,
                    // NON dal canale alpha della texture catturata (che nello spazio/skybox è 0)!
                    col.a = blurAlpha * IN.color.a;
                }

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                // ANELLO OTTICO DI MESSA A FUOCO (Focus Ring) lungo il perimetro del cerchio
                if (_RingWidth > 0.0001 && _Radius > 0.002)
                {
                    float ringDist = abs(dist - _Radius);
                    float ringAlpha = 1.0 - smoothstep(0.0, _RingWidth, ringDist);
                    ringAlpha = saturate(ringAlpha * _RingColor.a);

                    col.rgb += _RingColor.rgb * ringAlpha;
                    col.a = max(col.a, ringAlpha);
                }

                return col;
            }
            ENDCG
        }
    }
}
