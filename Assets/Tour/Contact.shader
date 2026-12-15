Shader "KartUnity/Tyre contact"
{
    Properties { [HideInInspector] _Hover ("Hover", Float) = 0 }
    SubShader
    {
        // The two gradients use object-space coordinates.
        Tags {"Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True"}
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Offset -1,-1
        Pass
        {
            CGPROGRAM
            #include "UnityCG.cginc"
            #pragma vertex vert
            #pragma fragment frag
            struct data {float4 pos:SV_POSITION; float2 pad:TEXCOORD0;};
            data vert(float4 v:POSITION)
            {
                data o;
                o.pos=UnityObjectToClipPos(v);
                o.pad=v.xz;
                return o;
            }
            half _Hover;
            half4 frag(data i):SV_Target
            {
                float2 xy=i.pad/float2(1.216,1.58);
                if (_Hover>.5)
                    return half4(.13,.083,.205,.36*(1-smoothstep(.0,.99,dot(xy,xy))));
                float shade=1-smoothstep(.13,.99,dot(xy,xy));
                float2 tyre=(abs(i.pad)-float2(.621,.659))/float2(.408,.581);
                float dots=1-smoothstep(.09,.94,dot(tyre,tyre));
                return half4(.18,.115,.194,.34*shade+.202*dots);
            }
            ENDCG
        }
    }
}
