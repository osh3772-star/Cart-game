Shader "KartUnity/Lantern"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #pragma target 4.0
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR;
                float2 lane:TEXCOORD0; float3 lampA:TEXCOORD1; float3 lampB:TEXCOORD2; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float4 paint:COLOR;
                float3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                nointerpolation float3 lampA:TEXCOORD2;
                nointerpolation float3 lampB:TEXCOORD3;
                float2 lane:TEXCOORD5;
                SHADOW_COORDS(4)
            };
            Output vert(Input v)
            {
                Output o;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.paint=v.color;
                o.lane=v.lane;
                o.lampA=v.lampA;
                o.lampB=v.lampB;
                o.pos=UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(Output i):SV_Target
            {
                float3 n=normalize(i.normal);
                float3 p=i.world;
                float3 da=p-i.lampA, db=p-i.lampB;
                float3 lamp=dot(da,da)<dot(db,db)?i.lampA:i.lampB;
                float3 d=p-lamp;
                float tag=round(i.paint.a*255);
                float3 paint=i.paint.rgb;
                float flicker=.97+.03*sin(_Time.y*3.2+lamp.x*.77);
                float r=length(d*float3(.79,1.1,.79));
                float pool=1-smoothstep(1.1,10.9,r);
                float core=1-smoothstep(1.45,5.6,r);
                float paper=saturate(1-length(fwidth(p))*3);
                float brush=sin(p.x*2.6+p.z*4.4+sin(p.y*4.2))*sin(p.z*2.7+p.y*2.1+sin(p.x))*paper;
                float facet=smoothstep(-.35,-.27,dot(n,float3(.4,.64,-.22)));
                float3 col=paint*lerp(float3(.43,.47,.67),float3(.77,.79,.93),facet);
                if(tag==31)
                {
                    col*=lerp(1,.46,smoothstep(4,14,p.y));
                    col+=.011*brush;
                    float vein=p.y+.27*sin(.7*p.x)+.55*sin(.42*p.z);
                    col*=lerp(.87,1,smoothstep(.9,1.04,vein+3.4));
                    float edge=1-smoothstep(4.85,5.19,r+.1*brush);
                    col+=edge*float3(.131,.071,.012);
                }
                if(tag==215)
                {
                    col=paint*float3(.73,.77,.93)+.012*brush;
                    col+=float3(.14,.065,.01)*pow(pool,2);
                }
                if(tag==215 || tag==31)
                {
                    float3 v=normalize(_WorldSpaceCameraPos-p);
                    float seam=.5+.5*cos(p.x*.64+sin(p.z*.68)+.36*p.y);
                    float tide=pow(saturate(.5+.5*sin(p.z*.88+1.42*seam+_Time.y)),4);
                    float glint=pow(1-saturate(dot(v,n)),3);
                    if(tag==215)
                    {
                        col*=float3(.47,.62,.82);
                        col+=float3(.03,.25,.33)*glint*(.25+.75*tide);
                        col+=float3(.41,.22,.03)*pool*saturate(.6+.5*brush)*glint;
                        col+=float3(.03,.19,.24)*smoothstep(3.1,5.35,abs(i.lane.y))*(.5+.5*tide);
                    }
                    else
                    {
                        col*=float3(.53,.68,.93);
                        col+=float3(.026,.18,.19)*seam*tide;
                    }
                }
                col+=paint*float3(.68,.36,.06)*pool*flicker;
                col+=float3(.29,.16,.03)*core*flicker;
                col*=lerp(float3(.60,.63,.72),1,SHADOW_ATTENUATION(i));
                if(tag==60 || (paint.r>.99 && paint.g>.94 && paint.b<.66))
                    col=paint*1.1+float3(.22,.09,.008)*flicker;
                if(tag==255 && paint.r>.92 && paint.g>.73) col=max(col,paint*.86);
                #ifndef UNITY_COLORSPACE_GAMMA
                col=GammaToLinearSpace(col);
                #endif
                return fixed4(col,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
