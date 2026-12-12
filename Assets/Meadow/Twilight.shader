Shader "KartUnity/Twilight"
{
    Properties
    {
        _Night ("Star garden", Float) = 0
        _Zenith ("Upper sky", Color) = (1,.64,.62,1)
        _Horizon ("Horizon", Color) = (1,.84,.61,1)
        _SunGlow ("Sunlight", Color) = (1,.97,.73,1)
        _Curve ("Gradient", Float) = .32
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Zenith, _Horizon, _SunGlow;
            float _Night, _Curve;
            struct Output { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
            Output vert(float4 v:POSITION)
            {
                Output o;
                o.dir=v.xyz;
                o.pos=UnityObjectToClipPos(v);
                return o;
            }
            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1137,.1371));
                v+=dot(v,v.yzx+19.19);
                return frac((v.x+v.y)*v.z);
            }
            float stars(float2 p,float phase)
            {
                float2 cell=floor(p);
                float seed=hash(cell);
                float2 u=abs(frac(p)-.17-.66*float2(hash(cell+1.48),hash(cell+7.56)));
                float r=length(u);
                float halo=.27*saturate(1-r*5);
                float glint=1-smoothstep(.018,.045,r);
                float spike=1-smoothstep(.01,.025,min(u.x,u.y)+max(u.x,u.y)*.12);
                return step(.63,seed)*(.72+.28*sin(phase+seed*83))*(glint+halo+spike*step(.9,seed));
            }
            half4 frag(Output i):SV_Target
            {
                float3 d=normalize(i.dir);
                float up=saturate(d.y);
                float3 c=lerp(_Horizon.rgb,_Zenith.rgb,pow(up,_Curve));
                float sun=length(d-normalize(float3(-.87,.237,.49)));
                c+=_SunGlow.rgb*.34*exp(-sun*3.7);
                c=lerp(c,_SunGlow.rgb,1-smoothstep(.091,.095,sun));
                if(_Night>.5)
                {
                    // The downhill straight faces the afterglow. Turn west at the crest for moonrise.
                    float dusk=saturate(.42+.51*d.x-.13*d.z);
                    float t=smoothstep(-.06,.38,d.y);
                    float3 rose=lerp(float3(.92,.58,.76),float3(1,.76,.54),dusk);
                    float3 blue=lerp(float3(.12,.16,.39),float3(.27,.27,.59),dusk);
                    c=lerp(rose,lerp(float3(.44,.36,.72),blue,t),saturate(.16+2.28*d.y));
                    c=lerp(c,float3(.31,.35,.67),saturate(-d.y*3.4));
                    float2 uv=d.xz/(1.04+max(-.5,d.y));
                    float dust=stars(uv*39,_Time.y*1.8)*.82+stars(uv*83,3+_Time.y)*.51;
                    c+=dust*smoothstep(.001,.28,d.y)*float3(1,.97,.78);
                    float r=length(d-normalize(float3(-.85,.29,.47)));
                    c+=float3(.57,.39,.25)*exp(-r*6);
                    c+=float3(.08,.04,.08)*(1-smoothstep(.18,.182,r));
                    c=lerp(c,float3(1,.963,.74),1-smoothstep(.113,.116,r));
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                c=GammaToLinearSpace(c);
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
