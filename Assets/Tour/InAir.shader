Shader "KartUnity/Track atmosphere"
{
    Properties { _Course ("Course", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #include "UnityCG.cginc"
            #include "Assets/Tour/TourClock.cginc"
            #pragma vertex vert
            #pragma fragment frag
            float _Course;
            struct app {float4 vertex:POSITION;float4 uv:TEXCOORD0;float4 path:TEXCOORD1;half4 ink:COLOR;};
            struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 ink:COLOR;};
            vary vert(app v)
            {
                vary o;
                float3 p=v.vertex.xyz;
                float time=TourSeconds();
                float seed=v.uv.w;
                float2 q=v.uv.xy;
                float size=v.uv.z;
                float3 path=v.path.xyz;
                float a=1;
                if(_Course==7 || _Course==8)
                {
                    float t=frac(time*(_Course==7?.29:.16)+seed)-v.path.w;
                    a=smoothstep(0,.055,t)*(1-smoothstep(.36,.72,t));
                    if(_Course==7)
                    {
                        p+=path*(1-exp(-4*t));
                        p.y-=12*t*t;
                    }
                    else p+=path*t;
                }
                else if(_Course==3 || _Course==6)
                {
                    float t=frac(time*.205+seed);
                    p+=float3(path.x*(t-.5)+sin(9*t+seed*36),path.y*(1-t),path.z*sin(5*t+seed*30));
                    float spin=time*2.2+seed*49;
                    q.y*=.72;
                    q=mul(float2x2(cos(spin),sin(spin),-sin(spin),cos(spin)),q);
                    q.x*=.71+.28*cos(2*spin);
                    a=.9*sin(t*3.141593);
                }
                else if(_Course==4)
                {
                    float t=frac(time*.61+seed);
                    p+=path*t+float3(.47*sin(t*8+seed),.85*sin(t*3.14),0);
                    size*=1+t;
                    a=.45*sin(3.14*t);
                }
                else
                {
                    float t=frac(time*.21+seed);
                    p+=path*t+float3(sin(time+seed*23),0,.71*sin(2*time+seed));
                    a=sin(3.14*t);
                }
                float3 view=UnityObjectToViewPos(p);
                view.xy+=q*size;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.ink=half4(v.ink.rgb,a*smoothstep(2,6,-view.z));
                o.uv=v.uv.xy;
                return o;
            }
            half4 frag(vary i):SV_Target
            {
                float r=dot(i.uv,i.uv);
                float a=1-smoothstep(.24,1,r);
                if(_Course==3 || _Course==6) a=1-smoothstep(.79,1,r);
                if(_Course==4) a*=a;
                return half4(i.ink.rgb,a*i.ink.a);
            }
            ENDCG
        }
    }
}
