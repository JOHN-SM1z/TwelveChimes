// Clear glass: what stands behind it shows through, it shines and mirrors the room, and it gets darker toward its rim, as real glass does.
// Cuts: the diamonds that are ground into crystal. They only bend the light, the shape stays round.
Shader "TwelveChimes/ClearGlass"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour, and how much of it (alpha)", Color) = (0.8, 0.9, 0.95, 0.05)
        _Rim ("How dark the rim gets", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.96
        _Cuts ("Diamonds around (0 = plain glass)", Float) = 0
        _CutRise ("Diamonds per unit of height", Float) = 2.2
        _CutFrom ("The cuts begin here (along the outline)", Float) = 0
        _CutTo ("and end here", Float) = 1
        _CutDepth ("Depth of the cuts", Range(0, 0.6)) = 0.24
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Rim, _Smoothness, _Cuts, _CutRise, _CutFrom, _CutTo, _CutDepth;
            CBUFFER_END

            struct Attributes { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(v.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n);
                if (_Cuts > 0)
                {
                    float deep = _CutDepth * smoothstep(_CutFrom, _CutFrom + 0.05, i.uv.y) * smoothstep(_CutTo, _CutTo - 0.05, i.uv.y);
                    float2 way = float2(i.uv.x * _Cuts + i.uv.y * _CutRise, i.uv.x * _Cuts - i.uv.y * _CutRise);
                    float2 side = sign(frac(way) - 0.5);
                    float3 around = normalize(cross(float3(0, 1, 0), n) + 1e-4), up = cross(n, around);
                    n = normalize(n + (around * (side.x + side.y) + up * (side.x - side.y)) * deep);
                }
                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.cs;
                d.normalWS = front ? n : -n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1), i.fog);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.bakedGI = SampleSH(d.normalWS);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0; // black: only what it mirrors and the lights' own reflections
                s.smoothness = _Smoothness;
                s.occlusion = 1;
                s.alpha = 1;
                half3 shine = UniversalFragmentPBR(d, s).rgb;
                half edge = 1 - saturate(dot(d.normalWS, d.viewDirectionWS));
                half a = saturate(_BaseColor.a + _Rim * edge * edge * edge);
                half3 body = _BaseColor.rgb * (d.bakedGI * 0.8 + 0.02) * a;
                half4 c = half4(min(shine, 14) + body, a);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                return c;
            }
            ENDHLSL
        }
    }
}
