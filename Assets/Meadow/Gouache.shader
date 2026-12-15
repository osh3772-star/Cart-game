Shader "KartUnity/Gouache"
{
    Properties
    {
        _Course ("Course", Float) = 0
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
            #include "Assets/Tour/TourClock.cginc"
            #include "AutoLight.cginc"
            #include "Assets/Tour/Storybook.cginc"
            half _Course, _Dusk, _Starlight, _Woodland, _Mist;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 lane:TEXCOORD0; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float4 paint:COLOR;
                float3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                float2 lane:TEXCOORD4;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };
            Output vert(Input v)
            {
                Output o;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.paint=v.color;
                o.lane=v.lane;
                float tag=v.color.a*255;
                if(abs(tag-144)<1.0)
                    v.vertex.x+=sin(o.world.x*.38+o.world.z*.25+TourSeconds()*1.45)*.062*saturate(v.vertex.y*.18);
                if(abs(tag-133)<.5)
                    v.vertex.z+=.111*sin(TourSeconds()*3.8+o.world.x*.84+o.world.y*2);
                if(abs(tag-139)<.5)
                    v.vertex.y+=.12*saturate(sin(TourSeconds()*4.3+o.world.x*.3+o.world.z*.7));
                if(abs(tag-121)<.5)
                {
                    v.vertex.x+=.84*sin(TourSeconds()*.99+o.world.z*.21);
                    v.vertex.y+=.35*cos(TourSeconds()*1.4+o.world.x*.52);
                }
                if(abs(tag-128)<.5)
                    v.vertex.x+=.08*sin(TourSeconds()*2.3+o.world.y*6.5);
                if(abs(tag-116)<.5)
                    v.vertex.x+=.14*sin(TourSeconds()*2.4+o.world.x*.38+o.world.z*.41);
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
                    float drift=wash(xz*float2(.83,3.9)+float2(TourSeconds()*.26,0));
                    col=lerp(half3(.29,.73,.84),col,drift);
                    float fresnel=1-saturate(dot(n,normalize(_WorldSpaceCameraPos-i.world)));
                    float shimmer=pow(saturate(.5+.5*sin(xz.y*7+drift*9+TourSeconds()*1.34)),14);
                    col=lerp(col,half3(.12,.71,.82),.43);
                    col+=half3(.15,.16,.21)*fresnel+.28*shimmer*smoothstep(.44,.86,drift);
                }
                if(tag==77) col-=.085*(1+sin(TourSeconds()*2.5+xz.x*.65));
                if(tag==60) col+=.14*sin(TourSeconds()*5+i.world.z*.8);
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
                if(tag==208 || tag==209) col=OrchardPaint(i.world,n,i.paint.rgb,shade,tag==208);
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
                        float t=wash(xz*.069)+.42*wash(xz*.41);
                        half3 ribbon=lerp(half3(.17,.15,.41),half3(.34,.68,.83),t);
                        ribbon+=half3(.16,.045,.135)*sin(.081*xz.x+.11*xz.y);
                        col=lerp(col,ribbon,.82)*lerp(.69,1,shade);
                        col+=(wash(xz*8.5)-.5)*.07*saturate(1-length(fwidth(xz))*3);
                        col+=.39*smoothstep(.984,.998,wash(xz*5))*saturate(1-length(fwidth(xz))*3);
                    }
                    if(tag==25)
                    {
                        float puff=wash(xz*.21)*.62+wash(xz*.83)*.38;
                        half light=smoothstep(-.5,.72,n.y*.92+sun*.27);
                        col=lerp(half3(.51,.47,.84),i.paint.rgb,light);
                        col*=.87+.26*puff;
                        col+=half3(.05,.045,.075)*(puff-.5);
                        col+=half3(.13,.04,.08)*saturate(-sun);
                    }
                    if(tag==91) col=i.paint.rgb*1.18+.078;
                    if(tag==84) col=i.paint.rgb*(.88+.22*lit)+.055;
                    if(tag==86) col=i.paint.rgb*(1+.095*sin(TourSeconds()*2+i.world.z*.4))+.08;
                }
                if(_Woodland>.5)
                {
                    float3 ray=_WorldSpaceCameraPos-i.world;
                    float range=length(ray);
                    float light=wash(xz*.24+float2(.06*TourSeconds(),0))*.68+.32*wash(xz*.79);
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
                        float tunnel=smoothstep(384,396,i.lane.x)*(1-smoothstep(435,448,i.lane.x));
                        float fruit=pow(.5+.5*cos(i.lane.x*1.33),3);
                        col=lerp(col,col*half3(.37,.56,.71)+half3(.01,.108,.105)*fruit,tunnel);
                        float tracks=wash(xz*float2(2.7,.91));
                        col+=half3(.115,.084,.049)*smoothstep(.76,.92,tracks);
                    }
                    // Thin diffuse haze on the forest floor, fading out on the crown.
                    float mist=smoothstep(9,70,range)*(1-smoothstep(1,14,i.world.y));
                    col=lerp(col,half3(.76,.914,.88),_Mist*mist*(.21+.25*light));
                }
                // Distance along, and signed offset across the actual driving ribbon.
                if(tag==215)
                {
                    float2 lane=i.lane;
                    float dist=distance(i.world,_WorldSpaceCameraPos);
                    float nearDetail=1-smoothstep(14,56,dist);
                    float grit=(wash(xz*17)-.5)*saturate(1-length(fwidth(xz))*4);
                    float edge=smoothstep(3.35,5.55,abs(lane.y));
                    float viewBlue=pow(1-saturate(dot(normalize(_WorldSpaceCameraPos-i.world),n)),4);
                    float dry=wash(lane*float2(.19,1.96));
                    float bands=sin((abs(lane.y)+wash(lane.xx*.045)*1.3)*4.18);
                    float rubber=smoothstep(.73,.98,bands)*(.53+.47*dry);
                    col*=1.04-.23*edge-.083*rubber;
                    col+=(grit*.056+(dry-.5)*.042)*nearDetail;
                    col+=half3(.067,.114,.183)*viewBlue*shade;
                    if(_Course==11)
                    {
                        // Planks, pins and grain follow the curved pier in station space.
                        float pier=smoothstep(409,411,lane.x)*(1-smoothstep(509,511,lane.x));
                        float board=lane.x*1.33;
                        float variation=frac(23.095*frac(floor(board)*.37923));
                        float seam=min(frac(board),1-frac(board));
                        float aa=max(fwidth(board),.0001);
                        float join=1-smoothstep(.011,.025+aa*.31,seam);
                        float wood=wash(lane*float2(7.2,.26)+variation*5);
                        float pin=1-smoothstep(.035,.086,length(float2(frac(board)-.5,abs(lane.y)-4.87)));
                        half3 plank=lerp(half3(.67,.32,.17),half3(.95,.65,.39),variation*.52+wood*.5);
                        plank*=1-(.27*join+.59*pin)*nearDetail;
                        plank+=.049*smoothstep(.025,.066,seam);
                        col=lerp(col,plank*(.67+.36*shade)+.12*viewBlue,pier);
                    }
                    if(_Course==2 || _Course==4 || _Course==11)
                    {
                        float sub=smoothstep(.1,2.9,-i.world.y);
                        float a=sin(lane.x*2.46+TourSeconds()+sin(lane.y*2.8));
                        float b=cos(lane.y*2.68+cos(lane.x*2.24-.8*TourSeconds()));
                        float wav=smoothstep(1.37,1.82,abs(a+b));
                        half3 current=half3(.027,.098,.135)+half3(.14,.19,.19)*wav*(.37+.63*nearDetail);
                        col+=sub*current;
                        if(_Course==2) col+=half3(.012,.13,.21)*viewBlue*(.45+dry);
                    }
                    if(_Course==7)
                    {
                        // Lantern light pools on the tarmac under the strings that
                        // actually cross the road (start gantry plus stations
                        // 42/166/330/450 of the 476.65 m lap) and along the
                        // deck-edge lantern rows, instead of a uniform bulb
                        // carpet. Streaks stretched along the station axis break
                        // the pool up; the fresnel term keeps the sheen view-led.
                        float wrap=min(lane.x,476.65-lane.x);
                        float dc=min(min(wrap,abs(lane.x-42.)),min(abs(lane.x-166.),min(abs(lane.x-330.),abs(lane.x-450.))));
                        float crossPool=exp(-dc*dc*.045);
                        float deckN=smoothstep(50.,58.,lane.x)*(1.-smoothstep(136.,145.,lane.x));
                        float deckS=smoothstep(355.,363.,lane.x)*(1.-smoothstep(441.,450.,lane.x));
                        float lampN=pow(.5+.5*cos((lane.x-97.8)*.69813),3.);
                        float lampS=pow(.5+.5*cos((lane.x-402.7)*.69813),3.);
                        float deckEdge=smoothstep(1.2,6.1,abs(lane.y));
                        float deckPool=deckEdge*max(lampN*deckN,lampS*deckS);
                        float flicker=.94+.06*sin(TourSeconds()*3.2+lane.x*.7);
                        float pool=clamp(crossPool+deckPool,0.,1.)*flicker;
                        float streak=.55+.45*wash(lane*float2(.32,2.3));
                        half3 honey=half3(1.,.543,.184);
                        float bulb=pow(.5+.5*cos(lane.y*1.88),4);
                        float seq=.5+.5*cos(lane.x*.43+TourSeconds()*1.4);
                        col*=half3(.78,.81,.89);
                        col+=honey*pool*(.30+.34*streak)*(.45+.55*dry);
                        col+=honey*pool*viewBlue*.38*streak;
                        col+=lerp(half3(.58,.12,.055),half3(.64,.30,.075),seq)*bulb*(.10+.90*pool)*(.30+.72*viewBlue)*(.58+dry)*.8;
                        col+=half3(.051,.017,.133)*dry;
                    }
                    if(_Course==8)
                    {
                        float streak=smoothstep(.67,.99,.5+.5*sin(lane.x*.26-TourSeconds()*3.8+lane.y));
                        float ribbon=saturate(1-abs(abs(lane.y)-4.62)*11);
                        col+=half3(.12,.53,.81)*nearDetail*ribbon*(.34+.66*streak);
                        col+=half3(.04,.15,.21)*edge*streak;
                    }
                    if(_Course==9)
                    {
                        float high=smoothstep(103,112,lane.x)*(1-smoothstep(168,179,lane.x))*smoothstep(-.24,.24,lane.y);
                        float plank=lane.x*1.36;
                        float slash=smoothstep(.39,.5,abs(frac(plank)-.5));
                        float grain=wash(lane*float2(8,.14));
                        float plankLight=.84+.14*frac(floor(plank)*.754)+.13*grain-.23*slash*nearDetail;
                        col=lerp(col,half3(.82,.533,.32)*plankLight*(.62+.37*shade),high);
                        float indoors=smoothstep(179,185,lane.x)*(1-smoothstep(216,222,lane.x));
                        float beams=pow(saturate(.5+.5*sin((lane.x-lane.y*.33)*.71)),5);
                        col*=lerp(1,half3(.56,.48,.57)+half3(.62,.39,.19)*beams,indoors);
                    }
                    if(_Course==10)
                    {
                        float trunk=smoothstep(383,394,lane.x)*(1-smoothstep(433,444,lane.x));
                        float fan=.5+.5*sin(lane.x*1.33+lane.y*.25);
                        float glass=smoothstep(.52,.77,wash(lane*float2(.34,1.55)));
                        half3 shadeLight=lerp(half3(.04,.20,.274),half3(.362,.149,.102),smoothstep(420,432,lane.x));
                        col+=trunk*shadeLight*fan*(.1+.42*edge+.26*glass);
                    }
                    if(_Course==9 || _Course==10)
                    {
                        float groove=wash(lane*float2(.12,3.7));
                        col+=half3(.104,.066,.026)*smoothstep(.39,.81,groove);
                        col*=1-.14*smoothstep(.65,.98,groove)*nearDetail;
                    }
                }
                if(_Course==1 || _Course==2 || _Course==4 || _Course==6 || _Course==9)
                {
                    float sunPatch=wash(xz*.054+TourSeconds()*float2(.016,.011))+.19*wash(xz*.14);
                    float cover=1-smoothstep(.27,.66,sunPatch);
                    col*=lerp(half3(1.04,1.019,1),half3(.715,.814,.957),cover);
                    if(tag==186)
                    {
                        half3 moss=MeadowPaint(xz,shade,distance(i.world,_WorldSpaceCameraPos),0);
                        col=lerp(col,moss*lerp(half3(1,.994,.957),half3(.88,.94,1),cover),_Course==9?.39:.92);
                    }
                    if(_Course==9)
                        col=col*half3(1.03,.944,.934)+half3(.075,.033,.006)*smoothstep(.23,.72,sunPatch);
                }
                if(tag==216)
                {
                    float2 stone=i.world.xz+float2(.24,.47)*i.world.y;
                    float stratum=wash(stone*float2(.91,.347));
                    float crack=i.world.y*.72+stratum+.073*wash(stone*3.47);
                    float shelf=wash(stone*1.22+crack*2.36);
                    float ripple=sin(stone.x*2.41+TourSeconds()*.61+3.82*shelf)+cos(stone.y*3.14+stratum*3.41);
                    col*=.68+.41*stratum+.39*shelf;
                    col+=half3(.198,.232,.169)*smoothstep(1.41,1.84,ripple);
                    col+=half3(.086,.131,.072)*smoothstep(.783,.91,shelf);
                }
                if(tag==144 || tag==255 || tag==119)
                {
                    float3 foliage=i.paint.rgb;
                    if(foliage.g>foliage.b && (foliage.g>foliage.r || tag==144))
                    {
                        float tufts=.54*wash(xz*1.13+i.world.y)+.46*wash(xz*2.31+i.world.y*1.51);
                        col*=.89+.18*tufts;
                        col+=half3(.19,.134,.012)*smoothstep(.5,.76,tufts)*saturate(n.y);
                    }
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
