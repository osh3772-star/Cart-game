// course03 look: vertex-coloured pastel shading for the built-in pipeline.
// Soft wrapped sun light, cool-tinted shadows (cast and received), gentle sky ambient, fog.
// Vertex alpha below 1 marks glossy surfaces (water): it adds a sun glint and a sky-coloured fresnel.
Shader "KartUnity/Course03 Pastel"
{
    Properties
    {
        _ShadowTint ("Shadow tint", Color) = (0.60, 0.66, 0.84, 1)
        _SunWeight ("Sun weight", Range(0, 1.5)) = 0.82
        _AmbientWeight ("Sky ambient weight", Range(0, 1)) = 0.30
        _Wrap ("Light wrap", Range(0, 1)) = 0.35
        _Softness ("Terminator softness", Range(0.02, 1)) = 0.30
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _ShadowTint;
            half _SunWeight, _AmbientWeight, _Wrap, _Softness;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                half3 albedo = i.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                albedo = GammaToLinearSpace(albedo);
                #endif
                half wrapped = (dot(n, l) + _Wrap) / (1 + _Wrap);
                half lit = smoothstep(0, _Softness, wrapped) * SHADOW_ATTENUATION(i);
                half3 sun = lerp(_ShadowTint.rgb, half3(1, 1, 1), lit) * _LightColor0.rgb * _SunWeight;
                half3 sky = ShadeSH9(float4(n, 1)) * _AmbientWeight;
                half3 col = albedo * (sun + sky);
                half gloss = 1 - i.color.a;
                half3 h = normalize(l + view);
                col += gloss * lit * pow(saturate(dot(n, h)), 90) * _LightColor0.rgb * 0.9;
                col = lerp(col, unity_FogColor.rgb, gloss * 0.35 * pow(1 - saturate(dot(n, view)), 4));
                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
