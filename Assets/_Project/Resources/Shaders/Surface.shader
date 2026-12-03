// Port of shaders/surface.vert + surface.frag. Colours are computed in display (gamma) space like the original,
// written raw into a float target, and only converted for the screen at the very end of the frame.
Shader "Sundown/Surface"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        _Wear ("Wear", Float) = 0
        _CarFinish ("Car finish", Float) = 0
        _GlassAlpha ("Glass alpha", Float) = 0
        _ColorScale ("Color scale", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float _Wear, _CarFinish, _GlassAlpha;
        float4 _ColorScale;
        float _SrcBlend, _DstBlend, _ZWrite;
    CBUFFER_END

    float3 WearLocal(float3 local)
    {
        if (_Wear > 0.0)
        {
            float front = smoothstep(.6, 2.45, local.z);
            local.z -= _Wear * .61 * front;
            local.x += _Wear * .14 * front * front;
            local.y -= _Wear * .16 * front * (.7 + .3 * sin(local.x * 8.0));
        }
        return local;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            TEXTURE2D(_Lightfield); SAMPLER(sampler_Lightfield);
            TEXTURECUBE(_CarEnv); SAMPLER(sampler_CarEnv);
            float _HasCarEnv, _ClipWaterSide, _ClockTime, _LampOn, _UseShadow, _ShotGlow;
            float3 _ProbeOrigin, _Eye, _SunDir, _LampPos, _LampDir, _ShotPos;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 bodyPos : TEXCOORD2;
                nointerpolation float4 col : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.bodyPos = v.positionOS.xyz;
                float3 local = WearLocal(v.positionOS.xyz);
                o.wp = TransformObjectToWorld(local);
                o.wn = normalize(mul((float3x3)GetObjectToWorldMatrix(), v.normalOS));
                o.uv = v.uv;
                o.col = v.color;
                o.positionCS = TransformWorldToHClip(o.wp);
                return o;
            }

            float windowLight(int2 cell, int seed)
            {
                uint v = (uint)cell.x * 1664525u + (uint)cell.y * 1013904223u + (uint)seed * 747796405u;
                v = (v ^ (v >> 16u)) * 2246822519u;
                return float(v & 65535u) / 65535.0;
            }

            float insideRoom(float3 wp, float2 center, float2 halfSize)
            {
                float2 distanceToWall = halfSize - abs(wp.xz - center);
                return min(distanceToWall.x, distanceToWall.y);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 wp = i.wp;
                float4 col = i.col;
                if (_ClipWaterSide > .5 && wp.y < -.84) discard;
                int m = (int)(col.a * 255.0 + 0.5);
                float2 corner = float2(m % 8, m / 8);
                float2 tiled = frac(i.uv);
                if (m >= 16) tiled = clamp(i.uv, 0.0, 1.0);
                float2 st = (corner + .012 + .976 * tiled) / float2(8, 4);
                float4 stone = SAMPLE_TEXTURE2D_GRAD(_Atlas, sampler_Atlas, st, ddx(i.uv) / float2(8, 4), ddy(i.uv) / float2(8, 4));
                float3 n = normalize(i.wn), view = normalize(_WorldSpaceCameraPos - wp);
                float lam = max(0.0, dot(n, _SunDir));
                float shadow = 1.0;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_UseShadow > .5)
                {
                    float4 shadowCoord = TransformWorldToShadowCoord(wp);
                    shadow = MainLightRealtimeShadow(shadowCoord);
                }
                #endif
                float3 diffuse = stone.rgb * col.rgb;
                float3 light = float3(.58, .57, .70) + float3(.52, .33, .18) * lam * (.28 + .72 * shadow) + .08 * max(n.y, 0.0);
                float2 marketSize = float2(7.8, 6.6);
                float shops = max(insideRoom(wp, float2(265., -144.1), marketSize), insideRoom(wp, float2(-535., -223.1), marketSize));
                shops = max(shops, max(insideRoom(wp, float2(-407., 96.9), marketSize), insideRoom(wp, float2(-87., -159.1), marketSize)));
                shops = max(shops, max(insideRoom(wp, float2(201., 96.), float2(7.8, 6.3)), insideRoom(wp, float2(195., 31.), float2(10., 6.7))));
                float interior = smoothstep(-.35, .90, shops);
                light += float3(.32, .29, .20) * interior * (1. - smoothstep(2.8, 4.15, wp.y));
                float flatRoom = smoothstep(-.20, .45, insideRoom(wp, float2(192., 213.5), float2(4.81, 3.51))) * (1. - smoothstep(3.05, 3.48, wp.y));
                float lampA = exp(-.36 * length((wp - float3(191.55, 2.6, 213.15)) * float3(1., .55, 1.)));
                float windowFill = exp(-.28 * length(wp - float3(195., 1.9, 210.3)));
                light += flatRoom * (float3(.23, .18, .13) + lampA * float3(.39, .25, .13) + windowFill * float3(.12, .18, .22));
                float3 color = diffuse * light;
                if (m == 3 || m == 4)
                {
                    float lit = smoothstep(.48, .72, windowLight(int2(floor(i.uv)), (int)(col.r * 255. + .5)));
                    color += stone.a * lerp(float3(.05, .09, .16), float3(.96, .58, .34), lit);
                }
                if (m == 8) color = col.rgb * 1.65 + .045;
                if (m >= 16) color = stone.rgb * (.90 + .36 * stone.a);
                if (m == 14 || m == 7 || m == 11)
                {
                    float shine = pow(max(0., dot(reflect(-_SunDir, n), view)), m == 14 ? 21. : 40.);
                    color += float3(.95, .45, .25) * shine * .75;
                    if (m == 14) color += float3(.29, .32, .40) * pow(1. - abs(dot(n, view)), 2.);
                }
                float fresnel = pow(1. - saturate(abs(dot(n, view))), 3.);
                if (_CarFinish > .5 && (m == 7 || m == 11 || m == 14))
                {
                    float3 reflection = reflect(-view, n);
                    float3 env = lerp(float3(.47, .33, .39), float3(.76, .66, .78), smoothstep(-.2, .22, reflection.y));
                    // Box-project the local probe to keep recognizable facades from sliding over nearby cars.
                    float3 delta = wp - _ProbeOrigin;
                    float3 safeDir = lerp(float3(-1, -1, -1), float3(1, 1, 1), step(float3(0, 0, 0), reflection)) * max(abs(reflection), float3(.001, .001, .001));
                    float3 wall = (sign(safeDir) * float3(40., 37., 40.) - delta) / safeDir;
                    float travel = max(0., min(wall.x, min(wall.y, wall.z)));
                    float3 localRay = lerp(reflection, normalize(delta + reflection * travel), .70 * (1. - smoothstep(16., 42., length(delta))));
                    env = lerp(env, SAMPLE_TEXTURECUBE_LOD(_CarEnv, sampler_CarEnv, localRay, 0).rgb, _HasCarEnv * (1. - smoothstep(55., 115., length(delta))));
                    float amount = m == 14 ? .40 + .44 * fresnel : (m == 7 ? .31 + .38 * fresnel : .13 + .52 * fresnel);
                    color = lerp(color, env, amount * (1. - _Wear * .5));
                    if (m == 11) color += env * col.rgb * .09;
                }
                if (m == 0 || m == 1)
                {
                    float3 reflected = SAMPLE_TEXTURE2D(_Lightfield, sampler_Lightfield, (wp.xz + float2(832., 512.)) / float2(1248., 1024.)).rgb;
                    float sheen = (.12 + .65 * pow(1. - abs(dot(n, view)), 2.)) * smoothstep(.22, .9, stone.r);
                    color += reflected * sheen * .52;
                    color += float3(.48, .23, .18) * pow(max(0., dot(reflect(-_SunDir, n), view)), 13.) * .48;
                }
                float3 delta2 = wp - _LampPos;
                float range = length(delta2);
                if (_LampOn > .5 && range < 43. && range > .1)
                {
                    float beam = smoothstep(.87, .985, dot(normalize(delta2), _LampDir));
                    float offset = dot(delta2, normalize(float3(_LampDir.z, 0, -_LampDir.x)));
                    float spread = .65 + range * .115;
                    float pair = exp(-pow((abs(offset) - .78) / spread, 2.));
                    color += diffuse * float3(1.05, .90, .66) * beam * pair * (1. - smoothstep(1., 43., range)) * .85;
                }
                if (_ShotGlow > .002)
                {
                    float3 toFlash = _ShotPos - wp;
                    float d2 = dot(toFlash, toFlash);
                    color += diffuse * float3(1.5, .84, .37) * _ShotGlow * max(.12, dot(n, toFlash * rsqrt(max(.001, d2)))) / (1. + d2 * 1.25);
                }
                float scrape = smoothstep(.1, 1., .36 + i.bodyPos.z * .42 + .11 * sin(i.bodyPos.x * 13. + i.bodyPos.z * 7.));
                color = lerp(color, float3(.16, .14, .17), _Wear * scrape * .81) * _ColorScale.rgb;
                float fog = 1. - exp(-length(wp - _Eye) * .00165);
                color = lerp(color, float3(.76, .55, .63), min(.85, fog));
                float alpha = _GlassAlpha > .5 ? (.33 + .42 * fresnel) : 1.;
                return float4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(WearLocal(v.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(WearLocal(v.positionOS.xyz));
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
