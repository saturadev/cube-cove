// Cube Cove: sea. World-space waves in the vertex shader, depth-free tint with fresnel, sparkle and soft foam bands.
Shader "Cove/Water"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.0,0.3,0.72,0.94)
        _Shallow ("Shallow", Color) = (0.0,0.66,0.84,0.82)
        _Foam ("Foam", Color) = (1,1,1,1)
        _Amp ("Wave Amp", Float) = 0.06
        _Surge ("Surge", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep; half4 _Shallow; half4 _Foam; float _Amp; float _Surge;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half4 col : COLOR; float h : TEXCOORD1; };
            float Wave(float2 p, float t)
            {
                return sin(p.x * 1.3 + t * 1.7) * 0.5 + sin(p.y * 1.1 - t * 1.3) * 0.5 + sin((p.x + p.y) * 2.3 + t * 2.9) * 0.25;
            }
            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float t = _Time.y;
                float h = Wave(ws.xz, t);
                ws.y += h * _Amp;
                o.ws = ws; o.h = h; o.col = i.col;
                o.pos = TransformWorldToHClip(ws);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y;
                float e = 0.15;
                float hx = Wave(i.ws.xz + float2(e, 0), t) - Wave(i.ws.xz - float2(e, 0), t);
                float hz = Wave(i.ws.xz + float2(0, e), t) - Wave(i.ws.xz - float2(0, e), t);
                float3 n = normalize(float3(-hx * _Amp * 2.5, 1, -hz * _Amp * 2.5));
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                Light L = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half fres = pow(1 - saturate(dot(n, v)), 3);
                half4 c = lerp(_Shallow, _Deep, saturate(0.35 + fres * 0.9));
                // shallow tint near the island: vertex colour r = shore closeness
                c.rgb = lerp(c.rgb, _Shallow.rgb * 1.15, i.col.r * 0.6);
                float3 hv = normalize(L.direction + v);
                half spec = pow(saturate(dot(n, hv)), 300) * 0.5 * L.shadowAttenuation;
                half sparkle = step(0.985, frac(sin(dot(floor(i.ws.xz * 6), float2(12.9898, 78.233)) + floor(t * 3)) * 43758.5)) * 0.25 * spec;
                half foam = i.col.g * (0.55 + 0.45 * sin(t * 3 + i.ws.x * 2 + i.ws.z * 2));
                foam = saturate(foam + _Surge * 0.5 * i.col.r);
                c.rgb = c.rgb * (0.65 + 0.35 * lerp(0.5, 1, L.shadowAttenuation)) + spec + sparkle * L.shadowAttenuation;
                c.rgb = lerp(c.rgb, _Foam.rgb, foam * 0.7);
                c.a = saturate(c.a + foam * 0.3 + fres * 0.1);
                return c;
            }
            ENDHLSL
        }
    }
}
