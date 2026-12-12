Shader "KartUnity/Gouache"
{
    Properties
    {
        _Dusk ("Sunset", Float) = 0
        _Starlight ("Starlight", Float) = 0
        _Woodland ("Woodland", Float) = 0
        _Mist ("Ground mist", Float) = 1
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
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            half _Dusk, _Starlight, _Woodland, _Mist;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float4 paint:COLOR;
                float3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };
            Output vert(Input v)
            {
                Output o;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.paint=v.color;
                float tag=v.color.a*255;
                if(abs(tag-144)<1.0)
                    v.vertex.x+=sin(o.world.x*.38+o.world.z*.25+_Time.y*1.45)*.062*saturate(v.vertex.y*.18);
                if(abs(tag-133)<.5)
                    v.vertex.z+=.111*sin(_Time.y*3.8+o.world.x*.84+o.world.y*2);
                if(abs(tag-139)<.5)
                    v.vertex.y+=.12*saturate(sin(_Time.y*4.3+o.world.x*.3+o.world.z*.7));
                if(abs(tag-121)<.5)
                {
                    v.vertex.x+=.84*sin(_Time.y*.99+o.world.z*.21);
                    v.vertex.y+=.35*cos(_Time.y*1.4+o.world.x*.52);
                }
                if(abs(tag-128)<.5)
                    v.vertex.x+=.08*sin(_Time.y*2.3+o.world.y*6.5);
                if(abs(tag-116)<.5)
                    v.vertex.x+=.14*sin(_Time.y*2.4+o.world.x*.38+o.world.z*.41);
                o.pos=UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            float hash(float2 p)
            {
                float3 t=frac(p.xyx*.1031);
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            float wash(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            fixed4 frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal);
                half sun=dot(n,normalize(_WorldSpaceLightPos0.xyz));
                half lit=.53*smoothstep(-.22,-.07,sun)+.47*smoothstep(.42,.54,sun);
                half3 col=i.paint.rgb;
                float tag=round(i.paint.a*255);
                float2 xz=i.world.xz;
                if(tag==186 || tag==215)
                {
                    float clouds=wash(xz*.17)*.66+wash(xz*.56)*.34;
                    float paper=(wash(xz*8.5)-.5)*saturate(1-length(fwidth(xz))*3);
                    if(tag==186)
                        col=lerp(half3(.62,.784,.46),half3(.81,.92,.68),smoothstep(.19,.73,clouds));
                    else col+=(clouds-.5)*.068;
                    col+=paper*.048;
                }
                half shade=SHADOW_ATTENUATION(i);
                if(tag==102)
                {
                    float drift=wash(xz*float2(.83,3.9)+float2(_Time.y*.26,0));
                    col=lerp(half3(.29,.73,.84),col,drift);
                    col+=.11*smoothstep(.8,.91,drift);
                }
                if(tag==77) col-=.085*(1+sin(_Time.y*2.5+xz.x*.65));
                if(tag==60) col+=.14*sin(_Time.y*5+i.world.z*.8);
                if(tag==25)
                    col*=lerp(half3(.87,.923,.98),1,lit);
                else
                {
                    col*=lerp(half3(.71,.768,.87),half3(1.04,1.016,.98),lit);
                    col*=lerp(half3(.735,.789,.897),1,shade);
                    if(tag==255 || tag==144)
                    {
                        half rim=1-saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world)));
                        col=lerp(col,half3(.42,.29,.23),smoothstep(.82,.99,rim)*.23);
                    }
                }
                if(_Dusk>.5 && tag!=25)
                {
                    half3 warm=half3(1.18,.865,.73), cool=half3(.818,.693,.872);
                    col*=lerp(1,lerp(cool,warm,.2+.8*lit*shade),_Dusk);
                    col+=half3(.052,.013,.063);
                    if(tag==91) col=i.paint.rgb*half3(1.32,1.18,.97)+.049;
                }
                if(tag==119)
                {
                    float3 leaf=i.paint.rgb;
                    if(leaf.g>leaf.r)
                    {
                        float dapples=wash(xz*.47+i.world.y*.72)+.47*wash(xz*1.41);
                        col+=half3(.16,.119,.045)*smoothstep(.65,1.22,dapples);
                    }
                    else col*=.92+.22*wash(xz*2.7+i.world.y*.31);
                }
                if(_Starlight>.5)
                {
                    col*=lerp(half3(.83,.78,1.08),half3(1,.92,1.05),lit);
                    if(tag==215)
                    {
                        float t=wash(xz*.069)+.19*wash(xz*.41);
                        half3 ribbon=lerp(half3(.21,.18,.45),half3(.28,.62,.77),t);
                        ribbon+=half3(.13,.037,.11)*sin(.081*xz.x+.11*xz.y);
                        col=lerp(col,ribbon,.82)*lerp(.69,1,shade);
                        col+=.39*smoothstep(.984,.998,wash(xz*5))*saturate(1-length(fwidth(xz))*3);
                    }
                    if(tag==25)
                    {
                        half light=smoothstep(-.5,.72,n.y*.92+sun*.27);
                        col=lerp(half3(.51,.47,.84),i.paint.rgb,light);
                        col+=half3(.13,.04,.08)*saturate(-sun);
                    }
                    if(tag==91) col=i.paint.rgb*1.18+.078;
                    if(tag==84) col=i.paint.rgb*(.88+.22*lit)+.055;
                    if(tag==86) col=i.paint.rgb*(1+.095*sin(_Time.y*2+i.world.z*.4))+.08;
                }
                if(_Woodland>.5)
                {
                    float3 ray=_WorldSpaceCameraPos-i.world;
                    float range=length(ray);
                    float light=wash(xz*.24+float2(.06*_Time.y,0))*.68+.32*wash(xz*.79);
                    float flecks=smoothstep(.58,.74,light);
                    if(tag==215 || tag==186)
                    {
                        col*=lerp(half3(.84,.88,.87),half3(1.17,1.1,1.0),flecks);
                        col+=half3(.09,.066,.028)*smoothstep(.62,.79,wash(xz*1.8));
                    }
                    if(tag==144 || tag==255)
                    {
                        float grove=wash(i.world.xz*.48+i.world.y*.73);
                        col*=.93+.135*smoothstep(.29,.71,grove);
                        col+=half3(.095,.105,.043)*flecks;
                    }
                    if(tag==215)
                    {
                        float tracks=wash(xz*float2(2.7,.91));
                        col+=half3(.115,.084,.049)*smoothstep(.76,.92,tracks);
                    }
                    // Thin diffuse haze on the forest floor, fading out on the crown.
                    float mist=smoothstep(9,70,range)*(1-smoothstep(1,14,i.world.y));
                    col=lerp(col,half3(.76,.914,.88),_Mist*mist*(.21+.25*light));
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                col=GammaToLinearSpace(col);
                #endif
                UNITY_APPLY_FOG(i.fogCoord,col);
                return fixed4(col,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
