// The light of the studio behind a new weapon.
Shader "Orbit/Spot"
{
    Properties { _MainTex ("Spot", 2D) = "black" {} _Color ("Light", Color) = (0,0,0,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 frag(v2f_img i):SV_Target { return fixed4(_Color.rgb*tex2D(_MainTex,i.uv).a,0); }
            ENDCG
        }
    }
}
