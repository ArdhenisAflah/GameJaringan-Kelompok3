Shader "EdenFarm/UI/BackdropGaussianBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.92, 0.94, 0.98, 1)
        _BlurSize ("Blur Size", Range(0, 12)) = 4.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _BlurSize;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float2 step = _MainTex_TexelSize.xy * _BlurSize;

                // 13-tap smooth radial/gaussian-weighted kernel
                fixed4 col = tex2D(_MainTex, uv) * 0.18;

                col += tex2D(_MainTex, uv + float2( step.x,  0.0)) * 0.10;
                col += tex2D(_MainTex, uv + float2(-step.x,  0.0)) * 0.10;
                col += tex2D(_MainTex, uv + float2( 0.0,  step.y)) * 0.10;
                col += tex2D(_MainTex, uv + float2( 0.0, -step.y)) * 0.10;

                col += tex2D(_MainTex, uv + float2( step.x,  step.y) * 0.75) * 0.07;
                col += tex2D(_MainTex, uv + float2(-step.x,  step.y) * 0.75) * 0.07;
                col += tex2D(_MainTex, uv + float2( step.x, -step.y) * 0.75) * 0.07;
                col += tex2D(_MainTex, uv + float2(-step.x, -step.y) * 0.75) * 0.07;

                col += tex2D(_MainTex, uv + float2( step.x * 1.8,  0.0)) * 0.035;
                col += tex2D(_MainTex, uv + float2(-step.x * 1.8,  0.0)) * 0.035;
                col += tex2D(_MainTex, uv + float2( 0.0,  step.y * 1.8)) * 0.035;
                col += tex2D(_MainTex, uv + float2( 0.0, -step.y * 1.8)) * 0.035;

                col.rgb *= IN.color.rgb;
                col.a = IN.color.a;
                return col;
            }
            ENDCG
        }
    }
}
