// See-through parts of the infected creatures: wings, the brood sac of the mother, the bell of the parasite. The alpha of the colour says how much is seen.
Shader "Orbit/Film"
{
    Properties
    {
        _MainTex ("Colour, A opacity", 2D) = "grey" {}
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        [NoScaleOffset] _Mask ("G shade, B glow, A smooth", 2D) = "black" {}
        _Veil ("Hidden part", Range(0,1)) = 0
        _Flare ("How bright it glows now", Float) = 1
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomDepth.cginc"
            #include "RoomLight.cginc"
            sampler2D _MainTex,_Mask; float _Veil,_Flare; half4 _Room;
            struct Film { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; half3 v : TEXCOORD2; float4 screen : TEXCOORD3; };
            Film vert(appdata_base v)
            {
                Film o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; o.screen=ComputeScreenPos(o.pos);
                o.n=UnityObjectToWorldNormal(v.normal); o.v=WorldSpaceViewDir(v.vertex); return o;
            }
            half4 frag(Film f):SV_Target
            {
                half4 c=tex2D(_MainTex,f.uv); half4 m=tex2D(_Mask,f.uv); half3 v=normalize(f.v),n=normalize(f.n);
                half nv=abs(dot(n,v)),edge=pow(1-nv,3);
                half glint=pow(saturate(abs(dot(n,normalize(v+RoomKey(half3(-.309,.928,-.206)))))),28);
                half3 play=.5+.5*cos(6.283*(nv*1.3+f.uv.y+half3(0,.33,.67)));
                half3 lit=c.rgb*(.55+.6*nv)*m.g+play*.05*c.a+glint*.45+edge*RoomSeen(half3(.42,.50,.46),reflect(-v,n),.3)*.48;
                lit=lit*_Room.rgb+c.rgb*m.b*_Flare*.45;
                return half4(lit,saturate(c.a+edge*.25*step(.02,c.a)+glint*.3*step(.02,c.a))*(1-_Veil)*(1-RoomHides(f.screen)));
            }
            ENDCG
        }
    }
}
