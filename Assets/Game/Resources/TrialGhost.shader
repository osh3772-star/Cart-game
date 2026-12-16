Shader "Kart/TrialGhost"
{
    Properties { _Visibility ("Visibility", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Back ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct vertex { float4 position : POSITION; float3 normal : NORMAL; };
            struct varyingData { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            varyingData vert (vertex v)
            {
                varyingData o;
                o.position = UnityObjectToClipPos(v.position);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.position);
                return o;
            }
            float _Visibility;
            fixed4 frag (varyingData i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float edge = 1 - saturate(dot(n,normalize(i.view)));
                edge *= edge;
                float light = saturate(.42 + .58 * dot(n,normalize(float3(.25,.9,-.4))));
                float3 body = lerp(float3(.10,.38,.76),float3(.18,.86,1),light);
                return float4(lerp(body,float3(.89,1,1),edge), (.18+.49*edge)*_Visibility);
            }
            ENDCG
        }
    }
}
