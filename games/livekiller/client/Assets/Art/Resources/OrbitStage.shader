// The laboratory behind a weapon that is looked at: a plain picture, nothing is lit by it.
Shader "Orbit/Stage"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} _Color ("Light", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Background" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 frag(v2f_img i):SV_Target { return fixed4(_Color.rgb*tex2D(_MainTex,i.uv).rgb,1); }
            ENDCG
        }
    }
}
