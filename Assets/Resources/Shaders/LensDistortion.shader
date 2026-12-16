Shader "Hidden/HandVR/LensDistortion"
{
    Properties { _MainTex ("Eye", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Distortion; // x = k1, y = k2, zw = lens centre in uv
            float _Zoom;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 c = _Distortion.zw;
                float2 d = (i.uv - c) * 2.0 * _Zoom;     // normalised to [-1,1] at the viewport edge
                float r2 = dot(d, d);
                float s = 1.0 + _Distortion.x * r2 + _Distortion.y * r2 * r2;
                float2 uv = c + d * s * 0.5;
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return fixed4(0, 0, 0, 1);
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
}
