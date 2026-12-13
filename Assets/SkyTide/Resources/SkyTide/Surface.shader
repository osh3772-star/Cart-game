Shader "Kart/SkyTide/Surface"
{
    Properties
    {
        _Pool("Water",Float)=1
        _Route("Course",Float)=0
        _WriteDepth("Opaque deck",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite [_WriteDepth] Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/Tour/TourClock.cginc"
            float _Pool, _Route;
            struct Data { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            Data vert(appdata_base v)
            {
                Data o;
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            half3 Runway(float2 uv,float t)
            {
                // Ivory wing, enamel outline, a travelling highlight and a brass
                // threshold are common cues. The inlay changes with the course.
                float v=uv.y;
                half3 navy=half3(.106,.186,.322);
                half3 brass=half3(.986,.66,.162);
                half3 ivory=half3(1,.963,.783);
                if(v<0) return lerp(navy,brass,.83*smoothstep(.29,.32,-v));
                float edge=abs(uv.x)/5.84;
                float split=_Route==6 || _Route==9;
                half3 base=_Route==6?half3(.137,.693,.665):_Route==8?half3(.356,.374,.893):
                           _Route==9?half3(.157,.537,.733):half3(.034,.651,.766);
                half3 bright=_Route==6?half3(.52,.938,.764):_Route==8?half3(.286,.955,1):
                             _Route==9?half3(.568,.927,1):half3(.386,.939,.885);
                float2 cell=float2(uv.x*(split>.5?.61:1),v*8);
                float seam=abs(frac(cell.y*1.43)-.5);
                float2 aa=max(float2(.001,.001),fwidth(cell));
                float trim=1-smoothstep(.012,.02+.79*aa.y,seam);
                float3 c=lerp(base*.81,base*1.23,v);
                c*=.96+.047*sin(floor(cell.y*1.43)*43.49)-.17*trim;
                float ribs=abs(frac(cell.x*1.23)-.5);
                c+=.032*(1-smoothstep(.04,.055+aa.x,ribs));
                float sheen=smoothstep(.69,1,.5+.5*cos(v*8.86-t*3.71));
                c+=sheen*.121;
                // One broad chevron per step. Motion travels toward the horizon,
                // while the fixed bevel keeps the cue readable at every phase.
                float phase=frac(v*3+.52*edge+.097);
                float band=abs(phase-.66);
                float feather=min(.143,fwidth(phase)*.68+.009);
                float mask=1-smoothstep(.64,.715,edge);
                float outline=1-smoothstep(.229,.239+feather,band);
                float shape=1-smoothstep(.142,.161+feather,band);
                c=lerp(c,navy,mask*outline);
                c=lerp(c,lerp(ivory,half3(.984,1,1),sheen),mask*shape);
                if(edge>.765)
                {
                    float outer=abs(edge-.868);
                    half3 channel=lerp(navy,brass,smoothstep(.081,.091,outer));
                    float l=abs(frac(v*8+.5)-.5);
                    float lamp=1-smoothstep(.111,.18+aa.y,length(float2(l,(edge-.868)*(split>.5?3.17:5.3))));
                    channel=lerp(channel,lerp(bright,ivory,sheen),lamp);
                    float chase=smoothstep(.31,.62,sin(v*47-t*6.1))*smoothstep(.617,.901,sin(v*47-t*6.1));
                    channel+=bright*(.35+.53*chase)*(1-smoothstep(.026,.044,outer));
                    c=channel;
                }
                float rim=min(v,1-v);
                c=lerp(c,brass,1-smoothstep(.026,.035,rim));
                c=lerp(c,navy,1-smoothstep(.008,.016,rim));
                return c;
            }
            half4 frag(Data i):SV_Target
            {
                float t=TourSeconds();
                if(_Pool<.5) return half4(Runway(i.uv,t),1);
                float2 a=i.world.xz+i.world.y*float2(.7,.8)+float2(.34,-.13)*t;
                float h=sin(2.2*a.x+.67*sin(a.y*2.3))+cos(2.8*a.y+.83*sin(1.7*a.x+t));
                float wave=smoothstep(1.63,1.93,h);
                float foam=1-smoothstep(.005,.029,min(i.uv.y,1-i.uv.y)+.005*h);
                float k=max(foam,wave);
                if(_Pool>1.5)
                {
                    float range=length(i.world.xz-_WorldSpaceCameraPos.xz);
                    float radius=length(i.world.xz);
                    float depth=smoothstep(94,159,radius);
                    float glint=sin(i.world.z*3.75+t*1.92+sin(i.world.x*.5+t))*.5+.5;
                    float fleck=smoothstep(.905,.99,glint)*smoothstep(.47,.94,sin(.7*i.world.x+cos(i.world.z*2.6)+t));
                    half3 lagoon=lerp(half3(.04,.77,.81),half3(.035,.39,.83),depth);
                    lagoon=lerp(lagoon,half3(.43,.84,.98),smoothstep(90,263,range));
                    lagoon=lerp(lagoon,half3(.92,1,1),saturate(.48*wave+fleck)*(1-smoothstep(24,124,range)));
                    return half4(lagoon,.47+.48*smoothstep(7,52,range));
                }
                float edge=smoothstep(6,9.7,abs(i.uv.x));
                half3 base=lerp(half3(.09,.66,.89),half3(.05,.4,.66),edge);
                return half4(lerp(base,half3(.85,1,1),k),.48+.24*edge+.26*k);
            }
            ENDCG
        }
    }
}
