// Cube Cove: the rolling wave. Opaque, double sided: deep-to-cyan body by height (vertex r), light through the thin crest (b),
// churning foam (g) from scrolling value noise along the profile (uv.x = metres along the profile, uv.y = across).
Shader "Cove/Wave"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.01,0.12,0.42,1)
        _Mid ("Mid", Color) = (0.02,0.36,0.82,1)
        _Crest ("Crest", Color) = (0.2,0.82,1,1)
        _Glow ("Glow", Color) = (0.6,1,0.92,1)
        _Foam ("Foam", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep; half4 _Mid; half4 _Crest; half4 _Glow; half4 _Foam;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; half4 col : COLOR; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            V vert (A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.col = i.col; o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag (V i, bool ff : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n); n = ff ? n : -n;
                Light L = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                half hf = i.col.r;
                half3 base = lerp(_Deep.rgb, _Mid.rgb, smoothstep(0.05, 0.55, hf));
                base = lerp(base, _Crest.rgb, smoothstep(0.6, 1.0, hf));
                half ndl = dot(n, L.direction);
                half diff = saturate(ndl * 0.5 + 0.5);
                half sh = lerp(0.6, 1, L.shadowAttenuation);
                half nv = saturate(dot(n, v));
                // light passing through the thin top of the wave
                half thru = i.col.b * (0.45 + 0.35 * saturate(dot(-v, L.direction)) + 0.4 * (1 - nv));
                half3 c = base * (0.55 + 0.6 * diff * sh) + _Glow.rgb * thru * 0.38;
                c += pow(1 - nv, 3) * 0.3 * _Crest.rgb;
                c += pow(saturate(dot(n, normalize(L.direction + v))), 90) * 0.55 * L.shadowAttenuation;
                float t = _Time.y;
                // streaks running down the face
                half streak = smoothstep(0.7, 0.78, VNoise(float2(i.uv.y * 2.6, i.uv.x * 0.5 - t * 0.9))) * (1 - hf) * 0.35;
                c = lerp(c, _Crest.rgb * 1.1, streak);
                // churning foam
                float2 fp = float2(i.uv.y * 1.25, i.uv.x * 1.9 - t * 2.6);
                float nz = VNoise(fp) * 0.62 + VNoise(fp * 2.4 + float2(t * 0.8, -t * 0.5)) * 0.38;
                half fa = i.col.g;
                half fm = smoothstep(1.0 - fa, 1.07 - fa, nz);
                half3 foam = _Foam.rgb * (0.8 + 0.28 * diff * sh);
                c = lerp(c, foam, fm);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep; half4 _Mid; half4 _Crest; half4 _Glow; half4 _Foam;
            CBUFFER_END
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 pos : SV_POSITION; };
            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float3 nw = TransformObjectToWorldNormal(i.n);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 p = TransformWorldToHClip(ApplyShadowBias(ws, nw, ld));
            #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
            #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.pos = p;
                return o;
            }
            half4 frag (V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep; half4 _Mid; half4 _Crest; half4 _Glow; half4 _Foam;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); return o; }
            half4 frag (V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
