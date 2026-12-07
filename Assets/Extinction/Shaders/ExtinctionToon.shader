// Extinction stylized toon shader (URP).
// Three-tone light ramp (lit / mid / shade), soft rim light, optional stepped gloss,
// trilight ambient from StyleEnvironment globals, pixel textures (use Point filtering on the texture),
// vertex colour tint, main-light shadows, additional lights and fog, and the gritty pass (Grit: one
// desaturated, darker grade plus blocky pixel grime for every surface).
Shader "Extinction/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1,1,1,1)
        [Toggle] _UseVertexColor ("Use Vertex Colour", Float) = 1
        _ShadeColor ("Shade Tint", Color) = (0.62, 0.55, 0.85, 1)
        _MidThreshold ("Mid Tone Threshold", Range(-1, 1)) = 0.35
        _ShadeThreshold ("Shade Threshold", Range(-1, 1)) = -0.05
        _BandSoftness ("Band Softness", Range(0.001, 0.3)) = 0.05
        _RimColor ("Rim Colour", Color) = (1, 0.88, 0.72, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.3
        _Gloss ("Gloss (0 = matte)", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [KeywordEnum(MeshUV, World, Object)] _Tri ("Texture Mapping", Float) = 1
        _TriDensity ("Texture Tiles Per Metre", Float) = 0.5
        _TriSharpness ("Projection Blend Sharpness", Range(1, 32)) = 12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UseVertexColor;
            half4 _ShadeColor;
            half _MidThreshold;
            half _ShadeThreshold;
            half _BandSoftness;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half _Gloss;
            half4 _EmissionColor;
            float _TriDensity;
            half _TriSharpness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _TRI_MESHUV _TRI_WORLD _TRI_OBJECT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _ExtAmbientSky;
            half4 _ExtAmbientEquator;
            half4 _ExtAmbientGround;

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
                float3 normalWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                float3 triPos : TEXCOORD5;
                float3 triNormal : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = lerp(half4(1, 1, 1, 1), input.color, _UseVertexColor);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
            #if defined(_TRI_OBJECT)
                output.triPos = input.positionOS.xyz;
                output.triNormal = input.normalOS;
            #else
                output.triPos = pos.positionWS;
                output.triNormal = nrm.normalWS;
            #endif
                return output;
            }

            half3 Ambient(float3 n)
            {
                half up = saturate(n.y);
                half down = saturate(-n.y);
                half3 a = lerp(_ExtAmbientEquator.rgb, _ExtAmbientSky.rgb, up);
                return lerp(a, _ExtAmbientGround.rgb, down);
            }

            // Triplanar projection at a fixed real-world density, so pixel textures are never stretched
            // whatever the mesh's shape or scale. A sharp blend keeps the pixels crisp.
            half3 SampleAlbedo(Varyings input)
            {
            #if defined(_TRI_WORLD) || defined(_TRI_OBJECT)
                float3 p = input.triPos * _TriDensity;
                float3 w = pow(abs(normalize(input.triNormal)), _TriSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);
                half3 cx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy).rgb;
                return cx * w.x + cy * w.y + cz * w.z;
            #else
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
            #endif
            }


            // ---- Gritty pass: one grade and grime for every surface, so the whole game shares a palette.
            // Colours are drained towards warm grey and darkened a touch, then dirtied with blocky pixel grime
            // (cells the size of one texture pixel, 1/32 m) in the same space the texture is projected in,
            // so it sticks to moving characters and never swims.
            #define GRIT_DESATURATE 0.32
            #define GRIT_DARKEN 0.88

            float GritHash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float GritNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3 - 2 * f);
                float a = lerp(GritHash(i), GritHash(i + float3(1, 0, 0)), f.x);
                float b = lerp(GritHash(i + float3(0, 1, 0)), GritHash(i + float3(1, 1, 0)), f.x);
                float c = lerp(GritHash(i + float3(0, 0, 1)), GritHash(i + float3(1, 0, 1)), f.x);
                float d = lerp(GritHash(i + float3(0, 1, 1)), GritHash(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            half3 Grit(half3 albedo, float3 triPos)
            {
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = lerp(albedo, lum * half3(1.04, 0.98, 0.9), GRIT_DESATURATE) * GRIT_DARKEN;
                float3 cell = floor(triPos * 32.0);
                float blotch = GritNoise(cell / 20.0);            // stains about 60 cm across
                float speck = GritHash(cell);                     // single dirty pixels
                half grime = smoothstep(0.5, 0.9, blotch) * 0.3 + step(0.94, speck) * 0.14;
                return albedo * (1 - grime);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = Grit(SampleAlbedo(input) * _BaseColor.rgb * input.color.rgb, input.triPos);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndl = dot(n, mainLight.direction);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half lightAmount = min(ndl, shadow * 2 - 1);
                half s = _BandSoftness;
                half notShade = smoothstep(_ShadeThreshold - s, _ShadeThreshold + s, lightAmount);
                half fullLit = smoothstep(_MidThreshold - s, _MidThreshold + s, lightAmount);

                half3 ambient = Ambient(n);
                half3 shadeCol = albedo * (ambient * 0.85 + _ShadeColor.rgb * 0.12);
                half3 litCol = albedo * (ambient * 0.45 + mainLight.color);
                half3 midCol = lerp(shadeCol, litCol, 0.55);
                half3 color = lerp(shadeCol, lerp(midCol, litCol, fullLit), notShade);

                // Stepped highlight for glossy things (eyes, water).
                float3 h = normalize(mainLight.direction + v);
                half spec = smoothstep(0.965, 0.98, dot(n, h)) * _Gloss * notShade;
                color += mainLight.color * spec;

                // Small lights (lanterns, mushrooms, screens): soft, banded falloff.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS);
                    half amount = saturate(dot(n, l.direction)) * saturate(l.distanceAttenuation) * l.shadowAttenuation;
                    amount = smoothstep(0.02, 0.12, amount) * 0.35 + amount * 0.4;
                    color += albedo * l.color * amount;
                LIGHT_LOOP_END

                half rim = pow(1 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                // No rim glow on surfaces painted (near) black, so the burrows stay pitch dark.
                rim *= smoothstep(0.0, 0.3, max(input.color.r, max(input.color.g, input.color.b)));
                color += _RimColor.rgb * rim * (0.35 + 0.65 * notShade);

                color += _EmissionColor.rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DNVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DNFrag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
