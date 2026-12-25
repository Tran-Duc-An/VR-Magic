// Light standing in misty air (realistic Light element): soft uneven shafts and thin films. Screen
// blended, so overlapping layers never clip to white. Edges fade by view angle, by the mesh uv,
// against the depth buffer and close to the eyes, so no hard plane edge shows.
// uv.x runs along the shape, uv.y across it (wraps for closed shapes). Vertex alpha is the strength.
Shader "HandSpells/HolyLight"
{
    Properties
    {
        _MainTex ("Pattern (worn filigree)", 2D) = "white" {}
        _Tiling ("Pattern tiling (across, along)", Vector) = (1, 1, 0, 0)
        _Streaks ("Streaks across (whole number)", Float) = 7
        _Stretch ("Noise along", Float) = 2
        _Speed ("Drift speed", Float) = 0.35
        _Uneven ("Unevenness", Range(0, 1)) = 0.75
        _Fresnel ("View angle fade (0 = none)", Range(0, 4)) = 1.6
        _EdgeAcross ("Fade at the sides", Range(0, 0.5)) = 0
        _FadeStart ("Fade at the start", Range(0.001, 1)) = 0.06
        _FadeEnd ("Fade at the end", Range(0.001, 1)) = 0.5
        _Soft ("Depth fade (m)", Float) = 0.5
        _Near ("Eye fade (m)", Float) = 0.5
        _HasDepth ("Depth texture available", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HolyLight"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcColor
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tiling;
                float _Streaks;
                float _Stretch;
                float _Speed;
                float _Uneven;
                float _Fresnel;
                float _EdgeAcross;
                float _FadeStart;
                float _FadeEnd;
                float _Soft;
                float _Near;
                float _HasDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Value noise that wraps every 'period' cells in x.
            float Noise(float2 p, float period)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = fmod(i.x + period * 64.0, period), x1 = fmod(i.x + 1.0 + period * 64.0, period);
                return lerp(lerp(Hash(float2(x0, i.y)), Hash(float2(x1, i.y)), f.x),
                            lerp(Hash(float2(x0, i.y + 1)), Hash(float2(x1, i.y + 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float along = input.uv.x, across = input.uv.y;
                // Bent sampling and a soft response: value noise pushed to hard contrast shows its grid
                // as square blocks up close.
                float warp = Noise(float2(across * _Streaks * 2.0, along * _Stretch * 3.3 + 3.1), _Streaks * 2.0) - 0.5;
                float n = Noise(float2(across * _Streaks + warp * 0.7, along * _Stretch - _Time.y * _Speed + warp), _Streaks) * 0.6
                        + Noise(float2(across * _Streaks * 3.0 + warp, along * _Stretch * 1.3 - _Time.y * _Speed * 1.9 + 7.3), _Streaks * 3.0) * 0.28
                        + Noise(float2(across * _Streaks * 7.0, along * _Stretch * 2.2 - _Time.y * _Speed * 2.6 + 1.7), _Streaks * 7.0) * 0.12;
                float a = input.color.a * lerp(1.0, smoothstep(0.1, 0.82, n), _Uneven);
                a *= smoothstep(0.0, _FadeStart, along) * smoothstep(0.0, _FadeEnd, 1.0 - along);
                if (_EdgeAcross > 0.001) a *= smoothstep(0.0, _EdgeAcross, across) * smoothstep(0.0, _EdgeAcross, 1.0 - across);

                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float dist = length(toEye);
                if (_Fresnel > 0.001)
                    a *= pow(saturate(abs(dot(normalize(input.normalWS), toEye / max(dist, 1e-4)))), _Fresnel);
                a *= saturate((dist - _Near) / max(_Near * 1.5, 0.01));

                if (_HasDepth > 0.5)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float behind = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    float here = -TransformWorldToView(input.positionWS).z;
                    a *= saturate((behind - here) / max(_Soft, 0.01));
                    // Sky seen through a shaft is already bright: easing off there keeps a gap in the ruins
                    // at about the level of the lit stone round it, neither a pale nor a dark shape.
                    a *= lerp(1.0, 0.5, smoothstep(30.0, 70.0, behind));
                }

                float pattern = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(across, along) * _Tiling.xy).a;
                return half4(saturate(input.color.rgb * a * pattern), 1.0);
            }
            ENDHLSL
        }
    }
}
