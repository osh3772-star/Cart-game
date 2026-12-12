Shader "Kart Garage/Enamel"
{
    Properties
    {
        [PerRendererData] _GaragePaint ("Body enamel", Vector) = (0,0,0,0)
        _Color ("Paint", Color) = (1,1,1,1)
        _MainTex ("Artwork", 2D) = "white" {}
        _Sheen ("Surface sheen", Range(0,1)) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {

            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 tint : COLOR; };
            struct Surface { float4 clip : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; float2 uv : TEXCOORD2; fixed4 tint : COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
            float4 _GaragePaint;
            half _Sheen;
            Surface vert(Vertex v)
            {
                Surface o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                o.uv = v.uv; o.tint=v.tint;
                // The original coral enamel is baked into the body, spoiler and rim vertices.
                float3 delta=abs(v.tint.rgb - float3(231,98,108)/255.0);
                if (_GaragePaint.w > 0.5 && max(delta.r,max(delta.g,delta.b)) < 0.012)
                    o.tint.rgb=_GaragePaint.rgb;
                return o;
            }
            fixed4 frag(Surface v) : SV_Target
            {
                half3 n = normalize(v.normal);
                half3 light = normalize(half3(-0.36,0.81,0.46));
                half shade = smoothstep(-0.48,0.94,dot(n,light));
                half spec = pow(saturate(dot(n,normalize(light+normalize(v.view)))),32)*_Sheen*v.tint.a;
                fixed3 base = tex2D(_MainTex,v.uv).rgb*_Color.rgb*v.tint.rgb;
                return fixed4(base*lerp(half3(.66,.70,.76),half3(1.03,1.02,1.0),shade)+spec*.21,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback Off
}


