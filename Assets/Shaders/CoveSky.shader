// Cube Cove: sky backdrop. Vertical gradient with a soft sun glow.
Shader "Cove/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.35,0.72,1,1)
        _Mid ("Mid", Color) = (0.62,0.86,1,1)
        _Horizon ("Horizon", Color) = (1,0.9,0.82,1)
        _Sun ("Sun", Color) = (1,0.95,0.8,1)
        _SunPos ("Sun Pos (uv)", Vector) = (0.72,0.62,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top; half4 _Mid; half4 _Horizon; half4 _Sun; float4 _SunPos;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                float y = i.uv.y;
                half3 c = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.45, y));
                c = lerp(c, _Top.rgb, smoothstep(0.45, 1.0, y));
                float2 d = (i.uv - _SunPos.xy) * float2(1.6, 1.0);
                float s = exp(-dot(d, d) * 40.0) * 0.5 + exp(-dot(d, d) * 400.0) * 0.6;
                c += _Sun.rgb * s;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
