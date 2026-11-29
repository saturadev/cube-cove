// Cube Cove: unlit effect shader. HDR colour, optional vertex colour, soft disc / ring mask.
// _Add 1 = additive, 0 = alpha blend (set _Src/_Dst to match).
Shader "Cove/Fx"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _UseVC ("Use Vertex Color", Float) = 1
        _Soft ("Soft (0 none, 1 disc, 2 ring, 3 puff)", Float) = 1
        _Add ("Additive", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 10
        _ZW ("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _UseVC; half _Soft; half _Add;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            V vert (A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.col = i.col; o.uv = i.uv;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half4 c = _Color * lerp(half4(1,1,1,1), i.col, _UseVC);
                float d = length(i.uv - 0.5) * 2;
                float m = 1;
                if (_Soft > 2.5) { m = saturate(1 - d); m = m * m * (3 - 2 * m); }
                else if (_Soft > 1.5) m = saturate(1 - abs(d - 0.8) * 6);
                else if (_Soft > 0.5) m = saturate((1 - d) * 6);
                c.a *= m;
                if (_Add > 0.5) c.rgb *= c.a;
                return c;
            }
            ENDHLSL
        }
    }
}
