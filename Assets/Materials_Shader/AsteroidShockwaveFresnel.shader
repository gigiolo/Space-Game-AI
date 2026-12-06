Shader "Aetheris/AsteroidShockwaveFresnel"
{
    Properties
    {
        [Header(Plasma Bubble Colors)]
        [HDR] _RimColor ("Plasma Rim Color", Color) = (0.40, 0.90, 1.0, 1.0)
        [HDR] _HotEdgeColor ("Hot Outer Crest Color", Color) = (1.0, 0.98, 0.92, 1.0)

        [Header(Fresnel Profile)]
        _RimWidth ("Rim Width (Radial Fraction)", Range(0.03, 0.40)) = 0.16
        _RimIntensity ("Glow Intensity (HDR)", Range(0.5, 12.0)) = 5.5
        _InnerOpacity ("Interior Residual Opacity", Range(0.0, 0.15)) = 0.015

        [Header(Runtime Animation)]
        _Fade ("Fade Multiplier", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+30"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _RimColor;
                float4 _HotEdgeColor;
                float _RimWidth;
                float _RimIntensity;
                float _InnerOpacity;
                float _Fade;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vertexInput.positionCS;
                output.normalWS = normalInput.normalWS;
                output.viewDirWS = _WorldSpaceCameraPos.xyz - vertexInput.positionWS;

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                float NdotV = saturate(dot(normalWS, viewDirWS));

                // Raggio apparente normalizzato sulla sfera (0 = centro, 1 = bordo esterno)
                // Garantisce uno spessore costante e leggibile indipendentemente dall'angolo di camera
                float radial = sqrt(saturate(1.0 - NdotV * NdotV));

                float width = clamp(_RimWidth, 0.03, 0.45);
                float innerEdge = 1.0 - width;
                float crestPoint = 1.0 - width * 0.22;

                // Rampa interna ripida + sfumatura esterna anti-aliasing sul contorno
                float rise = smoothstep(innerEdge, crestPoint, radial);
                float outerFeather = 1.0 - smoothstep(crestPoint, 1.0, radial);
                float ring = rise * outerFeather;

                // Cresta bianco-calda al picco del bordo
                float hotCrest = pow(ring, 2.2);

                // Interno quasi invisibile
                float innerFill = _InnerOpacity * smoothstep(0.0, innerEdge, radial);

                float mask = saturate(ring + innerFill);
                float3 plasmaCol = lerp(_RimColor.rgb, _HotEdgeColor.rgb, hotCrest * 0.85) * _RimIntensity;
                float alpha = saturate(mask * _RimColor.a) * _Fade;

                return half4(plasmaCol, alpha);
            }
            ENDHLSL
        }
    }
}
