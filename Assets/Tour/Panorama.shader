Shader "KartUnity/Painted horizon"
{
    Properties
    {
        _MainTex ("Horizon",2D)="white"{}
        _Yaw ("Phase",Float)=0
        _Base ("Horizon height",Float)=.34
        _Scale ("Vertical scale",Float)=1.3
        _Repeat ("Repeats",Float)=2
    }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
            sampler2D _MainTex;
            float _Yaw, _Base, _Scale, _Repeat;
            v2f vert(float4 p:POSITION)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(p);
                o.dir=p.xyz;
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.dir);
                float u=atan2(d.x,d.z)*.159154943*_Repeat+_Yaw;
                float v=clamp(asin(clamp(d.y,-1,1))*_Scale+_Base,.01,.985);
                // Reflect alternate tiles so the two edges meet at every bearing.
                float2 uv=float2(.006+.988*abs(frac(u*.5)*2-1),v);
                half3 color=tex2D(_MainTex,uv).rgb;
                half3 pole=tex2D(_MainTex,float2(.5,.99)).rgb;
                return half4(lerp(color,pole,smoothstep(.48,.86,d.y)),1);
            }
            ENDCG
        }
    }
}
