// Port of shaders/bloom_extract.frag, bloom_blur.frag and bloom.frag, plus the interface overlay and the final
// hand-off to the screen. Used with Graphics.Blit (the source is always _MainTex).
Shader "Hidden/Sundown/Post"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _TightGlow, _WideGlow;
    float2 _Axis;
    float _ToLinear;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }

    float3 tex(sampler2D s, float2 uv) { return tex2Dlod(s, float4(uv, 0, 0)).rgb; }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0: soft threshold
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 t = .5 * _MainTex_TexelSize.xy;
                float3 c = (tex(_MainTex, uv + t) + tex(_MainTex, uv - t) +
                            tex(_MainTex, uv + float2(t.x, -t.y)) + tex(_MainTex, uv + float2(-t.x, t.y))) * .25;
                float peak = max(c.r, max(c.g, c.b));
                float knee = saturate((peak - .70) / .44);
                float extraction = max(peak - .92, 0.) + .13 * knee * knee;
                return float4(c * extraction / max(peak, .001), 1.);
            }
            ENDCG
        }

        // 1: separable 9-tap blur along _Axis (in source texels)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 stepSize = _Axis * _MainTex_TexelSize.xy;
                float3 glow = tex(_MainTex, uv) * .227027;
                glow += (tex(_MainTex, uv + stepSize * 1.384615) + tex(_MainTex, uv - stepSize * 1.384615)) * .316216;
                glow += (tex(_MainTex, uv + stepSize * 3.230769) + tex(_MainTex, uv - stepSize * 3.230769)) * .070270;
                return float4(glow, 1);
            }
            ENDCG
        }

        // 2: edge smoothing, glow, vignette and highlight roll-off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 pix = _MainTex_TexelSize.xy;
                float3 original = tex(_MainTex, uv);
                float3 luma = float3(.299, .587, .114);
                float nw = dot(tex(_MainTex, uv + pix * float2(-1, 1)), luma);
                float ne = dot(tex(_MainTex, uv + pix * float2(1, 1)), luma);
                float sw = dot(tex(_MainTex, uv + pix * float2(-1, -1)), luma);
                float se = dot(tex(_MainTex, uv + pix * float2(1, -1)), luma);
                float mid = dot(original, luma);
                float lo = min(mid, min(min(nw, ne), min(sw, se))), hi = max(mid, max(max(nw, ne), max(sw, se)));
                if (hi - lo > max(.033, hi * .10))
                {
                    float2 dir = float2((sw + se) - (nw + ne), (nw + sw) - (ne + se));
                    float reduce = max((nw + ne + sw + se) * .025, .006);
                    dir = clamp(dir / (min(abs(dir.x), abs(dir.y)) + reduce), float2(-6, -6), float2(6, 6)) * pix;
                    float3 a = .5 * (tex(_MainTex, uv - dir / 6.) + tex(_MainTex, uv + dir / 6.));
                    float3 b = a * .5 + .25 * (tex(_MainTex, uv - dir * .5) + tex(_MainTex, uv + dir * .5));
                    float lb = dot(b, luma);
                    original = (lb < lo || lb > hi) ? a : b;
                }
                float3 glow = tex(_TightGlow, uv) * .62 + tex(_WideGlow, uv) * .70;
                float2 v = (uv - .5) * 1.45;
                float3 combined = (original + glow) * (1. - .085 * dot(v, v));
                // Preserve midtones and roll bright, floating-point highlights into display range.
                float3 over = max(combined - .78, float3(0, 0, 0));
                float3 mapped = min(combined, float3(.78, .78, .78)) + .22 * (1. - exp(-over / .22));
                return float4(mapped, 1.);
            }
            ENDCG
        }

        // 3: interface card over the finished frame (straight alpha, like Panda's M_alpha card)
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float2 _HudScale;
            float4 frag(v2f i) : SV_Target
            {
                float2 uv = (i.uv - .5) / max(_HudScale, 1e-4) + .5;
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) return 0;
                return tex2Dlod(_MainTex, float4(uv, 0, 0));
            }
            ENDCG
        }

        // 4: hand the display-space frame to an sRGB back buffer
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 ToLinear(float3 c) { return c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4); }
            float4 frag(v2f i) : SV_Target
            {
                float3 c = saturate(tex(_MainTex, i.uv));
                if (_ToLinear > .5) c = ToLinear(c);
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
