// Cube Cove: sea. World-space waves in the vertex shader (weighted by vertex alpha), mesh normals for the surge slopes,
// fresnel, sparkle, shore foam (vertex g), shore tint (r), white water left where the wave passed (uv.x = arrival time),
// and the shade ahead of a rolling wave (_CoveWaveA/B).
Shader "Cove/Water"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.0,0.3,0.72,0.94)
        _Shallow ("Shallow", Color) = (0.0,0.66,0.84,0.82)
        _Foam ("Foam", Color) = (1,1,1,1)
        _Amp ("Wave Amp", Float) = 0.06
        _Surge ("Surge", Float) = 0
        _WaveT ("Wave Time", Float) = -1000
        _WaveDir ("Wave Dir (xy) and flow (z)", Vector) = (1,0,0,0)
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
                half4 _Deep; half4 _Shallow; half4 _Foam; float _Amp; float _Surge; float _WaveT; float4 _WaveDir;
            CBUFFER_END
            float4 _CoveWaveA, _CoveWaveB;
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half4 col : COLOR; float h : TEXCOORD1; float3 n : TEXCOORD2; float arr : TEXCOORD3; };
            float Wave(float2 p, float t)
            {
                return sin(p.x * 1.3 + t * 1.7) * 0.5 + sin(p.y * 1.1 - t * 1.3) * 0.5 + sin((p.x + p.y) * 2.3 + t * 2.9) * 0.25;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half WaveShade(float3 ws)
            {
                float d = dot(ws.xz, _CoveWaveA.xy) - _CoveWaveA.z;
                half s = 1 - _CoveWaveA.w * smoothstep(-0.6, 0.4, d) * (1 - smoothstep(0.8, 4.5, d));
                d = dot(ws.xz, _CoveWaveB.xy) - _CoveWaveB.z;
                s -= _CoveWaveB.w * smoothstep(-0.6, 0.4, d) * (1 - smoothstep(0.8, 4.5, d));
                return max(s, 0.45);
            }
            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float t = _Time.y;
                float h = Wave(ws.xz, t);
                ws.y += h * _Amp * i.col.a;
                o.ws = ws; o.h = h; o.col = i.col;
                o.n = TransformObjectToWorldNormal(i.n);
                o.arr = i.uv.x;
                o.pos = TransformWorldToHClip(ws);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y;
                float e = 0.15;
                float hx = Wave(i.ws.xz + float2(e, 0), t) - Wave(i.ws.xz - float2(e, 0), t);
                float hz = Wave(i.ws.xz + float2(0, e), t) - Wave(i.ws.xz - float2(0, e), t);
                float3 mn = normalize(i.n);
                float3 n = normalize(mn + float3(-hx * _Amp * 2.5, 0, -hz * _Amp * 2.5) * i.col.a);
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
                // white water: thick where the wave just passed, thinning into foam trails
                float age = _WaveT - i.arr;
                half cov = age >= 0 ? saturate(exp(-age * 2.5) * 0.6 + 0.25 * exp(-age * 0.4)) : 0;
                float2 fp = i.ws.xz * 1.45 - _WaveDir.xy * _WaveDir.z;
                float nz = VNoise(fp) * 0.6 + VNoise(fp * 2.2 + float2(t * 0.5, -t * 0.4)) * 0.4;
                half ww = smoothstep(1.0 - cov, 1.08 - cov, nz) * step(0.001, cov);
                c.rgb = lerp(c.rgb, _Foam.rgb * 0.97, ww * 0.92);
                c.a = saturate(c.a + foam * 0.3 + fres * 0.1 + ww * 0.25);
                c.rgb *= WaveShade(i.ws);
                return c;
            }
            ENDHLSL
        }
    }
}
