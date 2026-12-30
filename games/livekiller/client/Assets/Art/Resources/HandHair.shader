// Hair of the forearm and threads of cut cloth: strips along their own direction, never thinner than about half a pixel; a thinner hair becomes paler.
Shader "Arms/Hair"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Room;
            struct In { float4 at:POSITION; float3 along:NORMAL; float2 side:TEXCOORD0; fixed4 kind:COLOR; };
            struct Out { float4 at:SV_POSITION; half4 c:COLOR; };
            Out vert(In i)
            {
                Out o;
                float3 p=mul(unity_ObjectToWorld,i.at).xyz, d=normalize(mul((float3x3)unity_ObjectToWorld,i.along)), eye=_WorldSpaceCameraPos-p;
                float one=length(eye)*2/(abs(UNITY_MATRIX_P[1][1])*_ScreenParams.y), wide=max(.000042,one*.55);
                p+=normalize(cross(d,eye))*i.side.x*wide;
                o.at=mul(UNITY_MATRIX_VP,float4(p,1));
                half3 c=lerp(lerp(half3(.16,.11,.08),half3(.27,.19,.14),i.side.y),half3(.34,.33,.25)*(.6+.5*i.side.y),i.kind.b*255>.5);
                o.c=half4(c*max(.55,_Room.rgb),saturate(.000042/(one*.55))*.88);
                return o;
            }
            half4 frag(Out i):SV_Target { return i.c; }
            ENDCG
        }
    }
}
