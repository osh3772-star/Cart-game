// Tapered strokes need a coloured silhouette on both sunlit roads and dark tunnels.
Shader "KartUnity/Contact"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = 2 * v.texcoord.xy - 1;
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                half f = 1 - dot(i.uv, i.uv);
                half edge = max(.025h, fwidth(f));
                half mask = smoothstep(-edge, edge, f);
                half3 fill = _Color.rgb * lerp(.55h, 1.0h, smoothstep(.02h, .32h, f));
                half glint = smoothstep(.55h, .93h, f);
                return fixed4(lerp(fill, half3(1, 1, 1), .87h * glint), mask * _Color.a);
            }
            ENDCG
        }
    }
}
