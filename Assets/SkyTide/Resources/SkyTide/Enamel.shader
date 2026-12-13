Shader "Kart/SkyTide/Enamel"
{
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/Tour/TourClock.cginc"
            float _FinPhase;
            struct Data { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 v:TEXCOORD1; fixed4 tint:COLOR; };
            Data vert(appdata_full i)
            {
                Data o;
                // Tangerine is authored nose +Z. Bend only the rear half of
                // the fish. The shared kart equipment has a zero phase.
                if (_FinPhase > 0)
                {
                    float rear=saturate((.012-i.vertex.z)*1.78);
                    float phase=TourSeconds()*8.46+_FinPhase-2.1*rear;
                    float wave=sin(phase);
                    i.vertex.x+=.144*rear*rear*wave;
                    float gradient=-.25632*rear*(2*wave-2.1*rear*cos(phase));
                    i.normal.z-=gradient*i.normal.x;
                }
                o.pos=UnityObjectToClipPos(i.vertex);
                o.n=UnityObjectToWorldNormal(i.normal);
                o.v=WorldSpaceViewDir(i.vertex);
                o.tint=i.color;
                return o;
            }
            half4 frag(Data i):SV_Target
            {
                half3 n=normalize(i.n), v=normalize(i.v), l=normalize(half3(-.46,.82,-.32));
                half d=smoothstep(-.65,.85,dot(n,l));
                half gloss=pow(saturate(dot(n,normalize(v+l))),40);
                half rim=pow(1-saturate(dot(n,v)),4);
                return half4(i.tint.rgb*lerp(half3(.66,.69,.8),half3(1.08,1.04,.98),d)+.22*gloss+.08*rim,1);
            }
            ENDCG
        }
    }
}
