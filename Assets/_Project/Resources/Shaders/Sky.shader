// Port of shaders/sky.vert + sky.frag: an 1800 m box that follows the eye, drawn first without depth.
Shader "Sundown/Sky"
{
    SubShader
    {
        Tags { "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "Queue"="Background" "PreviewType"="Skybox" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ClockTime;
            float3 _SunDir;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wpos = TransformObjectToWorld(v.positionOS.xyz);
                o.ray = wpos - _WorldSpaceCameraPos;
                float4 p = TransformWorldToHClip(wpos);
                #if UNITY_REVERSED_Z
                p.z = p.w * .00002;
                #else
                p.z = p.w * .99998;
                #endif
                o.positionCS = p;
                return o;
            }

            float h(float2 p) { return frac(sin(dot(p, float2(23.4, 71.1))) * 4731.53); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3. - 2. * f);
                return lerp(lerp(h(i), h(i + float2(1, 0)), f.x), lerp(h(i + float2(0, 1)), h(i + 1.), f.x), f.y);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 v = normalize(i.ray);
                float elev = max(0., v.y);
                float sun = max(0., dot(v, _SunDir));
                float3 sky = lerp(float3(.99, .67, .60), float3(.67, .45, .65), smoothstep(-.04, .25, elev));
                sky = lerp(sky, float3(.13, .23, .44), smoothstep(.18, .75, elev));
                sky += float3(.27, .10, .01) * pow(sun, 9.);
                float2 p = v.xz / (.12 + elev) * float2(1.8, 3.0) + float2(_ClockTime * .002, 0);
                float cloud = noise(p) * .54 + noise(p * 2.45) * .28 + noise(p * 6.) * .18;
                float veil = smoothstep(.48, .78, cloud) * smoothstep(.012, .13, elev);
                sky = lerp(sky, lerp(float3(.89, .64, .70), float3(1., .78, .61), sun), veil * .69);
                float disk = smoothstep(.9977, .99805, sun);
                float bars = smoothstep(.24, .34, frac((v.y - _SunDir.y) * 112.)) + step(_SunDir.y - .008, v.y);
                sky = lerp(sky, float3(1., .92, .66), disk * min(1., bars));
                return float4(sky, 1);
            }
            ENDHLSL
        }
    }
}
