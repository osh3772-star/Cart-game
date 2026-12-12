Shader "KartUnity/Paper Glow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Interpolator { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half strength:TEXCOORD1; };
            Interpolator vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Interpolator o;
                float3 p=UnityObjectToViewPos(vertex);
                o.strength=saturate((110+p.z)/60)*smoothstep(1,4,-p.z);
                p.xy+=uv*1.85;
                p.z+=.595;
                o.pos=mul(UNITY_MATRIX_P,float4(p,1));
                o.uv=uv;
                return o;
            }
            half4 frag(Interpolator i):SV_Target
            {
                half r=dot(i.uv,i.uv);
                half glow=saturate(exp2(-7*r)-.009)*i.strength;
                return half4(half3(.34,.165,.05)*glow,0);
            }
            ENDCG
        }
    }
}
