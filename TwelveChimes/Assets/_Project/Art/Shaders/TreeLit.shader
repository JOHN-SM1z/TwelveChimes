// Needles, twigs, cotton, glass ornaments and tinsel on the tree. Lit like everything else, and also:
// - it dissolves where it would hide Momiq from the camera, and right in front of the lens,
// - it moves a little by itself, and a lot while the family's stomps shake the tree (vertex colour alpha = how loose it is),
// - light shines through needles (Through),
// - the branches Momiq climbs (Wood) dissolve only close around him and never under his feet, so the camera can fly through them,
// - needles keep their green in the lamp's yellow light (Keep), a lit bulb is brightest in its middle (Core), and the star
//   glows in the colours of its mesh (Tinted). Hot bulbs never dissolve (Stays),
// - the long boughs (Far) show only when the camera is far from the tree, and never hide somebody who watches (FarTree).
Shader "TwelveChimes/TreeLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Through ("Light shines through", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Glow", Color) = (0, 0, 0, 1)
        _Loose ("Looseness when the mesh says nothing", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Hide", Float) = 2
        [Normal] _BumpMap ("Bumps", 2D) = "bump" {}
        _BumpScale ("Depth of the bumps", Float) = 1
        _Keep ("Keeps its own colour in coloured light", Range(0, 1)) = 0
        _Core ("Glow: brightest in the middle, like a bulb", Range(0, 1)) = 0
        _Tinted ("Glow: in the mesh's own colours", Range(0, 1)) = 0
        [ToggleUI] _Stays ("Never dissolves", Float) = 0
        [Toggle] _Wood ("Wood: what he stands on stays", Float) = 0
        [Toggle] _Far ("Only seen from far away", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor;
            half _Smoothness, _Metallic, _Through, _Loose, _Cull, _Far, _Wood, _BumpScale, _Keep, _Core, _Tinted, _Stays;
        CBUFFER_END
        float4 _SeeThrough;  // Momiq's middle, and how wide the view of him stays free (0 = nothing dissolves)
        float _MomiqFeet;    // the height of his feet
        float _TreeShake;    // 0..1, set by TreeShake
        float _FarTree;      // 0..1, how much of the long boughs is there; set by FarTree
        float4 _Onlookers[4]; // the eyes of everybody who watches, and how wide the view of them stays free; set by FarTree

        float3 Sway(float3 p, half loose)
        {
            float t = _Time.y;
            float3 slow = float3(sin(t * 0.9 + p.y * 0.21 + p.x * 0.13), sin(t * 1.3 + p.x * 0.19 + p.z * 0.17), cos(t * 0.8 + p.y * 0.18 + p.z * 0.12)) * 0.03;
            float3 wild = float3(sin(t * 23 + p.y * 0.5 + p.z * 0.3), sin(t * 29 + p.x * 0.4 + p.y * 0.3), cos(t * 21 + p.y * 0.4 + p.x * 0.3)) * float3(0.12, 0.22, 0.12);
            return p + (slow + wild * _TreeShake) * loose;
        }

        // 0 where p would hide what (its middle, and how wide the view of it stays free), 1 where it doesn't.
        float View(float3 p, float3 eye, float4 what, float least)
        {
            float3 to = what.xyz - eye;
            float far = length(to), along = dot(p - eye, to / far);
            if (along <= 0 || along >= far - 0.35) return 1;
            float side = length(p - eye - to / far * along), hole = what.w * saturate(least + along / far);
            return smoothstep(hole * 0.75, hole * 1.35, side);
        }

        // Dissolves in a fine pattern, so nothing needs to be transparent.
        void Dissolve(float3 p, float2 pixel)
        {
            bool bough = _Far > 0.5;
            if (_Stays > 0.5 || (_SeeThrough.w <= 0 && !bough)) return;
            float3 eye = _WorldSpaceCameraPos;
            float close = distance(p, eye), keep = 1;
            if (_SeeThrough.w > 0)
            {
                float4 him = _SeeThrough;
                float hides = 1;
                if (_Wood > 0.5)
                {
                    him.w *= 0.5;
                    // What is under his feet carries him, so it stays; unless we look up at him from below.
                    hides = max(smoothstep(_MomiqFeet + 0.05, _MomiqFeet + 0.5, p.y), smoothstep(_MomiqFeet, _MomiqFeet - 1.5, eye.y));
                }
                keep = min(smoothstep(0.7, 2.6, close), lerp(1, View(p, eye, him, 0.35), hides));
            }
            if (bough)
            {
                keep = min(keep, min(_FarTree, smoothstep(9, 18, close)));
                for (int i = 0; i < 4; i++) if (_Onlookers[i].w > 0) keep = min(keep, View(p, eye, _Onlookers[i], 0));
            }
            float grain = frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715))));
            clip(keep - grain * 0.98 - 0.01);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; half3 c : COLOR; float fog : TEXCOORD3; float4 t : TEXCOORD4; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.ws = Sway(TransformObjectToWorld(v.p.xyz), v.c.a * _Loose);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.t = float4(TransformObjectToWorldDir(v.t.xyz), v.t.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.c = v.c.rgb;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                Dissolve(i.ws, i.cs.xy);
                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.cs;
                d.normalWS = SafeNormalize(i.n) * ((front || _Through > 0) ? 1 : -1);
                #ifdef _NORMALMAP
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                d.normalWS = SafeNormalize(bump.x * i.t.xyz + bump.y * i.t.w * cross(i.n, i.t.xyz) + bump.z * i.n);
                #endif
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                #endif
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1), i.fog);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.bakedGI = SampleSH(d.normalWS);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = _BaseColor.rgb * i.c * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                s.metallic = _Metallic;
                s.smoothness = _Smoothness;
                s.occlusion = 1;
                s.alpha = 1;
                half facing = saturate(dot(SafeNormalize(i.n), d.viewDirectionWS));
                s.emission = _EmissionColor.rgb * lerp(half3(1, 1, 1), s.albedo, _Tinted)
                    * lerp(half3(1, 1, 1), lerp(half3(0.42, 0.13, 0.03), half3(1.7, 1.55, 1.3), facing * facing), _Core);
                Light sun = GetMainLight(d.shadowCoord);
                s.emission += s.albedo * sun.color * (saturate(-dot(d.normalWS, sun.direction)) * _Through * 0.6 * sun.shadowAttenuation);
                half4 c = UniversalFragmentPBR(d, s);
                // Dark green mirrors more of the yellow wallpaper than it shows of itself, and a fir would look dead.
                c.rgb = lerp(c.rgb, Luminance(c.rgb) * s.albedo / max(Luminance(s.albedo), 0.001), _Keep);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                return half4(min(c.rgb, 24), 1); // right next to a bulb the light would be endless, and one such dot glows over half the screen
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(float4 p : POSITION, float3 n : NORMAL, half4 c : COLOR) : SV_POSITION
            {
                float3 ws = Sway(TransformObjectToWorld(p.xyz), c.a * _Loose);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(n), _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            V Vert(float4 p : POSITION, half4 c : COLOR) { V o; o.ws = Sway(TransformObjectToWorld(p.xyz), c.a * _Loose); o.cs = TransformWorldToHClip(o.ws); return o; }
            half4 Frag(V i) : SV_Target { Dissolve(i.ws, i.cs.xy); return i.cs.z; }
            ENDHLSL
        }
    }
}
