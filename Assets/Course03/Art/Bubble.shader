// Soap-bubble shield: clear centre, iridescent rim, a sun highlight. Tint comes from the vertex colour.
Shader "KartUnity/Course03 Bubble"
{
    Properties { _Opacity ("Opacity", Range(0, 1)) = .55 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Opacity;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; fixed4 c : COLOR; };
            v2f vert(appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.n = UnityObjectToWorldNormal(v.normal);
                o.v = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz; o.c = v.color; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(i.v), l = normalize(_WorldSpaceLightPos0.xyz);
                half rim = pow(1 - saturate(dot(n, v)), 2.2);
                half3 film = .5 + .5 * cos(6.2831 * (rim * 1.3 + half3(0, .33, .67)));
                half spec = pow(saturate(dot(n, normalize(l + v))), 120) * 1.6;
                half3 col = lerp(i.c.rgb, film, .45) + spec;
                return fixed4(col, saturate(rim * _Opacity + spec + .06));
            }
            ENDCG
        }
    }
}
