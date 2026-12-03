// Port of shaders/performance.vert + performance.frag: the key/fill/rim studio light of the Door 28 performance.
// Like the county surfaces it works in display (gamma) space and writes raw into the float scene target.
Shader "Sundown/Performance"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWorld : TEXCOORD0;
                float3 normalWorld : TEXCOORD1;
                float3 positionLocal : TEXCOORD2;
                nointerpolation float4 pigment : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionLocal = v.positionOS.xyz;
                o.positionWorld = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWorld = TransformObjectToWorldNormal(v.normalOS, false);
                o.pigment = v.color;
                o.positionCS = TransformWorldToHClip(o.positionWorld);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWorld);
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWorld);
                float3 key = normalize(float3(-.67, .64, -.46));
                float diffuse = max(0., dot(n, key));
                float fill = max(0., dot(n, normalize(float3(.70, .18, .68))));
                float rim = pow(1. - max(dot(n, v), 0.), 3.);
                int material = (int)(i.pigment.a * 255. + .5);
                float3 base = i.pigment.rgb;
                float3 rgb = base * (float3(.73, .72, .73) + float3(.33, .28, .22) * diffuse + float3(.10, .12, .14) * fill);
                float gloss = pow(max(0., dot(n, normalize(v + key))), material == 14 ? 38. : 23.);
                if (material == 10) rgb += float3(.039, .024, .012) * gloss + .017 * rim * base;
                if (material == 7 || material == 14) rgb += float3(.43, .46, .37) * gloss + float3(.07, .12, .10) * rim;
                if (material == 11 && base.b > base.r * 1.20)
                {
                    float weave = sin(i.positionLocal.y * 670.) * sin((i.positionLocal.x + i.positionLocal.z) * 704.);
                    float footprint = max(fwidth(i.positionLocal.y), fwidth(i.positionLocal.x + i.positionLocal.z));
                    rgb *= 1. + weave * .022 * (1. - smoothstep(.001, .006, footprint));
                }
                rgb += float3(.027, .021, .014) * rim * (.34 + fill);
                return float4(rgb, 1.);
            }
            ENDHLSL
        }

        // The cast keeps throwing its shadow on the landing, as the original shadow camera rendered every node.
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
