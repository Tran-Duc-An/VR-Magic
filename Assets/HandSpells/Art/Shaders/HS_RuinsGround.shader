// Wet ruined-chapel floor: earth and a worn flagstone path mixed in world space, each sampled twice
// (rotated and rescaled) so the tiling never lines up, with noise-shaped puddles.
Shader "HandSpells/Ruins Ground"
{
    Properties
    {
        _EarthMap ("Earth Albedo", 2D) = "white" {}
        [Normal] _EarthBump ("Earth Normal", 2D) = "bump" {}
        _StoneMap ("Stone Albedo", 2D) = "white" {}
        [Normal] _StoneBump ("Stone Normal", 2D) = "bump" {}
        _EarthTint ("Earth Tint", Color) = (0.9, 0.84, 0.78, 1)
        _StoneTint ("Stone Tint", Color) = (0.95, 0.97, 1.0, 1)
        _EarthScale ("Earth tiles per meter", Float) = 0.45
        _StoneScale ("Stone tiles per meter", Float) = 0.4
        _PathWidth ("Path half width (m)", Float) = 2.2
        _Wetness ("Wetness", Range(0,1)) = 0.55
        _Puddles ("Puddle amount", Range(0,1)) = 0.48
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _EarthTint, _StoneTint;
            float _EarthScale, _StoneScale, _PathWidth, _Wetness, _Puddles;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fog : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_TRANSFER_INSTANCE_ID(i, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_EarthMap); SAMPLER(sampler_EarthMap);
            TEXTURE2D(_EarthBump); TEXTURE2D(_StoneMap); TEXTURE2D(_StoneBump);

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.13 + 17.1) * 0.3 + Noise(p * 4.37 + 5.3) * 0.15; }

            // Two looks at the same texture, the second rotated and rescaled, swapped by low-frequency noise.
            void Sample2(TEXTURE2D_PARAM(albedoMap, smp), TEXTURE2D(bumpMap), float2 uv, float mixer,
                out float3 albedo, out float3 n)
            {
                const float c = 0.7986, s = 0.6018; // 37 degrees
                float2 uv2 = float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c) * 0.73 + 0.37;
                float3 a1 = SAMPLE_TEXTURE2D(albedoMap, smp, uv).rgb;
                float3 a2 = SAMPLE_TEXTURE2D(albedoMap, smp, uv2).rgb;
                float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(bumpMap, smp, uv));
                float3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(bumpMap, smp, uv2));
                n2.xy = float2(n2.x * c + n2.y * s, -n2.x * s + n2.y * c);
                albedo = lerp(a1, a2, mixer);
                n = lerp(n1, n2, mixer);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.positionWS.xz;

                float mixer = smoothstep(0.38, 0.62, Fbm(p * 0.55));
                float3 earth, earthN, stone, stoneN;
                Sample2(TEXTURE2D_ARGS(_EarthMap, sampler_EarthMap), _EarthBump, p * _EarthScale, mixer, earth, earthN);
                Sample2(TEXTURE2D_ARGS(_StoneMap, sampler_EarthMap), _StoneBump, p * _StoneScale, mixer, stone, stoneN);

                // Broken flagstones: a ragged strip down the cast line, plus stray patches.
                float ragged = (Fbm(p * 0.9 + 3.0) - 0.5) * 2.6;
                float path = 1.0 - smoothstep(_PathWidth - 0.5, _PathWidth + 0.5, abs(p.x) + ragged);
                path = max(path, smoothstep(0.62, 0.7, Fbm(p * 0.23 + 41.0)));
                float3 albedo = lerp(earth * _EarthTint.rgb, stone * _StoneTint.rgb, path);
                float3 nt = lerp(earthN, stoneN, path);
                // Large-scale staining.
                albedo *= lerp(0.65, 1.2, Fbm(p * 0.17 + 9.0));

                float water = Fbm(p * 0.38 + 23.0);
                float puddle = smoothstep(1.0 - _Puddles * 0.75, 1.0 - _Puddles * 0.75 + 0.09, water);
                float damp = saturate(smoothstep(0.3, 0.68, water) + 0.25) * _Wetness;
                albedo *= lerp(1.0, 0.55, damp);
                albedo = lerp(albedo, albedo * 0.45, puddle);
                nt = lerp(nt, float3(0, 0, 1), puddle * 0.96);
                float smoothness = lerp(lerp(0.12, 0.55, damp), 0.93, puddle);

                // Flat ground: tangent = world X, bitangent = world Z.
                float3 normalWS = normalize(float3(nt.x, nt.z, nt.y));

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normalWS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.fog);
                input.bakedGI = SampleSH(normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = float3(0, 0, 1);

                half4 color = UniversalFragmentPBR(input, surface);
                color.rgb = MixFog(color.rgb, input.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half Frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
