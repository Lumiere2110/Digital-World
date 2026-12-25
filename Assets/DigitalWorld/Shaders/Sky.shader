// デジタルワールドの空：縦のグラデーションと、地平線の光。
Shader "DigitalWorld/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.03,0.04,0.12,1)
        _Mid ("Mid", Color) = (0.16,0.14,0.38,1)
        _Horizon ("Horizon", Color) = (0.75,0.42,0.62,1)
        _Ground ("Ground", Color) = (0.03,0.05,0.12,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Top, _Mid, _Horizon, _Ground;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 c = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.28, h));
                c = lerp(c, _Top.rgb, smoothstep(0.22, 0.8, h));
                c = lerp(c, _Ground.rgb, smoothstep(0.02, -0.18, h));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
