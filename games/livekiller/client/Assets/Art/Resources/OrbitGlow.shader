Shader "Orbit/Glow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha One
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Beam
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                fixed4 tint : COLOR;
            };
            Beam vert(appdata_full v)
            {
                Beam o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(Beam b) : SV_Target
            {
                half a=1-abs(b.uv.x);
                half edge=saturate(10*min(b.uv.y,1-b.uv.y));
                return half4(b.tint.rgb+pow(a,6)*.7,b.tint.a*a*a*edge);
            }
            ENDCG
        }
    }
}
