// Broken natural ice for the realistic look: dim refraction with a dark core, fracture planes,
// dull white frost patches, sky reflection on the facets. No emission. Writes depth, so clusters
// of shards sort correctly. Vertex color alpha fades a piece out.
Shader "HandSpells/Ice"
{
    Properties
    {
        _Frost ("Frost cover", Range(0, 1)) = 0.45
        _Refract ("Refraction (screen UV)", Range(0, 0.15)) = 0.045
        _Scale ("Detail scale (per object unit)", Float) = 1
        _Opacity ("Opacity", Range(0, 1)) = 1
        _HasOpaque ("Opaque texture available", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Ice"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Frost;
                float _Refract;
                float _Scale;
                float _Opacity;
                float _HasOpaque;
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

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Fbm(float3 p)
            {
                return Noise(p) * 0.55 + Noise(p * 2.1) * 0.3 + Noise(p * 4.3) * 0.15;
            }

            // Distance to the nearest border between broken cells: straight, angular fracture lines.
            float Fracture(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8.0, d2 = 8.0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 c = float2(x, y);
                    float2 o = float2(Hash(float3(i + c, 1.0)), Hash(float3(i + c, 7.0)));
                    float d = length(c + o - f);
                    if (d < d1) { d2 = d1; d1 = d; }
                    else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }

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

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                clip(input.color.a - 0.02); // a faded piece must not hide what is behind it
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 N = normalize(input.normalWS);
                // Mesh uv is laid out in mesh units, so the detail stays on a tumbling piece.
                float3 q = float3(input.uv * _Scale, input.uv.x * 0.37 * _Scale);

                float3 g = float3(Noise(q * 7.0), Noise(q * 7.0 + 19.1), Noise(q * 7.0 + 43.7)) - 0.5;
                N = normalize(N + g * 0.2);

                float ndv = saturate(dot(N, V));
                float rim = 1.0 - ndv;
                float fres = 0.03 + 0.97 * rim * rim * rim;
                float3 R = reflect(-V, N);
                half4 env = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, R, 2.0);
                float3 sky = DecodeHDREnvironment(env, unity_SpecCube0_HDR);
                sky = max(sky, lerp(float3(0.06, 0.075, 0.09), float3(0.4, 0.47, 0.56), saturate(R.y * 0.8 + 0.4)));

                Light sun = GetMainLight();
                float3 ambient = max(SampleSH(N), float3(0.13, 0.15, 0.18));
                float light = saturate(dot(N, sun.direction));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 viewN = mul((float3x3)UNITY_MATRIX_V, N);
                float3 behind = _HasOpaque > 0.5 ? SampleSceneColor(screenUV + viewN.xy * _Refract) : float3(0.1, 0.13, 0.16);

                // Cloudy depth: milky blue-grey body, darker in the thick middle, a little passing at
                // the thin edges. Natural ice is full of trapped air, not glass.
                float cloud = Fbm(q * 3.0 + V * 0.35);
                float grain = Noise(q * 38.0);
                float3 lit = ambient * 0.9 + sun.color * (0.06 + 0.3 * light);
                float3 deep = float3(0.09, 0.19, 0.28) * lit;
                float3 milky = float3(0.42, 0.55, 0.66) * lit;
                float3 body = lerp(deep, milky, smoothstep(0.3, 0.75, cloud));
                float through = saturate(rim * 0.55 + 0.34 - (cloud - 0.5) * 1.1);
                float3 col = lerp(body, behind * float3(0.6, 0.78, 0.9), through * 0.55);

                // Fracture planes: faint pale breaks inside the body, shifting with the view.
                float2 inside = q.xy * 2.6 - viewN.xy * 0.2 + (Noise(q * 5.0) - 0.5) * 0.4;
                float crack = smoothstep(0.09, 0.0, Fracture(inside)) * smoothstep(0.45, 0.7, cloud);
                col += crack * lit * 0.2;

                // Rough surface: only a dull, broad sheen.
                col = lerp(col, sky * 0.55, saturate(fres * 0.22));
                float3 halfway = normalize(sun.direction + V);
                float spec = pow(saturate(dot(N, halfway)), 18.0) * 0.14;
                col += spec * (sun.color * 0.6 + 0.4);

                // Frost: ragged matte white patches with a grainy surface.
                float patch = Fbm(q * 1.7 + 5.0);
                float frost = smoothstep(1.0 - _Frost - 0.05, 1.0 - _Frost + 0.18, patch + (grain - 0.5) * 0.3);
                float3 white = lit * float3(0.88, 0.95, 1.0) * (0.72 + 0.4 * grain);
                col = lerp(col, white, frost * 0.9);

                return half4(col, input.color.a * _Opacity);
            }
            ENDHLSL
        }
    }
}
