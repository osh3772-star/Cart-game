Shader "KartUnity/Painted horizon"
{
    Properties
    {
        _MainTex ("Horizon",2D)="white"{}
        _Yaw ("Phase",Float)=0
        _Base ("Horizon height",Float)=.34
        _Scale ("Vertical scale",Float)=1.3
        _Repeat ("Repeats",Float)=2
        _Night ("Night palette",Float)=0
        _Lagoon ("Coastal haze",Float)=0
        _Moon ("Moon bearing",Vector)=(0,.28,1,0)
    }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/Tour/TourClock.cginc"
            struct v2f {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
            sampler2D _MainTex;
            float _Yaw, _Base, _Scale, _Repeat;
            float _Night,_Lagoon;
            float3 _Moon;

            float starSeed(float2 p)
            {
                float3 m=frac(p.xyx*float3(.1031,.1077,.0973));
                m+=dot(m,m.yzx+33.33);
                return frac((m.x+m.y)*m.z);
            }
            half3 stardust(float2 sky,float count)
            {
                float2 sector=sky*count;
                float2 cell=floor(sector);
                float seed=starSeed(cell);
                float2 delta=frac(sector)-.5-.61*(float2(starSeed(cell+14),starSeed(cell-8))-.5);
                float radius=lerp(.021,.088,seed*seed);
                float2 q=abs(delta);
                float spark=1-smoothstep(radius*.11,radius*.72,max(q.x,q.y)*.34+min(q.x,q.y)*2.8);
                spark*=step(.84,seed);
                float light=max(spark,1-smoothstep(0,radius*1.1,length(q)));
                light+=.27*pow(saturate(1-length(q)/.19),4);
                float flicker=sin(TourSeconds()*(1+seed)+seed*70);
                return light*(.88+.14*flicker)*step(.3,seed)*lerp(half3(.71,.9,1),half3(1,.91,.53),seed);
            }

            half3 nocturne(float3 d,half3 art)
            {
                float high=saturate(d.y);
                half3 horizon=_Night<1.5 ? half3(.69,.61,.88):half3(.32,.55,.71);
                half3 mid=_Night<1.5 ? half3(.20,.36,.71):half3(.11,.25,.44);
                half3 base=lerp(horizon,mid,smoothstep(-.09,.19,high));
                base=lerp(base,half3(.079,.095,.34),smoothstep(.10,.76,high));
                // The supplied painted clouds stay in the same location at night.
                float cloud=smoothstep(.53,.986,dot(art,half3(.54,.39,.07)))*(1-smoothstep(.27,.63,high));
                base+=cloud*half3(.145,.11,.166);
                float u=atan2(d.x,d.z)*.159154943;
                float2 coords=float2(u,asin(min(.9999,d.y))*.159154943);
                float stars=smoothstep(.028,.138,high)*(1-smoothstep(.74,.98,high));
                base+=stars*(1-cloud*.62)*(stardust(coords,91)+.55*stardust(coords+.54,175));
                float3 aim=normalize(_Moon);
                float3 right=normalize(cross(float3(0,1,0),aim));
                float3 up=cross(aim,right);
                float2 q=float2(dot(d,right),dot(d,up));
                float r=length(d-aim);
                float radius=_Night<1.5?.096:.125;
                base+=half3(.45,.35,.19)*exp(-r*9.4);
                float disc=1-smoothstep(radius-.0015,radius+.0015,r);
                float cut=1-smoothstep(.084,.087,length(q-float2(.043,.032)));
                float sun=disc*(_Night<1.5?1-cut:1);
                float crater=(1-smoothstep(.011,.015,length(q-float2(-.024,.066))))+
                             (1-smoothstep(.019,.024,length(q-float2(.064,.023))));
                half3 light=_Night<1.5?half3(1,.965,.69):half3(.77,.97,.98)-.07*crater;
                return lerp(base,light,sun);
            }
            v2f vert(float4 p:POSITION)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(p);
                o.dir=p.xyz;
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.dir);
                float u=atan2(d.x,d.z)*.159154943*_Repeat+_Yaw;
                float v=clamp(asin(clamp(d.y,-1,1))*_Scale+_Base,.01,.985);
                if(_Lagoon>.5) v=max(.44,v);
                // Reflect alternate tiles so the two edges meet at every bearing.
                float2 uv=float2(.006+.988*abs(frac(u*.5)*2-1),v);
                half3 color=tex2D(_MainTex,uv).rgb;
                half3 pole=tex2D(_MainTex,float2(.5,.99)).rgb;
                color=lerp(color,pole,smoothstep(.48,.86,d.y));
                if(_Night>.5) color=nocturne(d,color);
                if(_Lagoon>.5)
                {
                    half haze=1-smoothstep(.004,.20,d.y);
                    color=lerp(color,half3(.97,.844,.766),.13*haze);
                    color=lerp(color,half3(.62,.889,.955),1-smoothstep(-.014,.033,d.y));
                }
                return half4(color,1);
            }
            ENDCG
        }
    }
}
