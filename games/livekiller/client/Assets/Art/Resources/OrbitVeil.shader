// Thin see-through surfaces: wings of the flies (uv = 0) and drops of blood (uv from -1 to 1 gives a round soft edge).
Shader "Orbit/Veil"
{
    Properties
    {
        _Wet ("Highlight of a drop", Float) = 1
        _Core ("Where the edge begins to fade", Range(0,.99)) = .62
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Wet, _Core;
            struct Film
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                fixed4 tint : COLOR;
            };
            Film vert(appdata_full v)
            {
                Film o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.tint.rgb=GammaToLinearSpace(o.tint.rgb);
                #endif
                return o;
            }
            half4 frag(Film f) : SV_Target
            {
                half r=length(f.uv);
                // A wet drop: a small highlight on the upper left side.
                half wet=saturate(1-5*length(f.uv-half2(-.3,.35)))*step(.001,r)*_Wet;
                return half4(f.tint.rgb+wet*.35,f.tint.a*(1-smoothstep(_Core,1,r)));
            }
            ENDCG
        }
    }
}
