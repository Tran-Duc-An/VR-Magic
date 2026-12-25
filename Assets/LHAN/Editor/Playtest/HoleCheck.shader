// Editor check only: red = the inside of a surface, green = distance in metres / 10, alpha = body part (OutfitLab). CharacterSheet.Holes compares two passes.
Shader "Hidden/LHAN/HoleCheck"
{
    Properties { _Solid ("Counts as solid from both sides", Float) = 0 [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Solid, _Cull;
            CBUFFER_END
            struct V { float4 p : SV_POSITION; float d : TEXCOORD0; nointerpolation float part : TEXCOORD1; };
            V vert(float3 p : POSITION, float2 part : TEXCOORD3) { V o; o.part = part.x; float3 w = TransformObjectToWorld(p); o.p = TransformWorldToHClip(w); o.d = -TransformWorldToView(w).z; return o; }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target { return float4(front || _Solid > 0.5 ? 0 : 1, i.d * 0.1, 1, i.part); }
            ENDHLSL
        }
    }
}
