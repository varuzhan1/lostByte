// A real thing of the room: draws nothing, but whatever is farther away is hidden behind it.
// It stands a little farther than it was measured, so a fly that sits on it is not cut by the errors of the measurement.
Shader "Orbit/Cover"
{
    SubShader
    {
        Tags { "Queue"="Geometry-20" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Pass
        {
            ColorMask 0 ZWrite On ZTest LEqual Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                float3 v=UnityObjectToViewPos(vertex.xyz);
                v*=1+.07/max(length(v),.05);
                return mul(UNITY_MATRIX_P,float4(v,1));
            }
            half4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
