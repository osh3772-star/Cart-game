Shader "Hidden/KartTour/Lens"
{
    Properties { _MainTex("Source",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Assets/Tour/TourClock.cginc"
        sampler2D _MainTex,_Bloom;
        float4 _MainTex_TexelSize;
        float2 _Step;
        half3 _Sky,_Bounce;
        float _Stage, _Dive;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float Z(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv)); }
        // Apply the ink to the front of a depth break. Subtract continuous slopes
        // to avoid drawing a dark ring on a steep descent or distant asphalt.
        half Contour(float2 uv,float z)
        {
            float2 texel=abs(_MainTex_TexelSize.xy)*max(1,_ScreenParams.y/885);
            float2 x=float2(Z(uv-float2(texel.x,0)),Z(uv+float2(texel.x,0)))-z;
            float2 y=float2(Z(uv-float2(0,texel.y)),Z(uv+float2(0,texel.y)))-z;
            float jump=max(max(x.x,x.y)-min(abs(x.x),abs(x.y)),max(y.x,y.y)-min(abs(y.x),abs(y.y)));
            return smoothstep(.031,.116,jump/max(.6,z))*(1-smoothstep(22,71,z));
        }
        half3 SampleAt(float2 uv){return tex2D(_MainTex,uv).rgb;}
        half4 highlight(v2f_img i):SV_Target
        {
            float2 d=_MainTex_TexelSize.xy;
            half3 c=.25*(SampleAt(i.uv+d)+SampleAt(i.uv-d)+SampleAt(i.uv+float2(d.x,-d.y))+SampleAt(i.uv+float2(-d.x,d.y)));
            half l=dot(c,half3(.29,.57,.14));
            return half4(c*smoothstep(.58,1,l),1);
        }
        half4 blur(v2f_img i):SV_Target
        {
            half3 c=.227*SampleAt(i.uv);
            c+=.316*(SampleAt(i.uv+_Step*1.385)+SampleAt(i.uv-_Step*1.385));
            c+=.0705*(SampleAt(i.uv+_Step*3.23)+SampleAt(i.uv-_Step*3.23));
            return half4(c,1);
        }
        half4 resolve(v2f_img i):SV_Target
        {
            float2 uv=i.uv,uv2=uv;
            #if UNITY_UV_STARTS_AT_TOP
            if(_MainTex_TexelSize.y<0)uv2.y=1-uv2.y;
            #endif
            half3 c=SampleAt(uv);
            half3 glow=tex2D(_Bloom,uv2).rgb;
            half l=dot(c,half3(.27,.61,.12));
            half3 shadows=_Bounce-.54;
            half3 sky=_Sky-.72;
            half3 pigment=lerp(shadows,sky,smoothstep(.15,.92,l));
            c+=pigment*c*(1-c)*.54;
            c+=.52*(c-.5)*c*(1-c);
            bool sunlight=_Stage==1 || _Stage==3 || _Stage==4 || _Stage==6 || _Stage==11;
            c=lerp(dot(c,half3(.29,.57,.14)),c,sunlight?.986:1.071);
            if(sunlight)
                c=lerp(c,half3(.79,.866,.892),.225*smoothstep(17,125,Z(uv2))*(1-step(184,Z(uv2))));
            c+=half3(.013,.022,.054)*saturate(1-l*2);
            c+=glow*(1-c)*((_Stage==5 || _Stage==7 || _Stage==8)?.51:.25);
            if(_Stage==5)
            {
                // Blue-violet air between the grottoes, warm quartz close to the eye.
                half air=smoothstep(12,93,Z(uv2));
                half glint=smoothstep(.57,.94,l);
                c=lerp(c,half3(.309,.289,.474)+c*.37,air*.64);
                c+=half3(.022,.012,.009)*glint;
                c=lerp(dot(c,half3(.29,.57,.14)),c,.93);
            }
            half3 basePaint=c;
            if(_Stage==2 || _Stage==10)
            {
                // Preserve the warm lamps, rider paint and road markings at blue hour.
                half warm=smoothstep(.08,.29,c.r-c.b)*smoothstep(.49,.87,c.r);
                half emit=max(smoothstep(.775,.987,l),warm);
                half aqua=smoothstep(.13,.42,c.b-c.r);
                half3 shade=_Stage==2?half3(.46,.57,.87):half3(.38,.55,.73);
                half3 hour=c*shade+half3(.012,.036,.115)+half3(.03,.022,.08)*(1-l);
                c=lerp(hour,c,saturate(emit*.79+aqua*.42));
                c+=glow*(1-c)*half3(.24,.21,.22);
            }
            float2 q=uv-.5;
            c*=1-.105*smoothstep(.10,.51,dot(q,q));
            if(_Dive>.001)
            {
                float t=TourSeconds();
                float ray=sin(uv.x*34+uv.y*11+t*.8+sin(uv.x*21-t));
                float caustic=sin(uv.y*45+ray*2+t*1.2)+cos(uv.x*49+t+sin(uv.y*31));
                half3 sea=c*half3(.53,.91,.98)+half3(.02,.15,.21)*(.45+dot(q,q));
                if(_Stage==2)
                {
                    half gold=smoothstep(.08,.37,basePaint.r-basePaint.b)*smoothstep(.46,.96,basePaint.r);
                    half lily=smoothstep(.03,.22,basePaint.g-basePaint.r);
                    half3 reflection=half3(.081,.032,.046)+sea*half3(.834,.807,.795);
                    sea=lerp(reflection,basePaint*half3(.721,.974,.964),lily*.58);
                    sea=lerp(sea,basePaint+half3(.057,.077,.081),gold*.837);
                    sea+=glow*half3(.164,.226,.218);
                }
                if(_Stage==4 || _Stage==11)
                {
                    half3 dye=_Stage==4?half3(.988,.975,.904):half3(1.07,.962,.922);
                    sea=sea*dye+half3(.022,.028,.017)*saturate(1-uv.y);
                    half warm=smoothstep(.091,.42,basePaint.r-basePaint.g);
                    sea=lerp(sea,basePaint*half3(.991,.96,.99),warm*.607);
                }
                sea+=half3(.1,.17,.16)*(smoothstep(1.81,2,caustic)*.48+pow(saturate(ray),4)*uv.y*.5);
                c=lerp(c,sea,_Dive);
            }
            float eye=Z(uv2);
            half border=Contour(uv2,eye);
            half3 umber=half3(.29,.168,.154);
            c=lerp(c,min(c*.68,umber+c*.14),border*(_Stage==5 || _Stage==10?.37:.64));
            return half4(saturate(c),1);
        }
        ENDCG
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment highlight
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment blur
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment resolve
            ENDCG
        }
    }
}
