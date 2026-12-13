Shader "KartUnity/Lantern"
{
    Properties
    {
        _BounceField ("Lamp and quartz", 3D) = "black" {}
        _FieldOrigin ("Origin",Vector)=(0,0,0,0)
        _FieldExtent ("Extent",Vector)=(1,1,1,0)
    }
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
            #include "Assets/Tour/Storybook.cginc"
            #include "Assets/Tour/TourClock.cginc"
            #pragma target 4.0
            sampler3D _BounceField;
            float3 _FieldOrigin, _FieldExtent;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR;
                float2 lane:TEXCOORD0; float3 lampA:TEXCOORD1; float3 lampB:TEXCOORD2; float4 ore:TEXCOORD3; float4 nextOre:TEXCOORD4; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float4 paint:COLOR;
                float3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                nointerpolation float3 lampA:TEXCOORD2;
                nointerpolation float3 lampB:TEXCOORD3;
                float2 lane:TEXCOORD5;
                nointerpolation float4 ore:TEXCOORD6;
                nointerpolation float4 nextOre:TEXCOORD7;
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
                o.ore=v.ore;
                o.nextOre=v.nextOre;
                o.pos=UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            // A brushed, damp stone reflection. The lobe is broad along the line
            // of sight, broken by tiny pits, and remains fixed to the road.
            float Gleam(float3 delta, float3 n, float3 v, float rough)
            {
                float3 h=normalize(normalize(delta)+v);
                float groove=dot(h,cross(n,v));
                float error=1-saturate(dot(h,n))+groove*groove*3.1;
                return exp2(-error*lerp(18,52,rough));
            }

            float3 Deposit(float4 source)
            {
                return lerp(float3(.15,.88,.81),float3(.78,.39,.91),source.w);
            }

            float Reflection(float3 d,float3 n,float3 v,float rough)
            {
                float light=1-smoothstep(4.5,11.65,length(d));
                return Gleam(d,n,v,rough)*light;
            }

            fixed4 frag(Output i):SV_Target
            {
                float3 n=normalize(i.normal);
                float3 p=i.world;
                float3 da=p-i.lampA, db=p-i.lampB;
                half4 light=tex3D(_BounceField,(p-_FieldOrigin)/_FieldExtent);
                float3 ore=i.ore.xyz-p;
                float3 v=normalize(_WorldSpaceCameraPos-p);
                float tag=round(i.paint.a*255);
                float3 paint=i.paint.rgb;
                float flicker=.976+.024*sin(TourSeconds()*3.2+p.x*.23);
                float pool=light.r;
                float core=light.g;
                float3 cyan=Deposit(i.ore);
                float3 next=i.nextOre.xyz-p;
                float3 spill=light.b*float3(.15,.84,.81)+light.a*float3(.78,.39,.91);
                float3 honey=float3(1,.543,.184)*flicker;
                float shadow=SHADOW_ATTENUATION(i);
                float fade=1-smoothstep(10,44,distance(_WorldSpaceCameraPos,p));
                float2 uv=p.xz+p.y*float2(.87,.64);
                float wash=Dab(uv*.45);
                float facet=smoothstep(-.55,.77,dot(n,float3(.55,.75,-.37)));
                float3 col=paint*lerp(float3(.47,.48,.62),float3(.91,.86,.89),facet);
                if(tag==31 || tag==32)
                {
                    // Bands curl around the walls and soften at their bases.
                    float fine=Dab(uv*2.61);
                    float vein=p.y*.36+.097*p.x-.066*p.z+.32*wash+.054*fine;
                    float shelf=Dab(float2(vein*2.32,uv.x*.234));
                    float seam=1-smoothstep(.012,.088+fwidth(vein),abs(frac(vein)-.46));
                    float ink=saturate(.22*facet+.47*wash+.43*shelf);
                    col=lerp(float3(.092,.081,.167),float3(.331,.346,.447),ink);
                    col*=.84+.34*dot(paint,float3(.28,.60,.12));
                    col+=(fine-.5)*.047*fade-.029*seam;
                    col*=lerp(1,.41,smoothstep(3,14,p.y));
                    if(tag==32) col*=float3(.83,.89,.94)*(.64+.53*wash);
                    float top=pow(saturate(1-abs(dot(n,v))),3);
                    col+=spill*(.24+.21*wash+.18*top);
                    col+=honey*(.25+.16*wash)*pool;
                }
                if(tag==215)
                {
                    // Keep the driving line lighter than the surrounding violet slate.
                    float2 lane=i.lane;
                    float side=abs(lane.y);
                    float brush=Dab(lane*float2(.16,1.84));
                    float stipple=(Dab(p.xz*17)-.5)*saturate(1-length(fwidth(p.xz))*3);
                    float rough=.21*wash+.47*Dab(lane*float2(2.6,.93))+.32*brush;
                    float shoulder=smoothstep(3.91,5.38,side);
                    float wear=smoothstep(.62,.89,.5+.5*sin(side*3.31+brush*.72));
                    col=lerp(float3(.249,.229,.318),float3(.361,.363,.463),rough);
                    col+=stipple*.081+(wash-.5)*.043;
                    col*=1-.12*shoulder-.075*wear*brush;
                    float fresnel=pow(1-saturate(dot(n,v)),3);
                    float wet=.42+.58*smoothstep(.25,.69,rough);
                    float bright=Reflection(-da,n,v,rough)+Reflection(-db,n,v,rough);
                    float3 blue=cyan*Reflection(ore,n,v,rough)+Deposit(i.nextOre)*Reflection(next,n,v,rough);
                    col+=honey*(bright*.72*wet+pool*.169);
                    col+=blue*.87*wet+spill*.31+float3(.028,.053,.075)*fresnel;
                    float studs=pow(saturate(.5+.5*cos(lane.x*2.41)),4);
                    col+=honey*shoulder*(.033+.16*studs)*wet;
                    col*=lerp(float3(.846,.833,.871),1,shadow);
                }
                else
                {
                    col+=paint*(honey*pool*.67+spill*.45);
                    col+=honey*.324*core;
                    col*=lerp(float3(.72,.71,.81),1,shadow);
                }
                if(tag==60 || (paint.r>.99 && paint.g>.94 && paint.b<.66))
                    col=paint*1.06+float3(.18,.058,.006)*flicker;
                if(tag==255 && paint.r>.92 && paint.g>.73) col=max(col,paint*.82);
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
