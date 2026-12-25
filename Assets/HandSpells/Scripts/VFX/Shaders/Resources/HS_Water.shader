// Clear water for the realistic look: bends the scene behind it, reflects the sky at grazing
// angles, darkens at the rim and turns white where it is aerated. No emission. Vertex color:
// r = foam (0 clear, 1 white), a = opacity. Without the URP opaque texture (_HasOpaque = 0) the
// body is a thin dark film instead of a refraction.
Shader "HandSpells/Water"
{
    Properties
    {
        _Mode ("0 mesh, 1 billboard, 2 sheet (torn edges)", Float) = 0
        _Refract ("Refraction (screen UV)", Range(0, 0.15)) = 0.05
        _Foam ("Extra foam", Range(0, 1)) = 0
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Film ("Thin film (clear centre)", Range(0, 1)) = 0
        _Ripple ("Ripple strength", Float) = 0.35
        _RippleScale ("Ripple scale", Float) = 7
        _Flow ("Ripple flow (world units/s)", Vector) = (0, -1.5, 0, 0)
        _Wobble ("Vertex wobble (object units)", Float) = 0
        _WobbleScale ("Wobble scale", Float) = 3
        _Tear ("Sheet tearing", Range(0, 1)) = 0.6
        _Streak ("Sheet noise tiling (along, across)", Vector) = (6, 3, -2.5, 0)
        _HasOpaque ("Opaque texture available", Float) = 1
        _Curtain ("Standing curtain: vertical streaks, torn top (uv.x = height)", Range(0, 1)) = 0
    }
    SubShader
    {
        // Ahead of mist, spray and flame so it never paints over them.
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _Refract;
                float _Foam;
                float _Opacity;
                float _Film;
                float _Ripple;
                float _RippleScale;
                float4 _Flow;
                float _Wobble;
                float _WobbleScale;
                float _Tear;
                float4 _Streak;
                float _HasOpaque;
                float _Curtain;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float3 uv : TEXCOORD0; // z: particle random (billboards)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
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

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = input.positionOS.xyz;
                if (_Wobble > 0.0)
                {
                    float n = Noise(p * _WobbleScale + float3(0, _Time.y * 6.0, _Time.y * 3.0))
                            + 0.5 * Noise(p * _WobbleScale * 2.3 - float3(_Time.y * 8.0, 0, 0)) - 0.75;
                    p += input.normalOS * n * _Wobble;
                }
                output.positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 N;
                float mask = 1.0;
                float foam = saturate(input.color.r + _Foam);
                float seed = input.uv.z * 37.0;

                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    // A ragged drop or torn lump of water built from the billboard.
                    float2 d = input.uv.xy * 2.0 - 1.0;
                    float n = Noise(float3(d * 2.2, seed)) * 0.7 + Noise(float3(d * 5.0, seed + 9.0)) * 0.3;
                    float r = length(d) + (n - 0.5) * 0.85;
                    mask = smoothstep(0.92, 0.7, r);
                    float z = sqrt(saturate(1.0 - r * r));
                    float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                    N = normalize(right * d.x + up * d.y + V * (z + 0.15));
                }
                else
                {
                    N = normalize(input.normalWS);
                    if (dot(N, V) < 0.0) N = -N;
                }

                if (_Curtain > 0.5)
                {
                    // Water standing on end: long vertical strands running up or down, clear between
                    // them, with a top edge that ends in fingers. uv.x = height, uv.y = along the line.
                    float v = input.uv.x, u = input.uv.y, run = _Time.y * _Streak.z;
                    float broad = Noise(float3(u * 34.0, v * 1.6 + run, _Streak.y));
                    float fine = Noise(float3(u * 120.0 + broad * 2.0, v * 5.0 + run * 2.2, 3.0));
                    float grain = Noise(float3(u * 300.0, v * 34.0 + run * 9.0, 7.0));
                    float strand = smoothstep(0.42, 0.82, broad * 0.6 + fine * 0.4);
                    float finger = Noise(float3(u * 17.0, _Time.y * 2.2, _Streak.y)) * 0.6
                                 + Noise(float3(u * 63.0, _Time.y * 4.0, 1.0)) * 0.4;
                    float top = 0.45 + 0.75 * finger;
                    float torn = smoothstep(top, top - 0.22, v + (grain - 0.5) * 0.22);
                    float ends = smoothstep(0.0, 0.07, u) * smoothstep(1.0, 0.93, u);
                    float white = saturate(foam * (0.55 + grain) + strand * smoothstep(0.55, 0.85, fine) * 0.55
                                + smoothstep(top - 0.3, top, v) * grain);
                    float3 side = UNITY_MATRIX_V[0].xyz;
                    float3 n2 = normalize(N + side * ((broad - 0.5) * 0.9 + (fine - 0.5) * 0.5));
                    float2 bend = GetNormalizedScreenSpaceUV(input.positionCS) + float2((broad - 0.5) * 0.05 + (fine - 0.5) * 0.02, 0.0);
                    float3 through = _HasOpaque > 0.5 ? SampleSceneColor(bend) * float3(0.82, 0.92, 0.95) : float3(0.04, 0.065, 0.08);
                    Light s = GetMainLight();
                    float3 lit = max(SampleSH(n2), float3(0.12, 0.14, 0.17)) + s.color * (0.15 + 0.3 * saturate(dot(n2, s.direction)));
                    float3 body = lerp(through, lit * float3(0.75, 0.87, 0.95), strand * 0.4);
                    body = lerp(body, lit * float3(1.2, 1.27, 1.32), saturate(white - 0.25 + grain * white * 0.5));
                    float a = saturate(0.46 + strand * 0.45 + white * 0.5) * torn * ends;
                    return half4(body, a * input.color.a * _Opacity);
                }

                if (_Mode > 1.5)
                {
                    // Thrown sheet: holes and ragged borders that travel with the flow.
                    float2 s = input.uv.xy * _Streak.xy + float2(_Time.y * _Streak.z, seed);
                    float n = Noise(float3(s, _Time.y * 1.7)) * 0.65 + Noise(float3(s * 2.7, _Time.y * 2.9)) * 0.35;
                    float across = abs(input.uv.y * 2.0 - 1.0);
                    float keep = n - _Tear * (0.28 + 0.5 * across * across * across);
                    mask = smoothstep(0.0, 0.12, keep + 0.06) * smoothstep(1.0, 0.82, across);
                    // Thick ridges catch the air and go white.
                    foam = saturate(foam + smoothstep(0.62, 0.8, n) * 0.6 * foam + (1.0 - smoothstep(0.0, 0.14, keep)) * 0.35 * foam);
                }

                // Running ripples.
                float3 q = input.positionWS * _RippleScale + _Flow.xyz * _Time.y * _RippleScale;
                float3 g = float3(Noise(q), Noise(q + 19.1), Noise(q + 43.7)) - 0.5;
                float3 g2 = float3(Noise(q * 2.6), Noise(q * 2.6 + 7.3), Noise(q * 2.6 + 31.9)) - 0.5;
                N = normalize(N + (g + g2 * 0.6) * _Ripple * 2.0);

                float ndv = saturate(dot(N, V));
                float rim = 1.0 - ndv;
                float fres = 0.03 + 0.97 * rim * rim * rim;

                float3 R = reflect(-V, N);
                half4 env = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, R, 1.0);
                float3 sky = DecodeHDREnvironment(env, unity_SpecCube0_HDR);
                // Blue-grey dusk, brighter overhead: water still reads where the probe is black.
                sky = max(sky, lerp(float3(0.05, 0.062, 0.075), float3(0.3, 0.37, 0.45), saturate(R.y * 0.8 + 0.4)));

                Light sun = GetMainLight();
                float3 ambient = max(SampleSH(N), float3(0.12, 0.14, 0.17));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 viewN = mul((float3x3)UNITY_MATRIX_V, N);
                float3 body;
                float bodyAlpha;
                if (_HasOpaque > 0.5)
                {
                    float2 uv = screenUV + viewN.xy * _Refract * (0.4 + rim);
                    body = SampleSceneColor(uv) * float3(0.86, 0.94, 0.95);
                    bodyAlpha = 1.0;
                }
                else
                {
                    body = float3(0.04, 0.065, 0.08);
                    bodyAlpha = 0.3;
                }
                // Dark edge: light inside the water is turned away from the eye.
                body *= 1.0 - 0.6 * smoothstep(0.35, 0.75, rim) * (1.0 - smoothstep(0.8, 1.0, rim));

                float3 col = lerp(body, sky, saturate(fres * 1.1 + 0.04));
                float3 halfway = normalize(sun.direction + V);
                float spec = pow(saturate(dot(N, halfway)), 90.0) * 2.2;
                // A second glint from the bright part of the sky, so ripples sparkle from any side.
                spec += pow(saturate(dot(R, normalize(float3(-0.3, 0.75, 0.4)))), 40.0) * 0.55;
                spec *= 1.0 - 0.7 * _Film; // a broad thin film must not flare in big white patches
                col += spec * (sun.color * 0.6 + 0.4);

                float alpha = lerp(1.0, saturate(fres * 1.6 + 0.2 + spec), _Film);

                if (foam > 0.001)
                {
                    // Lace drawn out vertically (falling or rising water), with clear water between the strands.
                    float3 f = input.positionWS * float3(13.0, 5.0, 13.0) + _Flow.xyz * _Time.y * 9.0;
                    float lace = 1.0 - abs(Noise(f) * 2.0 - 1.0);
                    float fine = Noise(input.positionWS * 46.0 + _Flow.xyz * _Time.y * 30.0);
                    float bubbles = smoothstep(0.2, 0.8, Noise(f * 2.3 + 5.0) * 0.6 + fine * 0.4);
                    float cover = saturate((foam * 1.5 - bubbles * 0.8 - (1.0 - lace) * 0.55) * 1.4);
                    float3 white = (ambient * 0.85 + sun.color * (0.18 + 0.25 * saturate(dot(N, sun.direction)))) * float3(0.92, 0.97, 1.0);
                    white *= 0.7 + 0.5 * fine;
                    col = lerp(col, white, cover * 0.9);
                    alpha = max(alpha, cover * 0.9);
                }

                return half4(col, alpha * bodyAlpha * mask * input.color.a * _Opacity + 0.0);
            }
            ENDHLSL
        }
    }
}
