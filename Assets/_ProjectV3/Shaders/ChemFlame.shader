// ChemLabSim v3 — flame of the burn bench (URP, additive billboard)
// One quad, uv.x across and uv.y up. A diffusion flame drawn in three layers:
//   sheet  thin blue reaction zone, brightest at the edges, always at the base
//   soot   glowing yellow body above the base (_Soot, 0..1)
//   tint   colour given by a salt or a burning element (_Tint, 0..1)
// All inputs come from BurnState / FlameLook; the shader decides no chemistry.

Shader "ChemLabSim/Flame"
{
    Properties
    {
        _TintColor ("Salt / element colour", Color) = (1, 0.76, 0.1, 1)
        _CleanColor ("Clean flame colour", Color) = (0.16, 0.34, 1, 1)
        _SootColor ("Soot glow colour", Color) = (1, 0.62, 0.18, 1)
        _Tint ("Tint", Range(0, 1)) = 0
        _Soot ("Soot", Range(0, 1)) = 0
        _Brightness ("Brightness", Float) = 1
        _Clock ("Animation clock (puffs)", Float) = 0
        _BaseWidth ("Pool width / quad width", Range(0.05, 1)) = 0.6
        _Aspect ("Quad height / width", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ChemFlame"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _CleanColor;
                float4 _SootColor;
                float _Tint;
                float _Soot;
                float _Brightness;
                float _Clock;
                float _BaseWidth;
                float _Aspect;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // FLAME-BEGIN (plain functions, no Unity macros)
            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x),
                            lerp(Hash(i + float2(0.0, 1.0)), Hash(i + float2(1.0, 1.0)), f.x), f.y);
            }

            float3 Flame(float2 uv)
            {
                float t = _Clock;
                float x = (uv.x - 0.5) * 2.0;
                // The tip puffs: the visible height rises and falls with the clock.
                float y = uv.y * (1.12 + 0.22 * (Noise(float2(t, 7.3)) - 0.5));

                // Rising hot gas bends the flame, more so near the tip.
                float2 flow = float2(x * 1.6, y * _Aspect * 1.7 - t * 1.6);
                float sway = Noise(float2(y * 1.7 - t * 0.9, 3.1)) - 0.5;
                float n = Noise(flow * 1.3 + 11.0) * 0.65 + Noise(flow * 2.9 + 5.0) * 0.35 - 0.5;
                x += (sway * 1.1 * y + n * 0.75 * smoothstep(0.08, 0.9, y)) * _BaseWidth;

                // Outline: as wide as the pool at the base, drawn in by the inflowing air, then a tip.
                float neck = lerp(1.0, 0.78, smoothstep(0.0, 0.22, y));
                float w = _BaseWidth * neck * pow(saturate(1.0 - pow(abs(y), 1.7)), 0.85);
                float d = (w - abs(x)) / max(_BaseWidth, 0.01);     // 0 at the edge, up to 1 inside
                float soft = 0.16 + 0.30 * y;                       // the edge blurs as the flame gets turbulent
                float body = smoothstep(0.0, soft, d);
                float sheet = body * (1.0 - 0.72 * smoothstep(0.10, 0.45, d));
                float fade = smoothstep(0.0, 0.03, uv.y) * (1.0 - smoothstep(0.72, 1.0, y));

                float base = 1.0 - smoothstep(0.05, 0.42, y);       // blue zone at the bottom
                float3 clean = _CleanColor.rgb * sheet * (0.55 + 0.55 * base);

                // Little soot glows only near the tip; a lot fills the flame from just above the base.
                float sootStart = lerp(0.85, 0.04, saturate(_Soot * 2.0));
                float sootZone = smoothstep(sootStart, sootStart + lerp(0.08, 0.34, saturate(_Soot * 2.0)), y);
                float glow = body * sootZone * (0.75 + 0.5 * n);
                float3 soot = _SootColor.rgb * glow * (0.60 + 1.00 * _Soot) * step(0.001, _Soot);

                float inner = lerp(sheet, body, 0.55) * smoothstep(-0.05, 0.22, y) * (0.85 + 0.5 * n);
                float hot = smoothstep(0.35, 0.95, d) * (1.0 - 0.6 * y);   // the core burns out towards white
                float3 tint = lerp(_TintColor.rgb, float3(1.0, 1.0, 1.0), 0.06 * hot) * inner * 1.25;

                float3 fuel = clean * (1.0 - 0.92 * sootZone * step(0.001, _Soot)) + soot;
                return lerp(fuel, tint + clean * 0.12 * base, _Tint) * fade * _Brightness;
            }
            // FLAME-END

            float4 frag(Varyings IN) : SV_Target
            {
                return float4(max(Flame(IN.uv), 0.0), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
