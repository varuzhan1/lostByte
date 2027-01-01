// The skin of a creature made after a real one: measured roughness, thin parts that let light through, dark folds, fine hairs that catch the light
// at the edge, wet sores. No drawn outline near the eye. Everything else is as in OrbitInsect.
Shader "Orbit/Beast"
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
        _Alive ("B of the mask is the glow of the virus", Float) = 0
        _Flare ("How bright it glows now", Float) = 1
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
        #include "RoomLight.cginc"
        #include "RoomLens.cginc"
        half4 _Tint; float _Veil; float4 _Cut;
        half4 _Room;      // brightness and colour of the real room, set by the game every frame
        float _Size, _Dull, _Alive, _Flare;
        // A rare mutation, 1 to 5: swollen, slim, armoured, poisonous, glowing. It changes the body itself, on every species alike.
        float _Twist;
        float Dot(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.545); }
        float Hill(float2 p) { float2 i=floor(p),f=frac(p); f=f*f*(3-2*f); return lerp(lerp(Dot(i),Dot(i+float2(1,0)),f.x),lerp(Dot(i+float2(0,1)),Dot(i+1),f.x),f.y); }
        // Distance to the nearest middle and to the border of a cell, and its number.
        float3 Cell(float2 p)
        {
            float2 i=floor(p),f=frac(p); float a=9,b=9,id=0;
            for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
            {
                float2 g=float2(x,y); float k=Dot(i+g); float d=length(g+.5+.38*sin(6.283*float2(k,frac(k*7.31)))-f);
                if(d<a) { b=a; a=d; id=k; } else if(d<b) b=d;
            }
            return float3(a,b-a,id);
        }
        // Out of the skin, in parts of the length of the body: the same everywhere, so no seam opens.
        float4 Grown(float4 at,float3 n)
        {
            float k=_Twist<.5||_Twist>4.5?0:_Twist<1.5?.024:_Twist<2.5?0:_Twist<3.5?.013:.007;
            if(k<=0) return UnityObjectToClipPos(at);
            return mul(UNITY_MATRIX_VP,float4(mul(unity_ObjectToWorld,at).xyz+UnityObjectToWorldNormal(n)*k*_Size,1));
        }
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
            // Before a real camera a drawn outline is wrong: it goes, or stays as a faint one round a small fly.
            Cull Front ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            float _Edge;
            struct Rim { float4 clip : SV_POSITION; float side : TEXCOORD0; float4 screen : TEXCOORD1; };
            Rim vert(appdata_base v)
            {
                float4 clip=Grown(v.vertex,v.normal);
                float2 d=TransformViewToProjection(mul((float3x3)UNITY_MATRIX_IT_MV,v.normal).xy);
                d/=max(length(d),1e-4);
                // The share of the screen height that the body takes; 5 % is a fly across the room, 40 % is one at the hand.
                float seen=_Size*abs(UNITY_MATRIX_P._m11)*.5/max(.02,clip.w);
                float wide=lerp(1.45,.30,smoothstep(.04,.34,seen))*(1-smoothstep(.10,.22,seen))*lerp(.75,1,saturate(_Room.g*1.2-.2));
                clip.xy+=d*float2(_ScreenParams.y/_ScreenParams.x,1)*_Edge*wide*clip.w/460;
                Rim o; o.clip=clip; o.screen=ComputeScreenPos(clip); o.side=dot(_Cut,float4(mul(unity_ObjectToWorld,v.vertex).xyz,1)); return o;
            }
            half4 frag(Rim s):SV_Target { clip(s.side); Fade(s.clip,max(_Veil*.97,RoomHides(s.screen))); return half4(.02,.02,.022,1-_Lens.x); }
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
                o.clip=Grown(v.vertex,v.normal);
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
                half4 m=LensPicture(_Mask,s.uv);
                half3 relief=UnpackNormal(LensPicture(_BumpMap,s.uv));
                half3 n=normalize(s.t*relief.x+s.b*relief.y+s.n*relief.z)*(face<0?-1:1);
                half3 v=normalize(_WorldSpaceCameraPos-s.at);
                half3 paint=LensPicture(_MainTex,s.uv).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                paint=GammaToLinearSpace(paint);
                #endif
                paint=lerp(paint,(dot(paint,half3(.3,.5,.2))*2.6+.05)*_Tint.rgb*_Tint.rgb,_Tint.a);
                half3 shine=0;
                if(_Twist>.5)
                {
                    if(_Twist<1.5) { half k=smoothstep(.38,.72,Hill(s.uv*13)),v0=smoothstep(.09,.02,abs(Hill(s.uv*21)-.5)); paint=lerp(paint*.42,half3(.082,.014,.011),k*.8); paint*=1-v0*.6; m.a=lerp(m.a,.62,k); }
                    else if(_Twist<2.5) { half k=smoothstep(.05,.45,sin(s.uv.y*70+Hill(s.uv*7)*7)); paint=lerp(paint*.22,half3(.21,.20,.17),k*.55); m.a=lerp(m.a,.86,.7); }
                    else if(_Twist<3.5) { float3 c=Cell(s.uv*16); half k=smoothstep(.02,.16,c.y); paint=lerp(half3(.005,.005,.006),half3(.050,.057,.064)*(.6+.7*c.z),k); m.r=k*.6; m.a=k*.74; m.b*=.35; }
                    else if(_Twist<4.5) { float3 c=Cell(s.uv*22); half k=smoothstep(.40,.12,c.x)*step(.60,c.z); paint=lerp(half3(.020,.010,.026)+paint*.14,half3(.15,.20,.014),k); m.a=.86; m.b*=.4; shine=half3(.085,.13,.006)*k*(.55+.45*sin(_Time.y*3+c.z*40)); }
                    else { float3 c=Cell(s.uv*12); half k=smoothstep(.11,.015,c.y); paint*=.30; m.b=0; shine=half3(.22,.85,.62)*(k+.10*smoothstep(.5,0,c.x))*(.55+.45*sin(_Time.y*2.4-c.z*5)); }
                }
                half3 key=RoomKey(normalize(_WorldSpaceLightPos0.xyz+half3(-.31,.68,-.25)));
                half nv=saturate(dot(n,v)),nl=saturate(dot(n,key));
                half3 h=normalize(v+key),h2=normalize(v+half3(0,.35,0));
                half rough=max(.12,1-m.a),a=rough*rough,a2=a*a;
                // The hole of a pore or a fold: no light and no shine comes out of it.
                half ao=m.g,cave=saturate(ao*1.35-.12); ao*=ao;
                half3 base=paint; half wet=smoothstep(.62,.9,m.a);
                // A room: a light ceiling, darker walls with a window, a dim floor that takes the colour of the ground.
                half3 up=half3(.92,.96,1.02),wall=half3(.42,.40,.38),ground=half3(.17,.145,.12);
                half3 sky=RoomSeen(n.y>0?lerp(wall,up,n.y):lerp(wall,ground,-n.y),n,.94);
                // Light goes round a thin leg and comes out red-brown on the other side.
                half3 wrap=saturate((dot(n,key)+half3(.42,.22,.12))/(1+half3(.42,.22,.12)));
                half back=pow(saturate(dot(-v,normalize(key+n*.5))),3)*(1-m.a)*.35;
                half3 lit=base*(sky*ao*.95+wrap*wrap*1.75*lerp(ao,1,.35))+base*half3(1,.45,.25)*back;
                // The shine by its measured roughness.
                half d1=saturate(dot(n,h)),lh=saturate(dot(key,h)),q=d1*d1*(a2-1)+1;
                half g1=a2/max(1e-4,q*q)/max(.1,lh*lh*(rough*4+2));
                half3 f0=half3(.042,.040,.038);
                lit+=min(g1,9)*f0*nl*cave*1.6;
                half3 r=reflect(-v,n); half soft=lerp(.06,.9,rough);
                half pane=smoothstep(soft,-soft*.4,abs(r.x-.28)-.26)*smoothstep(soft,-soft*.4,abs(r.y-.52)-.24)*(1-rough*.75);
                half3 around=RoomSeen((r.y>0?lerp(wall*.75,up*.85,r.y):lerp(wall*.75,ground,-r.y))+pane*2.4,r,rough*.9);
                half fr=pow(1-nv,5); half3 f=f0+(max(1-rough,f0)-f0)*fr;
                lit+=around*f*cave*(1-_Dull);
                // Down on the skin: pale at the edge, only where it is rough and dry.
                lit+=(base*1.6+.012)*pow(1-nv,3)*rough*ao*sky*1.1*(1-wet);
                // An eye is a drop of black glass: a small bright window in it, also in the depth of its socket.
                half glass=smoothstep(.90,.95,m.a); lit+=glass*(pane*.55+smoothstep(.93,.985,dot(r,key))*.9+.05*saturate(r.y));
                lit*=_Room.rgb;
                // Matter under the thin skin of a sore glimmers, it is not a lamp.
                lit+=_Alive*m.b*_Flare*base*(.35+.5*nv);
                lit=lit/(1+max(0,max(lit.r,max(lit.g,lit.b))-.8)*.7);
                lit=LensSees(lit);
                #ifdef UNITY_COLORSPACE_GAMMA
                lit=LinearToGammaSpace(lit);
                #endif
                return half4(lit,LensMark());
            }
            ENDCG
        }
    }
}
