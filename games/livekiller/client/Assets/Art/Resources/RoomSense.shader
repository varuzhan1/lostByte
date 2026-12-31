// Asks the picture of the room for its colour in 26 directions: one pixel for each, read back by Art/RoomLight.cs.
Shader "Orbit/Sense"
{
    Properties { _Around ("Picture", Cube) = "" {} _Level ("Blurred level", Float) = 5 }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _Around; float _Level;
            float4 frag(v2f_img i):SV_Target
            {
                float k=floor(i.uv.x*27); float3 d=float3(fmod(k,3),fmod(floor(k/3),3),floor(k/9))-1;
                return float4(texCUBElod(_Around,float4(normalize(d+1e-4),_Level)).rgb,1);
            }
            ENDCG
        }
    }
}
