// 寫在東西表面的墨：只用圖的透明度，墨色由材質給。白樹上的字用。
Shader "Zhanguo/Ink"
{
    Properties
    {
        _MainTex ("圖", 2D) = "black" {}
        _Color ("墨色", Color) = (.085, .05, .04, .94)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Zhanguo.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Color;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;      // z 是霧
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float3(v.texcoord.xy, ZgFogAt(o.pos));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 圖只縮小到八分之一，離很遠時一點蓋住太多筆畫會閃，就讓字淡掉
                float many = length(fwidth(i.uv.xy) * _MainTex_TexelSize.zw), a = tex2D(_MainTex, i.uv.xy).a * _Color.a * lerp(1, .45, saturate(many / 12 - 1));
                return fixed4(lerp(_Color.rgb, _ZgFog.rgb, i.uv.z), a);
            }
            ENDCG
        }
    }
}
