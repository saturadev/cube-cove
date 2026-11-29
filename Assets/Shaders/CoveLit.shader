// Cube Cove: toy lit shader. Vertex colour x _Color, soft wrapped diffuse, main light shadows, ambient, rim.
Shader "Cove/Lit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Wrap ("Wrap", Range(0,1)) = 0.35
        _Rim ("Rim", Range(0,1)) = 0.18
        [HDR] _Emit ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Wrap; half _Rim; half4 _Emit;
            CBUFFER_END
            // shade ahead of a rolling wave: xy = direction, z = position of its foot along it, w = strength (0 = none)
            float4 _CoveWaveA, _CoveWaveB;
            half WaveShade(float3 ws)
            {
                float d = dot(ws.xz, _CoveWaveA.xy) - _CoveWaveA.z;
                half s = 1 - _CoveWaveA.w * smoothstep(-0.6, 0.4, d) * (1 - smoothstep(0.8, 4.5, d));
                d = dot(ws.xz, _CoveWaveB.xy) - _CoveWaveB.z;
                s -= _CoveWaveB.w * smoothstep(-0.6, 0.4, d) * (1 - smoothstep(0.8, 4.5, d));
                return max(s, 0.45);
            }
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; half4 col : COLOR; half fog : TEXCOORD2; };
            V vert (A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.ws = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.col = i.col;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float4 sc = TransformWorldToShadowCoord(i.ws);
                Light L = GetMainLight(sc);
                half ndl = dot(n, L.direction);
                half diff = saturate((ndl + _Wrap) / (1 + _Wrap));
                half sh = L.shadowAttenuation;
                half3 base = _Color.rgb * i.col.rgb;
                half3 amb = SampleSH(n);
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                half rim = pow(1 - saturate(dot(n, v)), 3) * _Rim;
                half3 c = base * (amb + L.color * diff * lerp(0.45, 1, sh)) + rim + _Emit.rgb;
                c *= WaveShade(i.ws);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Wrap; half _Rim; half4 _Emit;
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
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Wrap; half _Rim; half4 _Emit;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); return o; }
            half4 frag (V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
