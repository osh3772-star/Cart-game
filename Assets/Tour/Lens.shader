Shader "Hidden/KartTour/Lens"
{
    Properties { _MainTex("Source",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_Bloom;
        float4 _MainTex_TexelSize;
        float2 _Step;
        half3 _Sky,_Bounce;
        float _Stage, _Dive;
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
            c=lerp(dot(c,half3(.29,.57,.14)),c,1.095);
            c+=half3(.013,.022,.054)*saturate(1-l*2);
            c+=glow*(1-c)*((_Stage==5 || _Stage==7 || _Stage==8)?.51:.25);
            float2 q=uv-.5;
            c*=1-.105*smoothstep(.10,.51,dot(q,q));
            if(_Dive>.001)
            {
                float t=_Time.y;
                float ray=sin(uv.x*34+uv.y*11+t*.8+sin(uv.x*21-t));
                float caustic=sin(uv.y*45+ray*2+t*1.2)+cos(uv.x*49+t+sin(uv.y*31));
                half3 sea=c*half3(.53,.91,.98)+half3(.02,.15,.21)*(.45+dot(q,q));
                sea+=half3(.1,.17,.16)*(smoothstep(1.81,2,caustic)*.48+pow(saturate(ray),4)*uv.y*.5);
                c=lerp(c,sea,_Dive);
            }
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
