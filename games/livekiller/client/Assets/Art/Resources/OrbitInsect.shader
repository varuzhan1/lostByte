// Flies: pictures of colour, relief and finish, lit like the weapon but with a lamp at the eye, so a dark fly keeps its shape in a dark room.
// The dark outline is wide on a far small fly and almost gone on a near one; in a dark room the pale rim takes over from it:
// the fly is seen on a white wall and on a black sofa.
Shader "Orbit/Insect"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "grey" {}
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        [NoScaleOffset] _Mask ("R metal, G shade, B colour shift, A smooth", 2D) = "black" {}
        _Edge ("Outline", Float) = 1
        _Tint ("Colour of a rare kind, A how much", Color) = (1,1,1,0)
        _Veil ("Hidden part", Range(0,1)) = 0
        [HideInInspector] _Size ("Length of the body, m", Float) = .13
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Dull ("A nest that falls apart has no shine", Range(0,1)) = 0
        _Cut ("Surface that hides what is behind it", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" }
        CGINCLUDE
        #pragma target 3.0
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "RoomDepth.cginc"
        half4 _Tint; float _Veil; float4 _Cut;
        half4 _Room;      // brightness and colour of the real room, set by the game every frame
        float _Size, _Dull;
        // Soft change of the level of detail: a part of the pixels belongs to the old model, the rest to the new one.
        void Fade(float4 pos,float hidden)
        {
            float n=frac(52.9829*frac(dot(pos.xy,float2(.06711056,.00583715))));
            clip(n-hidden);
            #ifdef LOD_FADE_CROSSFADE
            clip(unity_LODFade.x-n*(unity_LODFade.x>0?1:-1));
            #endif
        }
        ENDCG
        Pass
        {
            Cull Front ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            float _Edge;
            struct Rim { float4 clip : SV_POSITION; float side : TEXCOORD0; float4 screen : TEXCOORD1; };
            Rim vert(appdata_base v)
            {
                float4 clip=UnityObjectToClipPos(v.vertex);
                float2 d=TransformViewToProjection(mul((float3x3)UNITY_MATRIX_IT_MV,v.normal).xy);
                d/=max(length(d),1e-4);
                // The share of the screen height that the body takes; 5 % is a fly across the room, 40 % is one at the hand.
                float seen=_Size*abs(UNITY_MATRIX_P._m11)*.5/max(.02,clip.w);
                float wide=lerp(1.45,.30,smoothstep(.04,.34,seen))*lerp(.75,1,saturate(_Room.g*1.2-.2));
                clip.xy+=d*float2(_ScreenParams.y/_ScreenParams.x,1)*_Edge*wide*clip.w/460;
                Rim o; o.clip=clip; o.screen=ComputeScreenPos(clip); o.side=dot(_Cut,float4(mul(unity_ObjectToWorld,v.vertex).xyz,1)); return o;
            }
            half4 frag(Rim s):SV_Target { clip(s.side); Fade(s.clip,max(_Veil*.97,RoomHides(s.screen))); return half4(.02,.02,.022,1); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            sampler2D _MainTex,_BumpMap,_Mask;
            struct Skin
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 t : TEXCOORD1;
                half3 b : TEXCOORD2;
                half3 n : TEXCOORD3;
                float3 at : TEXCOORD4;
                float4 screen : TEXCOORD5;
            };
            Skin vert(appdata_tan v)
            {
                Skin o;
                o.clip=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy; o.screen=ComputeScreenPos(o.clip);
                o.at=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.t=UnityObjectToWorldDir(v.tangent.xyz);
                o.b=cross(o.n,o.t)*v.tangent.w*unity_WorldTransformParams.w;
                return o;
            }
            half4 frag(Skin s,fixed face:VFACE):SV_Target
            {
                Fade(s.clip,max(_Veil*.88,RoomHides(s.screen)));
                clip(dot(_Cut,float4(s.at,1)));
                half4 m=tex2D(_Mask,s.uv);
                half3 relief=UnpackNormal(tex2D(_BumpMap,s.uv));
                half3 n=normalize(s.t*relief.x+s.b*relief.y+s.n*relief.z)*(face<0?-1:1);
                half3 v=normalize(_WorldSpaceCameraPos-s.at);
                half3 paint=tex2D(_MainTex,s.uv).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                paint=GammaToLinearSpace(paint);
                #endif
                paint=lerp(paint,(dot(paint,half3(.3,.5,.2))*2.6+.05)*_Tint.rgb*_Tint.rgb,_Tint.a);
                half3 key=normalize(_WorldSpaceLightPos0.xyz+half3(-.31,.68,-.25));
                half nv=saturate(dot(n,v)),nl=saturate(dot(n,key));
                half3 h=normalize(v+key),h2=normalize(v+half3(0,.35,0));
                half rough=max(.12,1-m.a),a=rough*rough,a2=a*a;
                // Metallic flies change their colour with the angle.
                half3 film=.5+.5*cos(6.283*(nv*.75+half3(.05,.38,.70)));
                half3 spec=lerp(half3(.045,.045,.045),paint*1.5,m.r);
                spec=lerp(spec,spec*(.45+1.2*film),m.b*.6);
                half3 fresnel=spec+(1-spec)*pow(1-nv,5)*(1-rough*.8);
                fresnel*=1-_Dull;      // flattened parts have edge normals and would turn white
                half3 sky=lerp(half3(.34,.32,.30),half3(.95,1.02,1.10),n.y*.5+.5)*m.g;
                half3 lit=paint*(1-m.r*.75)*(sky*.85+1.35*nl+.55*nv*m.g);
                half d1=saturate(dot(n,h)),d2=saturate(dot(n,h2));
                half g1=a2/max(1e-3,pow(d1*d1*(a2-1)+1,2)),g2=a2/max(1e-3,pow(d2*d2*(a2-1)+1,2));
                lit+=fresnel*(min(g1,14)*nl*.55+min(g2,8)*nv*.18);
                // The picture of a bright room in the shell: a window above, a pale wall around.
                half3 r=reflect(-v,n);
                half window=smoothstep(.42,.80,r.y)*smoothstep(rough*1.4,0,abs(r.x-.25)-.35);
                lit+=fresnel*m.g*(lerp(half3(.30,.28,.26),half3(.75,.82,.90),r.y*.5+.5)+window*1.6*(1-rough));
                lit*=_Room.rgb;
                // The pale rim does not get dark: a dark fly is still seen in a dark room.
                lit+=pow(1-saturate(abs(dot(normalize(s.n),v))),4)*half3(.13,.15,.17)*lerp(1.7,1,saturate(_Room.g*1.6-.6))*(1-_Dull);
                lit=lit/(1+max(0,max(lit.r,max(lit.g,lit.b))-.75)*.8);
                #ifdef UNITY_COLORSPACE_GAMMA
                lit=LinearToGammaSpace(lit);
                #endif
                return half4(lit,1);
            }
            ENDCG
        }
    }
}
