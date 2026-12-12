// Drift sparks and boost puffs: additive soft dots tinted per particle (MaterialPropertyBlock _Color).
Shader "KartUnity/Course03 Spark"
{
    Properties { _Color ("Color", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                half r = dot(i.uv, i.uv);
                half core = saturate(1 - r);
                half a = core * core;
                return fixed4(lerp(_Color.rgb, half3(1, 1, 1), core * core * .6), a * _Color.a);
            }
            ENDCG
        }
    }
}
