Shader "KartUnity/Gouache"
{
    Properties { _Dusk ("Festival sunset", Float) = 0 }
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
            half _Dusk;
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
                    col*=lerp(cool,warm,.2+.8*lit*shade);
                    col+=half3(.052,.013,.063);
                    if(tag==91) col=i.paint.rgb*half3(1.32,1.18,.97)+.049;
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
