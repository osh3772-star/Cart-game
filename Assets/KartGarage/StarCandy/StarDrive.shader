Shader "Kart Garage/StarDrive"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float4 uv:TEXCOORD0; float4 tint:COLOR; };
            struct Varying { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; half4 tint:COLOR; };
            float _Phase;
            Varying vert(Input v)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(v.vertex);
                // Particles face the current camera, including each split view.
                if(v.uv.z>=3 && v.uv.z!=6)
                {
                    float4 view=mul(UNITY_MATRIX_MV,v.vertex);
                    view.xy+=v.uv.xy*v.uv.w;
                    o.pos=mul(UNITY_MATRIX_P,view);
                }
                o.uv=v.uv; o.tint=v.tint;
                if(v.uv.z==1 || v.uv.z==7) o.tint.a*=smoothstep(.07,.55,-normalize(ObjSpaceViewDir(v.vertex)).z);
                return o;
            }
            float band(float d,float center,float width)
            {
                float aa=max(.003,fwidth(d)*.66);
                return 1-smoothstep(width,width+aa,abs(d-center));
            }
            half4 frag(Varying i):SV_Target
            {
                float2 p=i.uv.xy;
                float r=length(p),mode=i.uv.z,t=_Phase;
                half3 c=i.tint.rgb;
                float a=0,hot=0;
                if(mode<.5)
                {
                    // Levitation field on the track, rotating dashes and a second travelling wave.
                    float angle=atan2(p.y,p.x+.00001);
                    float wave=frac(t*.73);
                    float r0=.69+.027*sin(t*4);
                    float arc=smoothstep(.08,.24,sin(6*angle-t*3));
                    float soft=exp2(-18*abs(r-r0));
                    float pulse=band(r,.36+.62*wave,.012)*sin(wave*3.14159);
                    a=.41*saturate(1-r)+.56*soft+.59*band(r,r0,.013)+.73*arc*band(r,r0+.071,.016)+.41*pulse;
                    hot=.55*band(r,r0,.007)+.36*pulse;
                }
                else if(mode<1.5)
                {
                    // Counter-rotating luminous turbine blades.
                    float angle=atan2(p.y,p.x+.00001);
                    float blade=smoothstep(-.2,.52,sin(angle*11+t*i.uv.w*12+r*12));
                    float inner=1-smoothstep(.20,.38,r);
                    float corona=band(r,.47,.069)*(.48+.5*blade);
                    a=.46*exp2(-4.2*r*r)+inner+corona+.68*band(r,.58,.011);
                    hot=inner+.46*corona;
                }
                else if(mode<2.5)
                {
                    // Energy ribbons. UV.x is the transverse coordinate, y trails the nozzle.
                    float x=abs(p.x);
                    float taper=1-smoothstep(.04,1,p.y);
                    float ripples=.75+.25*sin(t*21-p.y*29);
                    a=(.62*exp2(-4*x*x)+.62*exp2(-23*x*x)+.42*band(x,.57,.03)*ripples)*taper;
                    hot=exp2(-35*x*x)*taper;
                }
                else if(mode<3.5)
                {
                    float2 q=abs(p);
                    float diamond=abs(sqrt(q.x)+sqrt(q.y))*.97;
                    a=1-smoothstep(.77,.92,diamond)+.42*exp2(-6*r*r);
                    hot=1-smoothstep(.1,.42,r);
                }
                else if(mode<4.5)
                {
                    a=band(r,.71,.041)*.85+.25*saturate(1-r);
                    hot=1-smoothstep(.074,.19,length(p-float2(-.31,.39)));
                    a+=hot;
                }
                else if(mode<5.5)
                {
                    // The five points sit on alternating long and short radii.
                    float theta=atan2(p.x,p.y+.00001);
                    float sector=abs(frac(theta/1.256637+.5)-.5)*1.256637;
                    float d=dot(float2(cos(sector),sin(sector))*r,float2(.305,.57))-.267;
                    float aa=max(.009,fwidth(d)*.65);
                    a=1-smoothstep(-aa,aa,d);
                    hot=.52*(1-smoothstep(.01,.42,r));
                }
                else if(mode<6.5)
                {
                    a=.39*exp2(-22*abs(r-.76))+.92*band(r,.76,.021);
                    hot=.67*band(r,.76,.024);
                }
                else
                {
                    a=1-smoothstep(.19,.67,r)+.29*exp2(-4*r*r);
                    hot=1-smoothstep(.07,.52,r);
                }
                a=saturate(a)*i.tint.a;
                return half4(lerp(c,half3(1,1,.96),saturate(hot))*(a*1.20),a*.89);
            }
            ENDCG
        }
    }
}
