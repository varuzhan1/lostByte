// A creature that has not been met yet: only its dark shape with a thin green edge.
Shader "Orbit/Shadow"
{
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 at:SV_POSITION; float3 n:TEXCOORD0; float3 eye:TEXCOORD1; };
            V vert(appdata_base v) { V o; o.at=UnityObjectToClipPos(v.vertex); o.n=UnityObjectToWorldNormal(v.normal); o.eye=WorldSpaceViewDir(v.vertex); return o; }
            fixed4 frag(V i):SV_Target { half rim=pow(1-saturate(abs(dot(normalize(i.n),normalize(i.eye)))),5); return fixed4(half3(.012,.018,.016)+rim*half3(.10,.42,.08),1); }
            ENDCG
        }
    }
}
