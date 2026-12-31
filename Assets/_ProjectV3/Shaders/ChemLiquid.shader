// ChemLabSim v3 — Layered Chemistry Liquid Shader (URP)
// 3-band rendering system:
//   Bottom: precipitate (solid)
//   Middle: liquid solution
//   Top: foam / bubbles
//
// Each band has independent:
//   - height (_SolidHeight / _LiquidHeight / _FoamHeight)
//   - color  (_SolidColor / _LiquidColor / _FoamColor)
//   - animation speed (_SolidAnimSpeed / _LiquidAnimSpeed / _FoamAnimSpeed)
//
// Bands are masked in Y (object height) with short smoothstep transitions.
//
// Inside the liquid band (all driven by LabBench3D from the engine's models):
//   mixing cloud  _MixColor spreads from _MixPoint until _MixUniformity = 1 (MixingModel);
//                 a short ray march through the beaker, only while the liquid is uneven
//   depth         colour and density follow the length of the view ray through the liquid (Beer–Lambert):
//                 _LiquidColor is the colour through 1/_Layers of the diameter; thinner edges are
//                 paler, and a liquid too dark to see through (_Layers > 1) stays dark
//   suspension    solid still in the liquid: cloudy below _CloudTop, clear above (PrecipitateModel)
//   hot solid     _HotColor (red heat, a = strength) and _SolidMelt (0 powder … 1 smooth, shiny melt)
//   surface       ripples around _MixPoint while liquid is poured in, roiling while boiling

