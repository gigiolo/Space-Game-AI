Shader "SpaceGame/BrightStars"
{
    Properties
    {
        [HDR] _GlobalTint ("Global Color Tint", Color) = (1, 1, 1, 1)
        _GlobalBrightness ("Global Brightness Multiplier", Range(0.01, 2.0)) = 0.15
        _SpikeIntensity ("Diffraction Spike Intensity", Range(0.0, 3.0)) = 1.0
        _SpikeSharpness ("Diffraction Spike Sharpness", Range(2.0, 50.0)) = 18.0
        _SpikeLengthFalloff ("Spike Falloff Length", Range(0.2, 4.0)) = 1.2
        _TwinkleSpeed ("Twinkle Fluctuation Speed", Range(0.0, 5.0)) = 1.5
        _TwinkleAmount ("Twinkle Amplitude Depth", Range(0.0, 1.0)) = 0.25
        _Exposure ("Solar Exposure Factor", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent-10" 
            "RenderPipeline" = "UniversalPipeline" 
            "IgnoreProjector" = "True"
        }

        Blend One One // Pure Additive per accumulo HDR privo di artefatti alpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "BrightStarsPass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;     // RGB: Spectral Tint HDR, A: Magnitude Weight
                float2 customData   : TEXCOORD1; // X: Twinkle Phase, Y: Spike Scale Multiplier
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
                float2 customData   : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _GlobalTint;
                float _GlobalBrightness;
                float _SpikeIntensity;
                float _SpikeSharpness;
                float _SpikeLengthFalloff;
                float _TwinkleSpeed;
                float _TwinkleAmount;
                float _Exposure;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                output.customData = input.customData;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Coordinate centrate [-1..1]
                float2 p = input.uv * 2.0 - 1.0;
                float rSq = dot(p, p);
                float r = sqrt(rSq);

                // 1. Nucleo centrale (Gaussian Core)
                float core = exp(-rSq * 14.0) * 1.5;

                // 2. Alone diffuso (Airy Disc / Corona)
                float halo = exp(-r * 3.2) * 0.65;

                // 3. Picchi di diffrazione a croce (4-Point Spikes)
                float spikeScale = input.customData.y;
                float spikes = 0.0;
                if (spikeScale > 0.01)
                {
                    float sharpness = _SpikeSharpness > 1.0 ? _SpikeSharpness : 18.0;
                    float falloff = _SpikeLengthFalloff > 0.1 ? _SpikeLengthFalloff : 1.2;
                    float crossX = saturate(1.0 - abs(p.y) * sharpness) * saturate(1.0 - abs(p.x) * falloff);
                    float crossY = saturate(1.0 - abs(p.x) * sharpness) * saturate(1.0 - abs(p.y) * falloff);
                    spikes = max(crossX, crossY) * _SpikeIntensity * spikeScale * 1.8;
                }

                // 4. Modulazione scintillazione asincrona
                float phase = input.customData.x;
                float twinkleSpeed = _TwinkleSpeed > 0.0 ? _TwinkleSpeed : 1.5;
                float twinkleAmount = _TwinkleAmount >= 0.0 ? _TwinkleAmount : 0.25;
                float twinkle = 1.0 + sin(_Time.y * twinkleSpeed + phase) * twinkleAmount;

                // 5. Composizione intensità e applicazione magnitudine e colore spettrale
                float shape = (core + halo + spikes) * twinkle;
                float starMagnitude = input.color.a > 0.01 ? input.color.a : 1.0;

                float brightness = _GlobalBrightness;
                float exposureFactor = _Exposure > 0.0001 ? _Exposure : 1.0;

                float3 starLight = input.color.rgb * _GlobalTint.rgb * (brightness * starMagnitude * shape * exposureFactor);
                return half4(starLight, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
