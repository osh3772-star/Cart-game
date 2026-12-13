Shader "KartUnity/Enamel"
{
    Properties
    {
        _Sun ("Sky light",Color)=(1,1,1,1)
        _Pickup ("Fade past the camera", Float)=0
    }
    SubShader
    {
        Tags {"RenderType"="Opaque"}
        Cull Off
        Pass
        {
            Tags {"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Assets/Tour/Storybook.cginc"
            #include "Assets/Tour/TourClock.cginc"
            struct Input {float4 vertex:POSITION;float3 normal:NORMAL;fixed4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Output
            {
                float4 pos:SV_POSITION;
                half4 col:COLOR;
                float2 uv:TEXCOORD0;
                float3 world:TEXCOORD1;
                UNITY_FOG_COORDS(2)
                SHADOW_COORDS(3)
                half3 normal:TEXCOORD4;
                half3 dye:TEXCOORD5;
            };
            half4 _Sun;
            half _Pickup;
            Output vert(Input v)
            {
                Input i=v;
                Output o;
                float material=i.color.a*255;
                if(_Pickup>.5 && _Pickup<1.5)
                {
                    // Air rings keep the same radius as the flight test.
                    // Contract the token around its own anchor as it enters the
                    // nose of the kart. The camera-dependent dissolve is per view.
                    float near=1-smoothstep(6.3,10.5,-UnityObjectToViewPos(float3(0,0,0)).z);
                    i.vertex.xyz*=1-.52*near;
                    i.vertex.y+=.52*near;
                }
                if(material>=149.5 && material<=160.5)
                {
                    float span=(material-150)*.10;
                    float beat=TourSeconds()*4.37+unity_ObjectToWorld[0].w*.43;
                    i.vertex.y+=span*.617*sin(beat-span*.97);
                    i.vertex.x*=1-span*.086*abs(cos(beat));
                }
                if(abs(material-161)<.45)
                {
                    float z=i.vertex.z;
                    i.vertex.x+=.146*z*sin(3.4*TourSeconds()+z*1.64);
                    i.vertex.y+=.096*z*cos(2.56*TourSeconds()+z*2.2);
                }
                if(material>163.5 && material<177)
                {
                    float sway=(material-164)/12;
                    i.vertex.x+=sway*.146*sin(i.vertex.z*.73+TourSeconds()*1.84+i.vertex.y);
                    i.vertex.z+=sway*.067*cos(i.vertex.x*.37+TourSeconds()*1.4);
                }
                o.pos=UnityObjectToClipPos(i.vertex);
                o.world=mul(unity_ObjectToWorld,i.vertex).xyz;
                float3 n=UnityObjectToWorldNormal(i.normal);
                half light=saturate(.50+.50*dot(n,normalize(float3(.47,.85,-.44))));
                o.col=half4(i.color.rgb*(.62+.47*light)*_Sun.rgb,i.color.a);
                o.normal=n;
                o.dye=i.color.rgb;
                o.uv=i.uv;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                if(_Pickup>.5)
                {
                    // Use per-camera depth so passing through a seal in split screen
                    // never hides it from another player approaching the same gate.
                    float dist=dot(i.world-_WorldSpaceCameraPos,-UNITY_MATRIX_V[2].xyz);
                    float dither=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.00584))));
                    float fadeStart=_Pickup>1.5 ? 1.47 : 5.95;
                    clip(dist-fadeStart-dither*1.81);
                }
                half3 c=i.col.rgb;
                if(i.col.a>.72 && i.col.a<.77)
                {
                    float t=TourSeconds();
                    float level=round(i.col.a*255)-185;
                    float beat=5.92+3.75*sin(t*6.54+i.world.x*2.6+i.world.z*1.34)+1.24*sin(t*15);
                    c=lerp(c*.26,c*1.42,smoothstep(level-.051,level+.091,beat));
                }
                else if(i.col.a<.24) c*=1.28+.19*sin(4*TourSeconds());
                else if(i.col.a>.31 && i.col.a<.34)
                {
                    float lanes=sin(dot(i.world.xz,float2(4.8,6.9)));
                    float foam=sin(i.world.y*1.4+TourSeconds()*9.0+lanes*5);
                    c=lerp(c,half3(.86,1,1),saturate(.24+.36*foam+lanes*.22));
                }
                else if(i.col.a<.6)
                {
                    float2 xy=i.world.xz;
                    float pat=sin(3.9*xy.x+xy.y*.75)*cos(2.2*xy.y+.15*sin(xy.x))+.38*sin(xy.x*22-xy.y*14);
                    c*=.97+.04*pat;
                }
                float tag=round(i.col.a*255);
                half cast=SHADOW_ATTENUATION(i);
                if(tag==212)
                {
                    half3 n=normalize(i.normal);
                    half3 v=normalize(_WorldSpaceCameraPos-i.world);
                    half rim=pow(1-saturate(abs(dot(v,n))),3);
                    float2 uv=i.world.xz+float2(.49,.67)*i.world.y;
                    float fleck=Dab(uv*2.64);
                    float vein=sin(i.world.y*15+uv.x*2.84+uv.y*3.7+fleck*2);
                    half sheen=smoothstep(.71,.96,vein)*(.42+.58*fleck);
                    c=i.dye*(.91+.16*fleck)+half3(.136,.119,.104)*(rim+.63*sheen);
                    c+=i.dye*.11*smoothstep(.43,.87,i.dye.g+i.dye.r*.42);
                }
                else if(tag==216)
                {
                    float2 bed=i.world.xz+i.world.y*float2(.71,.62);
                    float light=Dab(bed*.893)+.36*Dab(bed*3.7);
                    float other=sin(bed.x*2.37+light*7.1+TourSeconds()*.83)+cos(bed.y*2.44+light*3.88);
                    c*=.782+.318*light;
                    c+=half3(.234,.272,.165)*smoothstep(1.56,1.87,other);
                    c+=half3(.21,.19,.072)*smoothstep(.85,1.13,light)*saturate(i.normal.y);
                }
                else if(tag==215)
                {
                    float2 uv=i.world.xz;
                    float dribble=Dab(uv*float2(1.7,3.1)+TourSeconds()*float2(.57,.31));
                    float sparkle=Dab(uv*float2(.41,4.1)+dribble*.81+TourSeconds()*.42);
                    c=lerp(i.dye*half3(.6,.76,.94),i.dye*1.22,dribble);
                    c+=half3(.43,.39,.25)*smoothstep(.66,.83,sparkle);
                }
                else if(tag==214)
                {
                    float2 bark=float2(i.world.x*.84+i.world.z,i.world.y);
                    float twist=Dab(bark*.49);
                    float grain=Dab(bark*float2(3.9,.68)+twist*2.1);
                    float ribbon=grain*.55+twist*.45;
                    float sky=smoothstep(-.88,.71,normalize(i.normal).y);
                    float vein=smoothstep(.44,.68,ribbon);
                    c=lerp(half3(.099,.047,.171),half3(.35,.155,.213),.19*sky+.78*ribbon);
                    c+=half3(.017,.12,.126)*(1-sky)*vein;
                    c+=half3(.044,.046,.088)*smoothstep(.69,.76,ribbon);
                }
                else if(tag==213)
                {
                    float2 pos=float2(i.world.x+i.world.z,i.world.y);
                    half grain=Dab(pos*float2(1.06,19)+Dab(pos*1.2)*1.33);
                    c=c*(.84+.34*grain)+half3(.105,.043,.019)*smoothstep(.47,.74,grain);
                }
                else if(tag==208 || tag==209)
                    c=OrchardPaint(i.world,normalize(i.normal),i.dye,cast,tag==208);
                else if(tag==210 || tag==211) c=InlayPaint(i.world,c,tag,cast);
                else if(tag>=144 && _Pickup<.5) c*=lerp(half3(.799,.824,.912),half3(1,1,1),cast);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return half4(c,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
