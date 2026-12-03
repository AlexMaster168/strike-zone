Shader "Hidden/StrikePost"
{
    Properties { _MainTex ("Tex", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold, _BloomInt, _Exposure, _Sat, _Contrast, _Vignette, _CA, _Grain, _TimeX, _Flash;
    float4 _Tint, _Shadows;

    half3 Sample4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb +
                tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }

    half4 fragPre(v2f_img i) : SV_Target
    {
        half3 c = Sample4(i.uv, 1);
        c = min(c, 30);
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold + 0.5, 0, 1);
        soft = soft * soft * 0.5;
        half k = max(soft, br - _Threshold) / max(br, 1e-4);
        return half4(c * k, 1);
    }

    half4 fragDown(v2f_img i) : SV_Target { return half4(Sample4(i.uv, 1), 1); }
    half4 fragUp(v2f_img i) : SV_Target { return half4(Sample4(i.uv, 0.5), 1); }

    half3 ACES(half3 x)
    {
        const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

    half4 fragComp(v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float2 dc = uv - 0.5;
        float2 off = dc * _CA;
        half3 col;
        col.r = tex2D(_MainTex, uv - off).r;
        col.g = tex2D(_MainTex, uv).g;
        col.b = tex2D(_MainTex, uv + off).b;
        col += tex2D(_BloomTex, uv).rgb * _BloomInt;
        col *= _Exposure;
        col = ACES(col);
        // грейдинг: тени и света тонируются разными цветами
        half l = dot(col, half3(0.2126, 0.7152, 0.0722));
        col *= lerp(_Shadows.rgb, _Tint.rgb, saturate(l * 1.6));
        col = lerp(half3(l, l, l), col, _Sat);
        col = saturate((col - 0.18) * _Contrast + 0.18);
        // виньетка
        half v = saturate(1 - dot(dc, dc) * _Vignette);
        col *= v * v;
        col += (hash(uv * 977 + _TimeX) - 0.5) * _Grain;
        col = lerp(col, half3(1, 1, 1), _Flash);
        return half4(col, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment fragPre
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment fragDown
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment fragUp
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment fragComp
               ENDCG }
    }
}
