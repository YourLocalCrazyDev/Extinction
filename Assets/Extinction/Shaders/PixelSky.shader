// Extinction pixel-banded gradient sky with a chunky sun. Use as the skybox material.
Shader "Extinction/PixelSky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.58, 0.92, 1)
        _MidColor ("Middle", Color) = (0.62, 0.76, 0.95, 1)
        _HorizonColor ("Horizon", Color) = (0.99, 0.80, 0.62, 1)
        _BelowColor ("Below Horizon", Color) = (0.42, 0.62, 0.78, 1)
        _SunColor ("Sun", Color) = (1, 0.93, 0.74, 1)
        _SunSize ("Sun Size", Range(0.005, 0.2)) = 0.05
        _SunGlow ("Sun Glow", Range(0, 1)) = 0.35
        _Bands ("Colour Bands", Range(4, 64)) = 18
        _Pixels ("Sky Pixel Density", Range(16, 512)) = 160
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MidColor;
                half4 _HorizonColor;
                half4 _BelowColor;
                half4 _SunColor;
                half _SunSize;
                half _SunGlow;
                half _Bands;
                half _Pixels;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Snap the view direction to a coarse grid so the sky reads as pixels.
                float3 d = normalize(input.dir);
                d = normalize(floor(d * _Pixels) / _Pixels + 0.5 / _Pixels);

                half h = d.y;
                half hb = floor(saturate(h) * _Bands) / _Bands;
                half3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.25, hb));
                sky = lerp(sky, _TopColor.rgb, smoothstep(0.25, 0.85, hb));
                half below = floor(saturate(-h * 3) * (_Bands * 0.5)) / (_Bands * 0.5);
                sky = h < 0 ? lerp(_HorizonColor.rgb, _BelowColor.rgb, below) : sky;

                float3 sunDir = normalize(_MainLightPosition.xyz);
                half sd = dot(d, sunDir);
                half sun = step(1 - _SunSize * _SunSize * 4, sd);
                half glow = floor(pow(saturate(sd), 24) * 5) / 5 * _SunGlow;
                half3 color = lerp(sky + _SunColor.rgb * glow, _SunColor.rgb * 1.6, sun);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
