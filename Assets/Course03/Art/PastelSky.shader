// course03 sky: pastel gradient from a misty horizon to a soft blue zenith, with a warm glow around the sun.
Shader "KartUnity/Course03 Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.50, 0.70, 0.90, 1)
        _Horizon ("Horizon", Color) = (0.84, 0.92, 0.94, 1)
        _Below ("Below horizon", Color) = (0.80, 0.89, 0.93, 1)
        _SunGlow ("Sun glow", Color) = (1.0, 0.95, 0.82, 1)
        _Curve ("Gradient curve", Range(0.2, 3)) = 0.55
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Zenith, _Horizon, _Below, _SunGlow;
            half _Curve;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = saturate(d.y);
                half3 col = d.y >= 0 ? lerp(_Horizon.rgb, _Zenith.rgb, pow(up, _Curve)) : lerp(_Horizon.rgb, _Below.rgb, saturate(-d.y * 6));
                half sun = saturate(dot(d, normalize(_WorldSpaceLightPos0.xyz)));
                col += _SunGlow.rgb * (pow(sun, 18) * .22 + pow(sun, 900) * .9);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
