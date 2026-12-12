Shader "Kart/SkyTide/Surface"
{
    Properties { _Pool("Water",Float)=1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Pool;
            struct Data { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            Data vert(appdata_base v)
            {
                Data o;
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            half4 frag(Data i):SV_Target
            {
                float t=_Time.y;
                if(_Pool<.5)
                {
                    float x=abs(frac(i.uv.x/3.82+.5)-.5);
                    float arrow=frac(3*i.uv.y+x*1.35-.65*t);
                    half3 c=lerp(half3(.05,.36,.96),half3(.18,.96,.91),i.uv.y);
                    c=lerp(c,half3(.99,1,.93),1-smoothstep(.27,.3,arrow));
                    if(abs(i.uv.x)>5.46 || i.uv.y>.945) c=half3(1,.77,.22);
                    return half4(c,1);
                }
                float2 a=i.world.xz+i.world.y*float2(.7,.8)+float2(.34,-.13)*t;
                float h=sin(2.2*a.x+.67*sin(a.y*2.3))+cos(2.8*a.y+.83*sin(1.7*a.x+t));
                float wave=smoothstep(1.63,1.93,h);
                float foam=1-smoothstep(.005,.029,min(i.uv.y,1-i.uv.y)+.005*h);
                float k=max(foam,wave);
                float edge=smoothstep(6,11.4,abs(i.uv.x));
                half3 base=lerp(half3(.09,.66,.89),half3(.05,.4,.66),edge);
                return half4(lerp(base,half3(.85,1,1),k),.48+.24*edge+.26*k);
            }
            ENDCG
        }
    }
}
