// 最後一道調色（Game/Grade.cs）。0 挑出亮的、1 糊開、2 合起來調色。
Shader "Zhanguo/Grade"
{
    Properties { _MainTex ("畫面", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Bloom;
        float4 _MainTex_TexelSize, _Dir;

        float Luma(float3 c) { return dot(c, float3(.299, .587, .114)); }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 o = _MainTex_TexelSize.xy;
                float3 c = (tex2D(_MainTex, i.uv + o).rgb + tex2D(_MainTex, i.uv - o).rgb + tex2D(_MainTex, i.uv + float2(o.x, -o.y)).rgb + tex2D(_MainTex, i.uv + float2(-o.x, o.y)).rgb) / 4;
                return fixed4(c * smoothstep(.55, .95, Luma(c)), 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb * .227;
                c += (tex2D(_MainTex, i.uv + _Dir.xy * 1.385).rgb + tex2D(_MainTex, i.uv - _Dir.xy * 1.385).rgb) * .316;
                c += (tex2D(_MainTex, i.uv + _Dir.xy * 3.231).rgb + tex2D(_MainTex, i.uv - _Dir.xy * 3.231).rgb) * .0705;
                return fixed4(c, 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv, half0 = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) half0.y = 1 - half0.y;
                #endif
                float3 c = tex2D(_MainTex, uv).rgb;
                c += tex2D(_Bloom, half0).rgb * .38 * (1 - c);
                c = lerp(c, c * c * (3 - 2 * c), .32);                                            // 對比
                float l = Luma(c);
                c = lerp(l.xxx, c, 1.07);                                                         // 顏色
                c += lerp(float3(-.008, .000, .022), float3(.020, .008, -.016), smoothstep(.1, .8, l));      // 暗處偏冷，亮處偏暖
                float2 v = i.uv - .5;
                c *= 1 - dot(v, v) * .42;
                return fixed4(saturate(c), 1);
            }
            ENDCG
        }
    }
}
