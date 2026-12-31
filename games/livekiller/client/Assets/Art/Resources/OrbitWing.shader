// Wings: a thin film with veins, a faint play of colours and a glint. The same shader draws the blur of a beating wing.
Shader "Orbit/Wing"
{
    Properties { _MainTex ("Film", 2D) = "white" {} _Veil ("Hidden part", Range(0,1)) = 0 }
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
            sampler2D _MainTex; float _Veil; half4 _Room;
            struct Film
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 n : TEXCOORD1;
                half3 v : TEXCOORD2;
                float4 screen : TEXCOORD3;
            };
            Film vert(appdata_base v)
            {
                Film o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy; o.screen=ComputeScreenPos(o.pos);
                o.n=UnityObjectToWorldNormal(v.normal);
                o.v=WorldSpaceViewDir(v.vertex);
                return o;
            }
            half4 frag(Film f):SV_Target
            {
                half seen=1-RoomHides(f.screen);
                half3 v=normalize(f.v),n=normalize(f.n);
                if(f.uv.x>1)
                {
                    // The fan of the beat: densest where the wing turns back, nothing at the root.
                    half s=f.uv.x-1,b=f.uv.y;
                    half ends=exp(-b*9)+exp(-(1-b)*9);
                    half a=(.050+.085*ends)*smoothstep(0,.22,s)*(1-smoothstep(.80,1,s))*smoothstep(0,.05,b)*smoothstep(0,.05,1-b)*(1-_Veil*.9)*seen;
                    return half4(tex2Dlod(_MainTex,float4(.72,.5,0,3)).rgb*1.15*_Room.rgb,a);
                }
                half4 c=tex2D(_MainTex,f.uv);
                c.a*=f.uv.x>.5?.42:1;
                half nv=abs(dot(n,v));
                half still=step(f.uv.x,.5);
                half3 play=.5+.5*cos(6.283*(nv*1.4+f.uv.y*1.3+half3(0,.33,.67)));
                half glint=pow(saturate(abs(dot(n,normalize(v+RoomKey(half3(-.309,.928,-.206)))))),24)*still;
                c.rgb=lerp(c.rgb,c.rgb*.6+play*.5,.18*still)+glint*.35;
                // The room is seen in the film where the eye looks along it.
                half edge=pow(1-nv,3)*still; c.rgb+=RoomSeen(half3(.42,.45,.47),reflect(-v,n),.35)*edge*.30;
                c.rgb*=_Room.rgb;
                c.a=saturate(c.a+c.a*(1-nv)*.5+glint*.22*step(.02,c.a))*(1-_Veil*.9)*seen;
                return c;
            }
            ENDCG
        }
    }
}
