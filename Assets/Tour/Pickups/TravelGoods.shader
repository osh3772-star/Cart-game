Shader "KartUnity/Tour/Travel Goods"
{
    Properties { _MainTex ("Paint", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct Vertex
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Fragment
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };
            Fragment vert(Vertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Fragment o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                UNITY_TRANSFER_FOG(o,o.position);
                return o;
            }
            fixed4 frag(Fragment i) : SV_Target
            {
                half3 paint=tex2D(_MainTex,i.uv).rgb;
                half3 normal=normalize(i.normal);
                half3 view=normalize(_WorldSpaceCameraPos-i.world);
                // A broad warm key and cool bounce keep the same pickup
                // readable in the mine, in full sun and below the water.
                half3 key=normalize(half3(-.48,.86,-.18)+view*.67);
                half diffuse=smoothstep(-.39,.84,dot(normal,key));
                half3 light=lerp(half3(.75,.73,.83),half3(1.09,1.05,1.03),diffuse);
                half rim=1-saturate(dot(normal,view));
                half gloss=pow(saturate(dot(normal,normalize(view+key))),26);
                half3 colour=paint*light+half3(.21,.18,.11)*(rim*rim*rim+.34*gloss);
                fixed4 result=fixed4(colour,1);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        // The road camera derives its ink outlines from the depth texture.
        // Occlude scenery behind ribbons and lids in that pass as well.
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
