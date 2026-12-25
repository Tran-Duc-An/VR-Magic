// Screen-space heat shimmer for particle billboards. Needs the URP opaque texture.
// Draws early in the transparent range (before ground marks, smoke and flames), so it only
// bends the solid world and never erases other effects.
Shader "HandSpells/HeatHaze"
{
    Properties
    {
        _Strength ("Distortion (screen UV)", Range(0, 0.05)) = 0.009
        _Scale ("Noise scale", Float) = 6
        _Speed ("Rise speed", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HeatHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Scale;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float mask = saturate(1.0 - length(input.uv * 2.0 - 1.0));
                mask = saturate(mask * 2.0) * input.color.a;
                float2 p = input.uv * _Scale + input.positionWS.xz * 1.7 - float2(0.0, _Time.y * _Speed);
                float2 wobble = float2(Noise(p), Noise(p + 17.3)) - 0.5;
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS) + wobble * 2.0 * _Strength * mask;
                return half4(SampleSceneColor(screenUV), mask);
            }
            ENDHLSL
        }
    }
}
