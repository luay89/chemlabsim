// ChemLabSim v3 — element sample in a glass cube, drawn on a UI rectangle
// The whole scene is ray-marched inside the fragment shader, so the card needs no camera, light,
// layer or render texture and clips inside a scroll view like any other UI graphic.
//
// _Finish: 0 empty, 1 metal, 2 rough solid, 3 crystals, 4 liquid metal, 5 liquid with vapour, 6 gas
// _Tint:   colour of the sample (gas: white = colourless, nothing is drawn but the glass)
// _Glow:   linear colour of an electric discharge; a = strength
//
// Everything between CORE BEGIN and CORE END is plain float math without Unity calls.

Shader "ChemLabSim/ElementSample"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Sample colour", Color) = (0.7, 0.7, 0.7, 1)
        _Glow ("Discharge glow (linear rgb, strength)", Vector) = (0, 0, 0, 0)
        _Finish ("Finish", Float) = 1
        _Yaw ("Yaw", Float) = 0.6
        _Pitch ("Pitch", Float) = 0.35
        _Clock ("Clock", Float) = 0

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "ElementSample"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Tint;
            float4 _Glow;
            float _Finish;
            float _Yaw;
            float _Pitch;
            float _Clock;
            float4 _ClipRect;

            // CORE BEGIN
            float hash31(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float noise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(hash31(i), hash31(i + float3(1, 0, 0)), f.x);
                float b = lerp(hash31(i + float3(0, 1, 0)), hash31(i + float3(1, 1, 0)), f.x);
                float c = lerp(hash31(i + float3(0, 0, 1)), hash31(i + float3(1, 0, 1)), f.x);
                float d = lerp(hash31(i + float3(0, 1, 1)), hash31(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            float fbm(float3 p)
            {
                return noise3(p) * 0.55 + noise3(p * 2.1) * 0.3 + noise3(p * 4.3) * 0.15;
            }

            float3 rotateY(float3 p, float a)
            {
                float s = sin(a);
                float c = cos(a);
                return float3(c * p.x + s * p.z, p.y, c * p.z - s * p.x);
            }

            float3 rotateX(float3 p, float a)
            {
                float s = sin(a);
                float c = cos(a);
                return float3(p.x, c * p.y - s * p.z, s * p.y + c * p.z);
            }

            float box(float3 p, float3 b, float r)
            {
                float3 q = abs(p) - b + r;
                return length(max(q, float3(0, 0, 0))) + min(max(q.x, max(q.y, q.z)), 0.0) - r;
            }

            // A cast nugget: a block cut by tilted planes.
            float nugget(float3 p)
            {
                float d = box(p, float3(0.62, 0.46, 0.52), 0.05);
                d = max(d, dot(p, normalize(float3(1, 1, 0.4))) - 0.52);
                d = max(d, dot(p, normalize(float3(-1, 0.9, 0.5))) - 0.55);
                d = max(d, dot(p, normalize(float3(0.3, 0.8, -1))) - 0.50);
                d = max(d, dot(p, normalize(float3(-0.6, 0.7, -0.9))) - 0.53);
                d = max(d, dot(p, normalize(float3(0.8, -0.5, 0.9))) - 0.56);
                d = max(d, dot(p, normalize(float3(-0.9, -0.4, 0.8))) - 0.58);
                return d + (noise3(p * 7.0) - 0.5) * 0.018;
            }

            float lump(float3 p)
            {
                float d = length(p * float3(0.85, 1.25, 0.9)) - 0.56;
                return (d + (fbm(p * 3.5) - 0.5) * 0.34 + (noise3(p * 17.0) - 0.5) * 0.04) * 0.6;
            }

            float gem(float3 p, float size, float stretch)
            {
                p.y /= stretch;
                p = abs(p);
                float side = max(p.x * 0.866 + p.z * 0.5, p.z) - size * 0.55;
                float tip = (p.x + p.y * 0.9 + p.z) * 0.6 - size * 0.75;
                return max(side, tip) * 0.8;
            }

            float crystals(float3 p)
            {
                p.y += 0.12;
                float d = gem(p, 0.62, 1.15);
                d = min(d, gem(rotateX(p - float3(0.38, -0.12, 0.12), 0.7), 0.42, 1.2));
                d = min(d, gem(rotateX(rotateY(p - float3(-0.36, -0.14, -0.08), 1.1), -0.8), 0.40, 1.3));
                d = min(d, gem(rotateX(rotateY(p - float3(0.02, -0.22, 0.42), 0.5), 1.1), 0.34, 1.3));
                d = min(d, gem(rotateX(p - float3(-0.12, -0.2, -0.42), -1.0), 0.34, 1.2));
                return d;
            }

            float liquidLevel(float3 p, float clock)
            {
                return -0.12 + 0.035 * sin(p.x * 3.0 + clock * 1.6) + 0.028 * sin(p.z * 3.7 - clock * 1.25)
                     + 0.05 * sin(clock * 0.8) * p.x;
            }

            float sampleShape(float3 p, float finish, float clock)
            {
                float d = 0.0;
                if (finish < 3.5)
                {
                    // Solids rest near the floor of the cube.
                    float3 s = (p + float3(0, 0.30, 0)) / 1.32;
                    if (finish < 1.5) d = nugget(s);
                    else if (finish < 2.5) d = lump(s);
                    else d = crystals(s);
                    d *= 1.32;
                }
                else
                {
                    // Liquids fill the cube from wall to wall up to their level.
                    d = max(box(p, float3(0.985, 0.985, 0.985), 0.03), (p.y - liquidLevel(p, clock)) * 0.85);
                }
                return d;
            }

            float3 sampleNormal(float3 p, float finish, float clock)
            {
                float e = 0.004;
                float d = sampleShape(p, finish, clock);
                return normalize(float3(sampleShape(p + float3(e, 0, 0), finish, clock) - d,
                                        sampleShape(p + float3(0, e, 0), finish, clock) - d,
                                        sampleShape(p + float3(0, 0, e), finish, clock) - d) + float3(1e-6, 0, 0));
            }

            // A small photo studio: dark floor, soft sky, two light boxes.
            float3 studio(float3 d, float yaw)
            {
                d = rotateY(d, -yaw);        // the lights stay still while the cube turns
                float3 c = lerp(float3(0.03, 0.035, 0.05), float3(0.32, 0.38, 0.48), smoothstep(-0.5, 0.9, d.y));
                c += float3(2.3, 2.2, 2.05) * smoothstep(0.80, 0.93, dot(d, normalize(float3(-0.55, 0.75, -0.45))));
                c += float3(0.75, 0.9, 1.15) * smoothstep(0.86, 0.96, dot(d, normalize(float3(0.85, 0.25, -0.5))));
                c += float3(0.30, 0.28, 0.26) * smoothstep(0.55, 0.95, dot(d, normalize(float3(0.1, 0.35, 1.0))));
                return c;
            }

            float2 hitBox(float3 ro, float3 rd, float3 b)
            {
                float3 inv = 1.0 / (rd + float3(1e-5, 1e-5, 1e-5));
                float3 n = inv * ro;
                float3 k = abs(inv) * b;
                float3 t1 = -n - k;
                float3 t2 = -n + k;
                return float2(max(max(t1.x, t1.y), t1.z), min(min(t2.x, t2.y), t2.z));
            }

            // Colour and opacity of one pixel; q runs from -1 to 1 across the rectangle.
            float4 drawSample(float2 q, float3 tint, float4 glow, float finish, float yaw, float pitch, float clock)
            {
                float3 ro = float3(0, 0, -5.2);
                float3 rd = normalize(float3(q * 0.335, 1.0));
                ro = rotateY(rotateX(ro, pitch), yaw);
                rd = rotateY(rotateX(rd, pitch), yaw);

                float2 t = hitBox(ro, rd, float3(1, 1, 1));
                if (t.x > t.y) return float4(0, 0, 0, 0);

                float3 entry = ro + rd * t.x;
                float3 leave = ro + rd * t.y;
                float3 colour = float3(0, 0, 0);
                float cover = 0.0;

                // Solid or liquid sample.
                float hit = -1.0;
                if (finish > 0.5 && finish < 5.5)
                {
                    float s = max(t.x, 0.0);
                    for (int i = 0; i < 64; i++)
                    {
                        float d = sampleShape(ro + rd * s, finish, clock);
                        if (d < 0.0015) { hit = s; break; }
                        s += max(d, 0.002);
                        if (s > t.y) break;
                    }
                }
                if (hit > 0.0)
                {
                    float3 p = ro + rd * hit;
                    float3 n = sampleNormal(p, finish, clock);
                    float3 r = reflect(rd, n);
                    float facing = saturate(-dot(rd, n));
                    float edge = pow(1.0 - facing, 5.0);
                    float light = saturate(dot(rotateY(n, -yaw), normalize(float3(-0.5, 0.8, -0.4)))) * 0.75
                                + saturate(dot(rotateY(n, -yaw), normalize(float3(0.8, 0.2, -0.5)))) * 0.25 + 0.12;
                    if (finish < 1.5 || (finish > 3.5 && finish < 4.5))
                    {
                        float3 f = lerp(tint, float3(1, 1, 1), edge);
                        if (finish < 1.5)
                        {
                            float brushed = 0.88 + 0.12 * noise3(float3(p.x * 34.0, p.y * 5.0, p.z * 34.0));
                            n = normalize(n + (float3(noise3(p * 11.0), noise3(p * 11.0 + 7.0), noise3(p * 11.0 + 13.0)) - 0.5) * 0.09);
                            r = reflect(rd, n);
                            colour = f * (studio(r, yaw) * 0.85 * brushed + light * 0.28);
                        }
                        else
                        {
                            // Mercury is a mirror: bright sky above, a sharp dark horizon, the bench below.
                            float up = r.y + 0.5 * p.y + 0.10 * (noise3(p * 2.6 + clock * 0.15) - 0.5);
                            float3 mirror = lerp(float3(0.34, 0.36, 0.40), float3(0.05, 0.055, 0.07), smoothstep(-0.95, -0.35, up));
                            mirror = lerp(mirror, float3(0.58, 0.64, 0.74), smoothstep(0.02, 0.60, up));
                            colour = f * (mirror + studio(r, yaw) * 0.8);
                        }
                    }
                    else if (finish < 2.5)
                        colour = tint * light * (0.75 + 0.5 * noise3(p * 23.0)) + studio(r, yaw) * (0.02 + 0.1 * edge);
                    else if (finish < 3.5)
                    {
                        float inner = 0.55 + 0.45 * noise3(p * 5.0 + r * 1.5);
                        colour = tint * (light * inner + 0.12) + studio(r, yaw) * (0.07 + 0.55 * edge);
                    }
                    else
                    {
                        // Bromine: light is absorbed quickly, so thin edges are redder than the bulk.
                        float path = saturate((t.y - hit) * 0.6);
                        colour = lerp(tint * 3.0, tint * 0.6, path) * (light * 0.7 + 0.2) + studio(r, yaw) * (0.04 + 0.6 * edge);
                    }
                    cover = 1.0;
                }

                // Vapour, coloured gas and discharge glow, summed along the ray.
                float reach = hit > 0.0 ? hit : t.y;
                float whiteness = min(tint.r, min(tint.g, tint.b));
                float vapour = finish > 4.5 && finish < 5.5 ? 0.62 : 0.0;
                if (finish > 5.5) vapour = saturate((0.96 - whiteness) * 1.6) * 0.62;
                if (vapour > 0.001 || glow.a > 0.001)
                {
                    float3 gasTint = finish < 5.5 ? float3(0.62, 0.17, 0.03) : tint;
                    float stepLength = (reach - t.x) / 14.0;
                    float through = 1.0;
                    float3 emitted = float3(0, 0, 0);
                    for (int j = 0; j < 14; j++)
                    {
                        float3 g = ro + rd * (t.x + (float(j) + 0.5) * stepLength);
                        float swirl = fbm(g * 1.7 + float3(0, -clock * 0.16, clock * 0.05));
                        through *= exp(-vapour * stepLength * (0.35 + 1.3 * swirl));
                        float column = exp(-dot(g.xz, g.xz) * 9.0) * smoothstep(0.98, 0.80, abs(g.y));
                        float halo = exp(-dot(g.xz, g.xz) * 1.8) * 0.16;
                        emitted += glow.rgb * (column * (1.7 + 1.1 * swirl) + halo) * stepLength;
                    }
                    float haze = 1.0 - through;
                    colour = lerp(colour, gasTint * 0.8, haze);
                    cover = 1.0 - (1.0 - cover) * (1.0 - haze);
                    float3 light3 = emitted * glow.a * 1.9;
                    float strength = saturate(max(light3.r, max(light3.g, light3.b)));
                    colour = colour * cover + light3 + float3(1, 1, 1) * strength * strength * 0.22;
                    cover = max(cover, strength);
                    colour /= max(cover, 0.001);
                }

                // Glass: reflections on the near and far faces and bright edges.
                float3 a = abs(entry);
                float3 nearNormal = a.x > a.y && a.x > a.z ? float3(sign(entry.x), 0, 0)
                                  : a.y > a.z ? float3(0, sign(entry.y), 0) : float3(0, 0, sign(entry.z));
                float3 b = abs(leave);
                float3 farNormal = b.x > b.y && b.x > b.z ? float3(-sign(leave.x), 0, 0)
                                 : b.y > b.z ? float3(0, -sign(leave.y), 0) : float3(0, 0, -sign(leave.z));
                float grazing = pow(1.0 - saturate(-dot(rd, nearNormal)), 3.0);
                float middle = a.x + a.y + a.z - max(a.x, max(a.y, a.z)) - min(a.x, min(a.y, a.z));
                float rim = smoothstep(0.925, 0.99, middle);
                float farMiddle = b.x + b.y + b.z - max(b.x, max(b.y, b.z)) - min(b.x, min(b.y, b.z));
                float farRim = smoothstep(0.945, 0.99, farMiddle) * (1.0 - cover);
                float3 shine = studio(reflect(rd, nearNormal), yaw) * (0.055 + 0.35 * grazing)
                             + studio(reflect(rd, farNormal), yaw) * 0.05 * (1.0 - cover)
                             + float3(0.62, 0.78, 0.95) * (rim * 0.42 + farRim * 0.20);
                float shineCover = saturate(max(shine.r, max(shine.g, shine.b)) + 0.05);

                float alpha = 1.0 - (1.0 - cover) * (1.0 - shineCover);
                float3 total = (colour * cover + shine) / max(alpha, 0.001);
                total = total / (1.0 + total * 0.22);        // soft shoulder for the light boxes
                return float4(saturate(total), saturate(alpha));
            }
            // CORE END

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xy;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 c = drawSample(i.uv * 2.0 - 1.0, _Tint.rgb, _Glow, _Finish, _Yaw, _Pitch, _Clock);
                c.a *= i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
