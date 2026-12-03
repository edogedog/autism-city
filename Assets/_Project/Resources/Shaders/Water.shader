// Port of shaders/water.vert + water.frag: tidal flats with a planar mirror, sun glint and the baked shore glow.
Shader "Sundown/Water"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ClockTime, _HasMirror;
            float3 _Eye, _SunDir;
            float4x4 _MirrorProjection;
            TEXTURE2D(_Shoreglow); SAMPLER(sampler_Shoreglow);
            TEXTURE2D(_MirrorImage); SAMPLER(sampler_MirrorImage);
            float4 _MirrorImage_TexelSize;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 wp : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 p = v.positionOS;
                p.y += .085 * sin(p.x * .19 + p.z * .10 + _ClockTime * 1.13) + .05 * sin(p.z * .32 - _ClockTime * 1.4);
                o.wp = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.wp);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 wp = i.wp;
                float2 p = wp.xz;
                float t = _ClockTime;
                float rip = sin(dot(p, float2(.58, .41)) + t * 1.7) + .47 * sin(dot(p, float2(.75, -.93)) - t * 2.1);
                float distanceToEye = length(_Eye - wp);
                float details = 1. - smoothstep(28., 190., distanceToEye);
                float2 capillary = float2(cos(dot(p, float2(1.72, .80)) + t * 2.4), sin(dot(p, float2(1.08, -1.49)) - t * 2.1));
                float3 n = normalize(float3(.048 * cos(p.x * .26 + t) + .027 * rip + details * .025 * capillary.x, 1.,
                                            .058 * sin(p.y * .34 - t) - .029 * rip + details * .028 * capillary.y));
                float3 view = normalize(_Eye - wp), refl = reflect(-view, n);
                float f = .14 + .86 * pow(1. - saturate(dot(n, view)), 3.);
                float3 sea = lerp(float3(.062, .36, .40), float3(.48, .58, .67), f * .80);
                if (_HasMirror > .5)
                {
                    float4 mp = mul(_MirrorProjection, float4(wp, 1.));
                    float2 st = mp.xy / max(.001, mp.w) * .5 + .5;
                    float2 jitter = n.xz * (.010 + .015 * f);
                    float2 texel = _MirrorImage_TexelSize.xy;
                    float2 blur = texel * (.65 + 1.9 * (1. - f)) + abs(jitter) * .13;
                    float2 sampleUV = clamp(st + jitter, .004, .996);
                    float3 mirrored = .46 * SAMPLE_TEXTURE2D(_MirrorImage, sampler_MirrorImage, sampleUV).rgb +
                                      .27 * SAMPLE_TEXTURE2D(_MirrorImage, sampler_MirrorImage, clamp(sampleUV + blur, .003, .997)).rgb +
                                      .27 * SAMPLE_TEXTURE2D(_MirrorImage, sampler_MirrorImage, clamp(sampleUV - blur, .003, .997)).rgb;
                    float edges = smoothstep(0., .035, min(min(st.x, st.y), min(1. - st.x, 1. - st.y)));
                    sea = lerp(sea, mirrored, edges * (.31 + .60 * f));
                }
                float glint = pow(max(0., dot(refl, _SunDir)), 46.);
                sea += glint * float3(1., .53, .24) * 1.2;
                bool channel = p.x > 83. && p.x < 141.;
                float shore = channel ? min(p.x - 84., 140. - p.x) : abs(p.x - (354. + 7. * sin(p.y * .019) + 3. * sin(p.y * .041)));
                float side = channel ? (p.x < 112. ? .16 : .50) : .83;
                float3 skyline = SAMPLE_TEXTURE2D(_Shoreglow, sampler_Shoreglow, float2(frac((p.y + 512. + rip * 1.7 + refl.z * shore * .17) / 1024.), side)).rgb;
                sea += skyline * exp(-abs(shore) * .055) * (.36 + .30 * rip) * (.45 + .55 * f);
                sea += float3(.69, .83, .75) * (1. - smoothstep(.35, 2.0, abs(shore - 1.5 - rip * .6))) * .50;
                float fog = 1. - exp(-length(wp - _Eye) * .0016);
                return float4(lerp(sea, float3(.78, .59, .66), fog), 1);
            }
            ENDHLSL
        }
    }
}
