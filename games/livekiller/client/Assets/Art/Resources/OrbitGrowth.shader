// The solid part of the infection: growths, eggs, drips. All of one place in one mesh; every lump swells out of its own point when its time comes.
Shader "Orbit/Growth"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+21" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomDepth.cginc"
            half4 _Room; float _Grow,_Sick,_Beat;
            // uv.x: when it appears, uv.y: its own phase; uv2.xyz: the point it grows from, uv2.w: 1 for a drip; colour a: how much it glows
            struct In { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 root:TEXCOORD1; fixed4 color:COLOR; };
            struct Lump { float4 pos:SV_POSITION; half4 color:COLOR; half3 n:TEXCOORD0; float3 at:TEXCOORD1; float4 screen:TEXCOORD2; half beat:TEXCOORD3; };
            Lump vert(In i)
            {
                Lump o; float k=smoothstep(0,1,saturate((_Grow-i.uv.x)/.16)), t=_Time.y*(1.7+1.4*_Sick)+i.uv.y*6.28+_Beat*6.28;
                float beat=pow(.5+.5*sin(t),4); float3 d=i.vertex.xyz-i.root.xyz;
                k*=1+(i.root.w>.5?0:.055*beat*(.4+_Sick));
                if(i.root.w>.5) d.y*=.75+.25*sin(_Time.y*.6+i.uv.y*9);
                float3 at=mul(unity_ObjectToWorld,float4(i.root.xyz+d*k,1)).xyz;
                o.at=at; o.pos=mul(UNITY_MATRIX_VP,float4(at,1)); if(k<.02) o.pos=float4(2,2,2,1);
                o.screen=ComputeScreenPos(o.pos); o.n=UnityObjectToWorldNormal(i.normal); o.color=i.color; o.beat=beat; return o;
            }
            half4 frag(Lump f):SV_Target
            {
                float z=frac(52.9829*frac(dot(f.pos.xy,float2(.06711056,.00583715)))); clip(z-RoomHides(f.screen));
                half3 n=normalize(f.n),v=normalize(_WorldSpaceCameraPos-f.at),key=normalize(half3(-.31,.86,-.25)+_WorldSpaceLightPos0.xyz*.6),room=max(_Room.rgb,.22);
                half nl=dot(n,key)*.5+.5,nv=saturate(dot(n,v)),rim=pow(1-nv,3);
                half shine=pow(saturate(dot(n,normalize(v+key))),46)*.8+pow(saturate(dot(n,normalize(v+half3(.2,.4,0)))),14)*.12;
                half3 paint=f.color.rgb*f.color.rgb;
                half3 c=(paint*(.35+.9*nl*nl)+shine*half3(.8,.95,.7)+rim*half3(.10,.16,.05))*room;
                // Light inside a capsule: strongest where one looks straight into it.
                c+=paint*f.color.a*(.35+.9*nv*nv)*(.45+.55*f.beat)*(.55+.6*_Sick)*1.5;
                #ifdef UNITY_COLORSPACE_GAMMA
                c=LinearToGammaSpace(c);
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
