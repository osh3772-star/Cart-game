Shader "KartUnity/Crystal windows"
{
    Properties { _MainTex ("Gallery",2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            Lighting Off
            SetTexture [_MainTex] { combine texture }
        }
    }
}
