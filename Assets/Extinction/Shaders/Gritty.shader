// Extinction's one surface shader (URP). Every generated mesh uses it.
// - Pixel texture (point-filtered) x vertex colour x tint: meshes carry their colour in the vertices.
// - Light in three hard bands (lit / mid / dark) for a stylized, chunky look, from the sun and from
//   every torch, lantern and mushroom light (additional lights, classic Forward and Forward+ both).
// - Shadows received from the main light, fog, an optional emissive glow, a faint cold rim.
// - Grit: darkens and desaturates towards the shadow band, so lit areas pop and the rest is murky.
Shader "Extinction/Gritty"
{
    Properties
    {
        _BaseMap ("Pixel Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HDR] _EmissionColor ("Glow", Color) = (0,0,0,1)
        _Ambient ("Ambient Floor", Range(0,1)) = 0.12
        _Rim ("Rim", Range(0,1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _Ambient;
                half _Rim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Three hard bands instead of a smooth falloff: the stylized look.
            half Band(half x)
            {
                return x > 0.55h ? 1.0h : (x > 0.18h ? 0.55h : 0.0h);
            }

            half3 Shade(Light light, half3 n)
            {
                half ndl = saturate(dot(n, light.direction));
                half lit = Band(ndl * light.shadowAttenuation * light.distanceAttenuation * 1.6h);
                return light.color * lit;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 albedo = tex.rgb * i.color.rgb * _BaseColor.rgb;

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 light = Shade(sun, n);

                // Torches, lanterns, mushrooms (all the scene's point lights).
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
            #if USE_FORWARD_PLUS
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    light += Shade(GetAdditionalLight(li, i.positionWS, half4(1,1,1,1)), n);
                }
            #endif
                LIGHT_LOOP_BEGIN(count)
                    light += Shade(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), n);
                LIGHT_LOOP_END

                // Ambient: a dim floor, lifted a little by the sky colour, so nothing is pure black.
                half3 ambient = max(SampleSH(n), _Ambient.xxx) * 0.6h;
                half3 col = albedo * (light + ambient);

                // Grit: the darker it is, the greyer (murky shadows, colour only where light falls).
                half lum = dot(col, half3(0.3h, 0.59h, 0.11h));
                col = lerp(lum.xxx, col, saturate(lum * 3.0h + 0.35h));

                // A faint cold rim on silhouettes.
                half3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                col += pow(1.0h - saturate(dot(view, n)), 4.0h) * _Rim * half3(0.55h, 0.6h, 0.75h) * albedo;

                col += _EmissionColor.rgb * tex.rgb;
                col = MixFog(col, i.fog);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // Casting shadows and writing depth: borrowed from URP's own Lit shader.
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Universal Render Pipeline/Simple Lit"
}
