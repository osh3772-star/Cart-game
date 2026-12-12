Shader "KartUnity/Enamel"
{
    Properties
    {
        _Sun ("Sky light",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque"}
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct Input {float4 vertex:POSITION;float3 normal:NORMAL;fixed4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Output
            {
                float4 pos:SV_POSITION;
                half4 col:COLOR;
                float2 uv:TEXCOORD0;
                float3 world:TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };
            half4 _Sun;
            Output vert(Input i)
            {
                Output o;
                o.pos=UnityObjectToClipPos(i.vertex);
                o.world=mul(unity_ObjectToWorld,i.vertex).xyz;
                float3 n=UnityObjectToWorldNormal(i.normal);
                half light=saturate(.50+.50*dot(n,normalize(float3(.47,.85,-.44))));
                o.col=half4(i.color.rgb*(.62+.47*light)*_Sun.rgb,i.color.a);
                o.uv=i.uv;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half3 c=i.col.rgb;
                if(i.col.a<.24) c*=1.28+.19*sin(4*_Time.y);
                else if(i.col.a>.31 && i.col.a<.34)
                {
                    float lanes=sin(dot(i.world.xz,float2(4.8,6.9)));
                    float foam=sin(i.world.y*1.4+_Time.y*9.0+lanes*5);
                    c=lerp(c,half3(.86,1,1),saturate(.24+.36*foam+lanes*.22));
                }
                else if(i.col.a<.6)
                {
                    float2 xy=i.world.xz;
                    float pat=sin(3.9*xy.x+xy.y*.75)*cos(2.2*xy.y+.15*sin(xy.x))+.38*sin(xy.x*22-xy.y*14);
                    c*=.97+.04*pat;
                }
                UNITY_APPLY_FOG(i.fogCoord,c);
                return half4(c,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
