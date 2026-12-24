// The view through the living room window: snow falling past a block of flats, some of its windows lit, frost on the
// panes. Everything is worked out from where the camera looks through the glass, so near flakes and the house behind
// them shift against each other as Momiq climbs. _Morning turns the night into a white winter day.
Shader "TwelveChimes/NightWindow"
{
    Properties
    {
        _Morning ("Morning", Range(0, 1)) = 0
        _SkyLow ("Night sky, low", Color) = (0.085, 0.075, 0.115, 1)
        _SkyHigh ("Night sky, high", Color) = (0.012, 0.018, 0.045, 1)
        _Snow ("Snow", Range(0, 2)) = 0.8
        _Frost ("Frost", Range(0, 1)) = 0.7
        _HouseDistance ("House distance", Float) = 1500
        _RoofHeight ("Roof height", Float) = 560
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "View"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Morning, _Snow, _Frost, _HouseDistance, _RoofHeight;
                half4 _SkyLow, _SkyHigh;
            CBUFFER_END

            float _TitleTime; // the title stops the game's clock, but not the snow (World/TitleScene)
            #define NOW (_Time.y + _TitleTime)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Flakes(float2 p, float cell, float speed, float seed, float blur)
            {
                p.y += NOW * speed;
                p.x += sin(NOW * 0.35 + seed) * cell * 0.4 + sin(p.y / cell * 0.7 + seed) * cell * 0.25;
                float2 id = floor(p / cell);
                float2 at = float2(Hash(id + seed), Hash(id * 1.7 + seed + 9.1)) * 0.7 + 0.15;
                float size = lerp(0.04, 0.1, Hash(id + seed * 3.3));
                return smoothstep(size + blur, size * 0.4, length(p / cell - id - at)) * step(0.35, Hash(id * 2.3 + seed));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = i.positionWS - _WorldSpaceCameraPos;
                ray /= max(abs(ray.z), 1e-3); // per unit straight out through the glass
                float up = saturate(ray.y * 0.9 + 0.35);
                half3 night = lerp(_SkyLow.rgb, _SkyHigh.rgb, up), day = lerp(half3(0.95, 0.97, 1.0), half3(0.6, 0.75, 0.95), up) * 1.35;
                half3 c = lerp(night, day, _Morning);

                // The house across the yard: nine floors of the same window.
                float2 h = i.positionWS.xy + ray.xy * _HouseDistance;
                float roof = _RoofHeight + (h.x > 420 ? 170 : 0);
                if (h.y < roof)
                {
                    float2 cell = float2(150, 165), id = floor(h / cell), at = frac(h / cell);
                    half3 wall = lerp(half3(0.03, 0.028, 0.036), half3(0.62, 0.6, 0.58), _Morning) * (0.85 + 0.3 * Hash(id));
                    float pane = step(0.24, at.x) * step(at.x, 0.76) * step(0.3, at.y) * step(at.y, 0.82);
                    float cross = step(abs(at.x - 0.5), 0.018) + step(abs(at.y - 0.66), 0.014);
                    float who = Hash(id + 3.7);
                    half3 lamp = who > 0.86 ? half3(0.35, 0.5, 0.9) * (0.7 + 0.3 * Noise(float2(NOW * 3 + who * 50, who))) // somebody's TV
                               : lerp(half3(1.0, 0.62, 0.28), half3(1.0, 0.82, 0.55), Hash(id + 8.1));
                    half3 lit = lamp * step(0.45, who) * (0.55 + 0.45 * at.y) * (0.75 + 0.25 * step(0.36, abs(at.x - 0.5) * 2));
                    half3 glass = lerp(half3(0.012, 0.014, 0.024) + lit * 0.9, half3(0.25, 0.32, 0.4), _Morning);
                    c = lerp(wall, glass, pane * (1 - saturate(cross)));
                    float ledge = step(0.2, at.x) * step(at.x, 0.8) * step(0.265, at.y) * step(at.y, 0.3);
                    c = lerp(c, lerp(half3(0.09, 0.095, 0.13), half3(1.2, 1.22, 1.28), _Morning), ledge);
                    c = lerp(c, lerp(half3(0.11, 0.11, 0.15), half3(1.25, 1.27, 1.32), _Morning), smoothstep(roof - 26, roof - 18, h.y));
                    c = lerp(c, lerp(_SkyLow.rgb, day, _Morning), 0.35); // the falling snow between here and there
                }

                float2 p = i.positionWS.xy;
                float snow = Flakes(p + ray.xy * 26, 13, 17, 1.3, 0.05) * 0.9 + Flakes(p + ray.xy * 80, 19, 24, 5.1, 0.04) * 0.7
                           + Flakes(p + ray.xy * 190, 30, 34, 9.7, 0.05) * 0.55 + Flakes(p + ray.xy * 420, 48, 48, 14.2, 0.06) * 0.4;
                c += snow * _Snow * lerp(half3(0.34, 0.33, 0.4), half3(0.5, 0.5, 0.5), _Morning);

                // Frost grows in from the edges of each pane (two panes side by side, a small one on top).
                float2 q = float2(frac(i.uv.x * 3), i.uv.y);
                float edge = min(min(q.x, 1 - q.x) * 0.45, min(q.y, 1 - q.y));
                float ice = Noise(p * 0.55) * 0.5 + Noise(p * 1.3 + 7) * 0.3 + Noise(p * 3.1 + 3) * 0.2;
                float frost = smoothstep(0.17, 0.0, edge - ice * 0.1 + 0.03) * _Frost * (0.55 + 0.45 * ice);
                c = lerp(c, lerp(half3(0.13, 0.16, 0.24), half3(1.05, 1.1, 1.2), _Morning), frost);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
