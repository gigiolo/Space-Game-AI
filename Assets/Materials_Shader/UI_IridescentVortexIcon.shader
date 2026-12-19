Shader "UI/IridescentVortexIcon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _VortexTime ("Animation Time", Float) = 0.0
        _IridescenceSpeed ("Iridescence Speed", Range(0.1, 8.0)) = 2.2
        _IridescenceIntensity ("Iridescence Pastel Intensity", Range(0.0, 0.85)) = 0.36
        _SpiralTwist ("Spiral Iridescence Twist", Range(0.0, 8.0)) = 3.2
        _SheenStrength ("White Specular Sheen", Range(0.0, 1.0)) = 0.55
        _HaloStrength ("Soft Luminous Halo Strength", Range(0.0, 1.0)) = 0.38
        _HaloSpread ("Soft Luminous Halo Spread (Texels)", Range(0.0, 4.0)) = 1.6
        _SpriteUVRect ("Sprite Outer UV Rect", Vector) = (0, 0, 1, 1)

        // Standard Unity UI Masking & Stencil properties
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _VortexTime;
            float _IridescenceSpeed;
            float _IridescenceIntensity;
            float _SpiralTwist;
            float _SheenStrength;
            float _HaloStrength;
            float _HaloSpread;
            float4 _SpriteUVRect;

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

            // Campiona l'alpha dello sprite restando rigorosamente dentro i bordi UV dello sprite
            // per evitare artefatti di clamping sui pixel al margine della texture o di uno SpriteAtlas.
            half SampleSafeAlpha(float2 uv)
            {
                if (uv.x <= _SpriteUVRect.x || uv.x >= _SpriteUVRect.z ||
                    uv.y <= _SpriteUVRect.y || uv.y >= _SpriteUVRect.w)
                {
                    return 0.0h;
                }
                return (tex2D(_MainTex, uv) + _TextureSampleAdd).a;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // 1. Campionamento nitido dello sprite principale
                half4 baseTex = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                half coreAlpha = baseTex.a;

                // 2. Alone morbido opzionale intorno ai bracci del vortice per dare profondità dietro l'icona statica
                half haloAlpha = 0.0h;
                if (_HaloStrength > 0.001 && _HaloSpread > 0.001)
                {
                    float2 stepUV = _MainTex_TexelSize.xy * _HaloSpread;
                    float2 diagUV = stepUV * 0.7071;

                    half sum = 0.0h;
                    sum += SampleSafeAlpha(IN.texcoord + float2( stepUV.x,  0.0));
                    sum += SampleSafeAlpha(IN.texcoord + float2(-stepUV.x,  0.0));
                    sum += SampleSafeAlpha(IN.texcoord + float2( 0.0,  stepUV.y));
                    sum += SampleSafeAlpha(IN.texcoord + float2( 0.0, -stepUV.y));
                    sum += SampleSafeAlpha(IN.texcoord + float2( diagUV.x,  diagUV.y));
                    sum += SampleSafeAlpha(IN.texcoord + float2(-diagUV.x,  diagUV.y));
                    sum += SampleSafeAlpha(IN.texcoord + float2( diagUV.x, -diagUV.y));
                    sum += SampleSafeAlpha(IN.texcoord + float2(-diagUV.x, -diagUV.y));

                    haloAlpha = saturate((sum * 0.125h) * _HaloStrength);
                }

                half combinedAlpha = saturate(max(coreAlpha, haloAlpha));
                if (combinedAlpha <= 0.001h)
                {
                    return fixed4(0, 0, 0, 0);
                }

                // 3. Coordinate polari normalizzate rispetto al centro dello sprite (0.5, 0.5)
                float2 rectSize = max(_SpriteUVRect.zw - _SpriteUVRect.xy, float2(0.0001, 0.0001));
                float2 localUV = (IN.texcoord - _SpriteUVRect.xy) / rectSize;
                float2 centered = localUV - float2(0.5, 0.5);

                float radius = length(centered) * 2.0; // 0 al centro -> ~1 ai bordi
                float angle01 = atan2(centered.y, centered.x) * 0.15915494 + 0.5; // [0..1]

                // Tempo effettivo: usa _VortexTime se aggiornato da C#, altrimenti fallback su _Time.y
                float t = (abs(_VortexTime) > 0.0001) ? _VortexTime : _Time.y;

                // 4. Palette "Bianco Cangiante Iridescente" (madreperla / prisma luminoso su base bianca pura)
                // Due armoniche angolari + avvitamento radiale creano riflessi cangianti lungo i bracci della spirale.
                float phase = angle01 * 2.0 + radius * (_SpiralTwist * 0.25) - t * (_IridescenceSpeed * 0.22);
                half3 spectralWave = 0.5h + 0.5h * cos(6.2831853h * (phase + half3(0.0h, 0.333h, 0.667h)));

                // Seconda onda fine opalescente (ciano ghiaccio / lavanda / rosa perla)
                float secondaryPhase = angle01 * 3.0 - radius * 0.45 + t * (_IridescenceSpeed * 0.14);
                half3 secondaryWave = 0.5h + 0.5h * cos(6.2831853h * (secondaryPhase + half3(0.15h, 0.52h, 0.80h)));
                half3 prismPastel = lerp(spectralWave, secondaryWave, 0.35h);

                // Base bianca pura con sfumatura pastello iridescente controllata (resta sempre luminosa e bianca)
                half3 pearlescentWhite = lerp(half3(1.0h, 1.0h, 1.0h), prismPastel, saturate(_IridescenceIntensity));

                // 5. Riflesso speculare bianco diamante che scorre lungo il vortice
                float sheenWave = 0.5 + 0.5 * cos(6.2831853 * (angle01 * 2.0 - radius * 0.6 + t * (_IridescenceSpeed * 0.30)));
                half sheen = pow(saturate((half)sheenWave), 3.0h) * saturate(_SheenStrength);
                pearlescentWhite = lerp(pearlescentWhite, half3(1.0h, 1.0h, 1.0h), sheen);

                // Il nucleo nitido dei tratti è ancora più bianco-brillante, mentre l'alone esterno conserva più iridescenza
                half coreWeight = saturate(coreAlpha);
                half3 finalRGB = lerp(pearlescentWhite, lerp(pearlescentWhite, half3(1.0h, 1.0h, 1.0h), 0.28h), coreWeight);

                half4 outCol;
                outCol.rgb = saturate(finalRGB * IN.color.rgb);
                outCol.a = combinedAlpha * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(outCol.a - 0.001);
                #endif

                return outCol;
            }
            ENDCG
        }
    }
}
