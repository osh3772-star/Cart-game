Shader "KartUnity/Light in air"
{
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend One One
        Pass
        {
            CGPROGRAM
            #include "UnityCG.cginc"
            #include "Assets/Tour/TourClock.cginc"
            #pragma vertex vert
            #pragma fragment frag
            struct app { float4 vertex:POSITION; float4 uv:TEXCOORD0; float4 tip:TEXCOORD1; half4 color:COLOR; };
            struct vary { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; half3 color:COLOR; };
            vary vert(app v)
            {
                vary o;
                float time=TourSeconds();
                float pulse=.86+.14*sin(time*2.7+v.uv.w*19.3);
                float2 q=v.uv.xy;
                float3 view=UnityObjectToViewPos(v.vertex.xyz);
                float3 delta=v.tip.xyz;
                float ray=step(.01,dot(delta,delta));
                if(ray>.5)
                {
                    float t=q.y*.5+.5;
                    delta.x+=sin(time*.91+v.uv.w*8.23)*v.tip.w;
                    float3 diff=mul((float3x3)UNITY_MATRIX_MV,delta);
                    float3 newView=view+diff*t;
                    float2 normal=float2(-diff.y,diff.x);
                    newView.xy+=q.x*v.uv.z*normal*rsqrt(max(.0001,dot(normal,normal)))*lerp(.073,1,t);
                    view=newView;
                }
                else view.xy+=q*v.uv.z;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=float3(q,ray);
                o.color=v.color.rgb*v.color.a*pulse*smoothstep(2,6,-view.z)*(1-smoothstep(58,176,-view.z));
                return o;
            }
            half4 frag(vary i):SV_Target
            {
                float2 q=i.uv.xy;
                float roundGlow=pow(saturate(1-length(q)),2.62);
                float ray=(1-smoothstep(.0,1,abs(q.x)))*(1-smoothstep(-1,1,q.y));
                return half4(i.color*lerp(roundGlow,ray,i.uv.z),0);
            }
            ENDCG
        }
    }
}
