// The infection on the surfaces of the room. Veins: a flat piece that lies on the surface; the picture tells when every place is reached,
// so they grow, pulse outwards from the source and dry back. The same pass draws webs (plain) and mist (turned to the eye).
Shader "Orbit/Veins"
{
    Properties { [NoScaleOffset] _MainTex ("R reached, G height, B dirt, A veins", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomDepth.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; half4 _Room;
            float _Grow,_Sick,_Beat;      // how far this place has grown; how sick the room is, 0 to 1; its own rhythm
            // uv: the picture; uv2.x: 0 veins, 1 web, 2 mist; uv2.y: when it appears; colour a: the edge of the surface
            struct In { float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; float2 kind:TEXCOORD1; fixed4 color:COLOR; };
            struct Film { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; half3 n:TEXCOORD1; half3 t:TEXCOORD2; half3 v:TEXCOORD3; float4 screen:TEXCOORD4; half2 kind:TEXCOORD5; };
            Film vert(In i)
            {
                Film o; float3 at=mul(unity_ObjectToWorld,i.vertex).xyz; o.color=i.color; o.kind=i.kind;
                if(i.kind.x>1.5)
                {
                    // Mist rises, becomes wide and thin and begins again.
                    float t=frac(_Time.y*.11+i.color.r*7.3+_Beat); float2 c=i.uv*2-1; float r=lerp(.05,.26,t);
                    at.y+=t*.42; at.xz+=.05*sin(t*5+i.color.g*9);
                    at+=(UNITY_MATRIX_V[0].xyz*c.x+UNITY_MATRIX_V[1].xyz*c.y)*r;
                    o.color.a=i.color.a*sin(t*3.1416)*saturate((_Grow-i.kind.y)*4)*saturate(_Sick*3-1.7);
                }
                o.pos=mul(UNITY_MATRIX_VP,float4(at,1)); o.uv=i.uv; o.screen=ComputeScreenPos(o.pos);
                o.n=UnityObjectToWorldNormal(i.normal); o.t=UnityObjectToWorldDir(i.tangent.xyz); o.v=_WorldSpaceCameraPos-at; return o;
            }
            half4 frag(Film f):SV_Target
            {
                half seen=1-RoomHides(f.screen); half3 room=max(_Room.rgb,.22);
                if(f.kind.x>1.5) { half r=length(f.uv*2-1); half s=saturate(1-r); return half4(half3(.30,.52,.12)*room,f.color.a*s*s*.5*seen); }
                if(f.kind.x>.5) return half4(half3(.66,.74,.60)*room,f.color.a*saturate((_Grow-f.kind.y)*5)*.62*seen);
                half4 m=tex2D(_MainTex,f.uv);
                float edge=(_Grow*1.12-.02-m.r)*9;                              // the tip is thin, behind it the vein fills
                half vein=smoothstep(.30,.62,m.a*saturate(edge+.25)), dirt=m.b*saturate(edge*.45+.4);
                float2 d=_MainTex_TexelSize.xy*1.2;
                half hx=tex2D(_MainTex,f.uv+float2(d.x,0)).g-tex2D(_MainTex,f.uv-float2(d.x,0)).g, hy=tex2D(_MainTex,f.uv+float2(0,d.y)).g-tex2D(_MainTex,f.uv-float2(0,d.y)).g;
                half3 v=normalize(f.v),n=normalize(f.n); n*=dot(n,v)<0?-1:1; half3 t=normalize(f.t),b=cross(n,t);
                n=normalize(n-(t*hx+b*hy)*1.7);
                half3 key=normalize(half3(-.31,.86,-.25)+_WorldSpaceLightPos0.xyz*.6);
                half light=.42+.58*saturate(dot(n,key)*.5+.5), shine=pow(saturate(dot(n,normalize(v+key))),38)*.55+pow(saturate(dot(n,normalize(v+half3(0,.3,0)))),12)*.10;
                // The pulse goes from the source to the tips.
                half wave=pow(.5+.5*sin(m.r*17-_Time.y*(2.1+1.6*_Sick)+_Beat*6.28),6);
                half3 body=lerp(half3(.018,.040,.008),lerp(half3(.075,.17,.018),half3(.17,.42,.035),m.g),smoothstep(.12,.7,m.g));
                half glow=m.g*m.g*(.10+.30*_Sick+wave*(.20+.40*_Sick))*saturate(1.25-m.r)*saturate(_Grow*2);
                half3 c=(body*light*1.9+shine*half3(.75,.95,.6))*room+half3(.24,.72,.05)*glow;
                half3 dark=lerp(half3(.045,.060,.020),half3(.06,.10,.02),m.r)*room;
                half a=max(vein,dirt*(.50+.22*_Sick));
                #ifdef UNITY_COLORSPACE_GAMMA
                c=LinearToGammaSpace(c); dark=LinearToGammaSpace(dark);
                #endif
                return half4(lerp(dark,c,vein),a*f.color.a*seen);
            }
            ENDCG
        }
    }
}