Shader "ChemLabSim/Liquid"
{
    Properties
    {
        _SolidColor  ("Solid Color", Color) = (0.6, 0.55, 0.5, 0.92)
        _LiquidColor ("Liquid Color", Color) = (0.32, 0.52, 0.72, 0.80)
        _FoamColor   ("Foam Color", Color) = (1, 1, 1, 0.65)

        _SolidHeight  ("Solid Height", Range(0, 1)) = 0.1
        _LiquidHeight ("Liquid Height", Range(0, 1)) = 0.6
        _FoamHeight   ("Foam Height", Range(0, 0.3)) = 0.06

        // Backward-compatible aggregate fill (not used for masking logic).
        _FillAmount ("Fill Amount (Compat)", Range(0, 1)) = 0.6

        _WobbleX ("Wobble X", Float) = 0
        _WobbleZ ("Wobble Z", Float) = 0

        _SolidAnimSpeed  ("Solid Anim Speed", Float) = 0.2
        _LiquidAnimSpeed ("Liquid Anim Speed", Float) = 1.0
        _FoamAnimSpeed   ("Foam Anim Speed", Float) = 1.5

        _BandSoftness ("Band Edge Softness", Range(0.001, 0.05)) = 0.01
        _SolidSettle  ("Solid Settle", Range(0, 1)) = 0.7

        _ContainerBottomY ("Container Bottom Y (WS)", Float) = 0
        _ContainerHeight  ("Container Height (WS)", Float) = 1

        _GlowIntensity ("Glow Intensity", Range(0, 1)) = 0
        _GlowColor ("Glow Color", Color) = (1, 0.5, 0.12, 1)
        _BubbleIntensity ("Bubble Intensity", Range(0, 1)) = 0
        _AnimSpeed ("Animation Speed", Float) = 1.0
        _FresnelPower ("Fresnel Power", Range(0.5, 5)) = 2.5
        _FoamWidth ("Foam Line Width", Range(0, 0.05)) = 0.015
        _FoamAmount ("Foam Amount (grain strength)", Range(0, 1)) = 1
        _FoamGrain ("Foam Bubbles (0 = smooth, e.g. ice)", Range(0, 1)) = 1

        _MixColor ("Mixing Cloud Color", Color) = (0.32, 0.52, 0.72, 0.80)
        _MixUniformity ("Mixing Uniformity (1 = even)", Range(0, 1)) = 1
        _MixTime ("Mixing Rate x Time", Float) = 0
        _MixStir ("Stirring Strength", Range(0, 1)) = 0
        _MixPoint ("Pour Point XZ (WS), Ripple Strength", Vector) = (0, 0, 0, 0)
        _Container ("Container Centre XZ (WS), Inner Radius", Vector) = (0, 0, 0.42, 0)
        _CloudColor ("Suspended Solid Color", Color) = (1, 1, 1, 1)
        _CloudAmount ("Suspended Solid Amount", Range(0, 1)) = 0
        _CloudTop ("Suspension Top (fraction of liquid)", Range(0, 1)) = 1
        _Roil ("Boiling Surface Height (WS)", Float) = 0
        _Layers ("Liquid: Depth / Depth of Its Colour", Float) = 1
        _MixLayers ("Mixing Cloud: Depth / Depth of Its Colour", Float) = 1
        _RoomLight ("Room Light (1 = on)", Range(0, 1)) = 1
        _HotColor ("Red Heat of the Solid (a = strength)", Color) = (0, 0, 0, 0)
        _SolidMelt ("Solid Is Molten", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ChemLiquid"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                float  restY       : TEXCOORD5;   // height before the surface is displaced
            };

            CBUFFER_START(UnityPerMaterial)
                half4  _SolidColor;
                half4  _LiquidColor;
                half4  _FoamColor;

                half   _SolidHeight;
                half   _LiquidHeight;
                half   _FoamHeight;
                half   _FillAmount;

                half   _WobbleX;
                half   _WobbleZ;

                half   _SolidAnimSpeed;
                half   _LiquidAnimSpeed;
                half   _FoamAnimSpeed;
                half   _BandSoftness;
                half   _SolidSettle;
                half   _ContainerBottomY;
                half   _ContainerHeight;

                half   _GlowIntensity;
                half4  _GlowColor;
                half   _BubbleIntensity;
                half   _AnimSpeed;
                half   _FresnelPower;
                half   _FoamWidth;
                half   _FoamAmount;
                half   _FoamGrain;

                half4  _MixColor;
                float4 _MixPoint;
                float4 _Container;
                half4  _CloudColor;
                float  _MixTime;
                half   _MixStir;
                half   _MixUniformity;
                half   _CloudAmount;
                half   _CloudTop;
                float  _Roil;
                half4  _HotColor;
                half   _SolidMelt;
                half   _RoomLight;
                float  _Layers;
                float  _MixLayers;
            CBUFFER_END

            // Simple noise for bubble pattern
            half SimpleNoise(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Animated wave function for liquid surface
            half LiquidWave(float3 posWS, half time)
            {
                half speed = max(0.05h, _LiquidAnimSpeed) * max(0.05h, _AnimSpeed);
                half wave = sin(posWS.x * 3.0 + time * speed * 2.0) * _WobbleX;
                wave += cos(posWS.z * 2.5 + time * speed * 1.7) * _WobbleZ;
                wave += sin(posWS.x * 1.2 + posWS.z * 1.8 + time * speed) * 0.02;
                return wave;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // Froth: packed bubbles of uneven size and place (Voronoi cells). x = bright film between the
            // bubbles, y = random shade of the bubble. wrapX > 0: the pattern repeats after wrapX cells,
            // so the wall has no seam.
            float2 Froth(float2 p, float wrapX, float time)
            {
                float2 cell = floor(p), f = p - cell;
                float d1 = 8.0, d2 = 8.0, shade = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 o = float2(x, y), id = cell + o;
                        if (wrapX > 0.0) id.x -= wrapX * floor(id.x / max(wrapX, 1.0));
                        float a = Hash3(float3(id, 1.7)), b = Hash3(float3(id, 8.3));
                        float2 q = o + 0.5 + 0.42 * float2(sin(time * 0.7 + a * 6.2832), cos(time * 0.6 + b * 6.2832)) - f;
                        float d = length(q) - 0.25 * a;   // a: size of the bubble
                        if (d < d1) { d2 = d1; d1 = d; shade = b; }
                        else if (d < d2) d2 = d;
                    }
                return float2(1.0 - smoothstep(0.03, 0.22, d2 - d1), shade);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i),                 Hash3(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // Height of the liquid surface above its resting level (world units).
            float SurfaceHeight(float2 xz, float time)
            {
                float h = 0;
                if (_Roil > 1e-4)
                {
                    float2 p = (xz - _Container.xy) / max(_Container.z, 1e-3);
                    h += _Roil * (ValueNoise(float3(p * 3.0, time * 4.0)) + 0.5 * ValueNoise(float3(p * 7.0, time * 6.5 + 9.0)) - 0.75);
                }
                if (_MixPoint.z > 1e-3)
                {
                    float d = distance(xz, _MixPoint.xy);
                    h += _MixPoint.z * 0.010 * sin(d * 55.0 - time * 16.0) * exp(-d * 5.0);
                }
                return h;
            }

            // Share of the poured liquid at a point, before it is even: a jet sinks from the pour point
            // and its head billows outwards. Distances in container radii, y = 0 at the surface.
            float MixCloud(float3 posWS, float surfaceY)
            {
                float invR = 1.0 / max(_Container.z, 1e-3);
                float3 q = float3(posWS.x - _MixPoint.x, posWS.y - surfaceY, posWS.z - _MixPoint.y) * invR;
                float t = _MixTime;
                // Stirring creates a rotating circulation around the beaker, strongest near its centre.
                // This is a visual flow field, while the concentration/time calculation remains in MixingModel.
                if (_MixStir > 0.001h)
                {
                    float2 radial = (posWS.xz - _Container.xy) * invR;
                    float radius = length(radial);
                    float angle = _MixStir * (0.48 + 0.12 * sin(t * 2.1)) * exp(-radius * 0.55);
                    float sn = sin(angle), cs = cos(angle);
                    float2 rotated = float2(radial.x * cs - radial.y * sn, radial.x * sn + radial.y * cs);
                    q.xz = rotated - (_MixPoint.xy - _Container.xy) * invR;
                    q.xz += _MixStir * 0.055 * float2(sin(q.y * 5.0 + t * 2.8), cos(q.y * 4.3 - t * 2.2));
                }
                float n = ValueNoise(q * 3.1 + float3(0.0, t * 1.6, 0.0)) - 0.5;
                n += 0.5 * (ValueNoise(q * 6.7 + float3(t * 0.9, t * 2.3, 5.0)) - 0.5);

                float sink = min(_ContainerHeight * invR * 0.7, t * 1.5);
                float headR = 0.15 + 0.62 * t;
                float head = smoothstep(headR, headR * 0.4, length(float3(q.x, (q.y + sink) * 1.25, q.z)) + n * 0.6);
                float jetR = 0.09 + 0.22 * t;
                float jet = smoothstep(jetR, jetR * 0.3, length(q.xz) + n * 0.25) * step(-sink, q.y) * exp(-t * 1.3);
                return saturate(max(head, jet));
            }

            // Length of the view ray inside the liquid, from a point on its near side.
            float RayLength(float3 posWS, float3 dir, float surfaceY)
            {
                float2 o = posWS.xz - _Container.xy;
                float a = max(dot(dir.xz, dir.xz), 1e-5);
                float b = dot(o, dir.xz);
                float c = dot(o, o) - _Container.z * _Container.z;
                float len = (-b + sqrt(max(b * b - a * c, 0.0))) / a;
                if (dir.y < -1e-4) len = min(len, max(0.0, (_ContainerBottomY - posWS.y) / dir.y));
                if (dir.y >  1e-4) len = min(len, max(0.0, (surfaceY - posWS.y) / dir.y));
                return len;
            }

            // How much of the poured liquid shows along the view ray inside the beaker (0 old … 1 new).
            float MixAlongRay(float3 posWS, float3 dir, float surfaceY)
            {
                float len = RayLength(posWS, dir, surfaceY);
                #if defined(SHADER_API_MOBILE) || defined(SHADER_API_GLES3)
                    #define MIX_STEPS 6
                #else
                    #define MIX_STEPS 14
                #endif
                float stepLen = len / MIX_STEPS;
                float sum = 0;
                [loop] for (int i = 0; i < MIX_STEPS; i++)
                    sum += MixCloud(posWS + dir * (stepLen * (i + 0.5)), surfaceY);
                // Light is absorbed along the ray, so even a thin plume shows (Beer–Lambert).
                return 1.0 - exp(-5.0 * sum / MIX_STEPS);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.restY = posWS.y;
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                // Only the surface moves: its cap and the top edge of the wall.
                if (IN.positionOS.y > 0.999)
                    posWS.y += SurfaceHeight(posWS.xz, _Time.y);
                OUT.positionWS = posWS;
                OUT.normalWS = normalWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);

                return OUT;
            }

            half4 frag(Varyings IN, bool isFront : SV_IsFrontFace) : SV_Target
            {
                half time = _Time.y;
                half yNorm = saturate((IN.restY - _ContainerBottomY) / max(_ContainerHeight, 1e-4h));

                // --- Layer boundaries (stacked from bottom to top) ---
                half settleNoise = (SimpleNoise(IN.uv * 10.0 + float2(time * _SolidAnimSpeed * 0.15, 0)) - 0.5) * 0.02 * (1.0 - _SolidSettle);
                half solidTop = saturate(_SolidHeight + settleNoise);

                half liquidTop = saturate(solidTop + _LiquidHeight + LiquidWave(IN.positionWS, time));

                half foamWave = sin((IN.positionWS.x + IN.positionWS.z) * 4.0 + time * _FoamAnimSpeed * 2.2) * _FoamWidth;
                half foamTop = saturate(liquidTop + _FoamHeight + foamWave);

                half edge = max(0.001h, _BandSoftness);
                // Each band is whole up to its top and gives way to the next over a short edge.
                half solidMask = (1.0h - smoothstep(solidTop, solidTop + edge, yNorm)) * step(0.002h, _SolidHeight);
                half liquidMask = (1.0h - solidMask)
                                * (1.0h - _FoamAmount * smoothstep(liquidTop, liquidTop + edge, yNorm));   // no foam: liquid to the top
                half foamMask = saturate(1.0h - solidMask - liquidMask);

                // Smooth top fade instead of hard discard.
                half coverage = 1.0h - smoothstep(foamTop - edge, foamTop + edge, yNorm);
                if (IN.normalWS.y > 0.5) coverage = 1.0h;   // the top of the mesh is the top of the foam
                coverage = lerp(1.0h, coverage, _FoamAmount);   // a calm surface ends where the mesh ends

                // --- Bottom solid band (rough + opaque + settles) ---
                half solidNoise = SimpleNoise(IN.uv * 22.0 + float2(time * _SolidAnimSpeed * 0.3, time * _SolidAnimSpeed * 0.1));
                half4 solidCol = _SolidColor;
                solidCol.rgb *= lerp(lerp(0.88h, 1.08h, solidNoise), 1.0h, _SolidMelt);
                // A melt is smooth and mirrors the lights; red heat is light of its own.
                half3 toLight = normalize(half3(-0.45, 0.8, -0.4));
                half gleam = pow(saturate(dot(normalize(IN.normalWS + half3(0.05h * sin(time * 1.3 + IN.positionWS.x * 9.0), 0, 0)),
                                              normalize(toLight + IN.viewDirWS))), 40.0);
                solidCol.rgb += _SolidMelt * gleam * 0.6h;
                solidCol.rgb = lerp(solidCol.rgb, _HotColor.rgb, saturate(_HotColor.a * 1.5h)) + _HotColor.rgb * _HotColor.a * 0.15h;
                solidCol.a = saturate(_SolidColor.a + 0.15h);

                // --- Middle liquid band (smooth + refractive-ish) ---
                half4 liquidCol = _LiquidColor;
                float surfaceY = _ContainerBottomY + _ContainerHeight * (solidTop + _LiquidHeight);
                half mixed = 1.0h;
                if (_MixUniformity < 0.995h)
                {
                    // The far wall only needs the average colour; the near wall looks into the cloud.
                    float cloud = isFront
                        ? MixAlongRay(IN.positionWS, -normalize(IN.viewDirWS), surfaceY) : 0.0;
                    mixed = saturate(_MixUniformity + (1.0h - _MixUniformity) * cloud);
                    liquidCol = lerp(_LiquidColor, _MixColor, mixed);
                }
                // The far wall adds only a little of the colour; the near side carries the ray through the liquid.
                half depth = isFront
                    ? saturate(RayLength(IN.positionWS, -normalize(IN.viewDirWS), surfaceY) / (2.0 * max(_Container.z, 1e-3)) * lerp(_Layers, _MixLayers, mixed)) : saturate(0.35 * lerp(_Layers, _MixLayers, mixed));
                liquidCol.rgb = pow(max(liquidCol.rgb, 0.004h), lerp(0.45h, 1.0h, depth));
                liquidCol.a *= lerp(0.7h, 1.0h, depth);
                half distToLiquidSurface = max(0.0h, liquidTop - yNorm);
                half topBlend = saturate(1.0h - distToLiquidSurface * 8.0h);
                liquidCol.rgb *= 1.0h + 0.10h * topBlend;

                // Suspended solid: cloudy up to a front that sinks as the solid settles.
                if (_CloudAmount > 0.002h)
                {
                    float3 flow = IN.positionWS * 7.0 + float3(0.0, time * 0.35, 0.0);
                    half grain = ValueNoise(flow) * 0.65 + ValueNoise(flow * 2.7) * 0.35;
                    half yLiquid = saturate((yNorm - solidTop) / max(_LiquidHeight, 1e-3h));
                    half below = 1.0h - smoothstep(_CloudTop - 0.10h, _CloudTop + 0.04h, yLiquid + (grain - 0.5h) * 0.16h);
                    below = lerp(below, 1.0h, step(0.999h, _CloudTop));
                    half density = saturate(_CloudAmount * below * mixed * lerp(0.7h, 1.2h, grain));
                    liquidCol.rgb = lerp(liquidCol.rgb, _CloudColor.rgb * lerp(0.82h, 1.05h, grain), density * 0.92h);
                    liquidCol.a = lerp(liquidCol.a, 0.96h, density);
                }

                // pseudo-refraction highlight via animated normal-ish term
                half pseudoRefraction = 0.5h + 0.5h * sin((IN.positionWS.x * 6.0 + IN.positionWS.z * 5.0) + time * _LiquidAnimSpeed * 2.0);
                liquidCol.rgb *= 0.98h + 0.06h * pseudoRefraction;   // light through the liquid, so none from a black one

                // --- Top foam band (noisy + fading) ---
                half4 foamCol = _FoamColor;
                half foamGrain = 0.5h;
                if (_FoamAmount * _FoamGrain > 0.01h)
                {
                    const float around = 120.0;   // bubbles around the wall
                    float perUnit = around / (6.2832 * max(_Container.z, 1e-3));
                    float2 froth = IN.normalWS.y > 0.5
                        ? Froth((IN.positionWS.xz - _Container.xy) * perUnit + 200.0, 0.0, time)
                        : Froth(float2(IN.uv.x * around, IN.restY * perUnit), around, time);
                    foamGrain = lerp(0.5h, saturate(0.35h + 0.35h * froth.y + 0.4h * froth.x), _FoamGrain);
                }
                half foamFade = saturate(1.0h - (yNorm - liquidTop) / max(_FoamHeight, 0.001h));
                foamCol.a *= lerp(1.0h, 0.7h + 0.3h * foamFade, _FoamAmount) * lerp(1.0h, lerp(0.75h, 1.25h, foamGrain), _FoamAmount);
                foamCol.rgb += foamGrain * _BubbleIntensity * 0.20h * _FoamAmount;

                half4 col = 0;
                col += solidCol * solidMask;
                col += liquidCol * liquidMask;
                col += foamCol * foamMask;

                col.rgb *= coverage;
                col.a *= coverage;

                // Bubble overlay across liquid + foam
                if (_BubbleIntensity > 0.01)
                {
                    // Round on the wall: the same number of cells per unit of length both ways, 40 around.
                    float2 bubbleUV = abs(IN.normalWS.y) > 0.5
                        ? (IN.positionWS.xz - _Container.xy) * 40.0 / (6.2832 * max(_Container.z, 1e-3)) + 200.0
                        : float2(IN.uv.x * 40.0, IN.restY * 40.0 / (6.2832 * max(_Container.z, 1e-3)));
                    if (abs(IN.normalWS.y) <= 0.5) bubbleUV.y -= time * (_FoamAnimSpeed + 0.5h);   // rising, not drifting across the top
                    half bubbleNoise = SimpleNoise(floor(bubbleUV));
                    // round bubble in ~10% of the cells, bright rim and darker centre
                    half bubbleDist = length(frac(bubbleUV) - 0.5);
                    half bubbleRing = smoothstep(0.30h, 0.24h, bubbleDist) - 0.6h * smoothstep(0.22h, 0.12h, bubbleDist);
                    half bubbleMask = step(0.90h, bubbleNoise) * saturate(bubbleRing);
                    half bubbleFade = frac(bubbleUV.y) * (1.0h - frac(bubbleUV.y)) * 4.0h;
                    half bubbleLayerMask = saturate(liquidMask + foamMask);
                    col.rgb += bubbleMask * bubbleFade * _BubbleIntensity * 0.35h * bubbleLayerMask;
                }

                // Light on the moving surface: ripples from the pour, roiling while boiling.
                if (IN.normalWS.y > 0.5 && (_Roil > 1e-4 || _MixPoint.z > 1e-3))
                {
                    const float e = 0.012;
                    float h0 = SurfaceHeight(IN.positionWS.xz, time);
                    float2 slope = float2(SurfaceHeight(IN.positionWS.xz + float2(e, 0), time) - h0,
                                          SurfaceHeight(IN.positionWS.xz + float2(0, e), time) - h0) / e;
                    float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                    float3 l = normalize(float3(-0.45, 0.8, 0.4));   // towards the rim light behind the beaker
                    half spec = pow(saturate(dot(n, normalize(l + IN.viewDirWS))), 60.0);
                    col.rgb += (spec * 0.7 + (n.x + n.z) * 0.10) * coverage;
                    col.a = saturate(col.a + spec * 0.5h * coverage);
                }

                col.rgb *= _RoomLight;   // the liquid gives no light of its own when the lights go down

                // Glow (energy mapping)
                if (_GlowIntensity > 0.01)
                {
                    half pulse = 0.6 + 0.4 * sin(time * _AnimSpeed * 3.0);
                    half glowMix = _GlowIntensity * pulse;
                    col.rgb = lerp(col.rgb, _GlowColor.rgb, glowMix * 0.6);
                    col.rgb += _GlowColor.rgb * glowMix * 0.15; // additive bloom
                }

                // Fresnel rim
                half fresnel = pow(1.0 - saturate(dot(IN.normalWS, IN.viewDirWS)), _FresnelPower);
                // Mirrored room light: full on clear liquid, little on dark or powdery surfaces, or black would turn grey.
                half luminance = dot(saturate(col.rgb), half3(0.2126, 0.7152, 0.0722));
                fresnel *= (1.0h - 0.9h * solidMask) * (1.0h - _HotColor.a);
                col.rgb += fresnel * lerp(0.015h, 0.12h, luminance);
                col.a = saturate(col.a + fresnel * 0.1);

                // Fog
                col.rgb = MixFog(col.rgb, IN.fogFactor);

                return col;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
