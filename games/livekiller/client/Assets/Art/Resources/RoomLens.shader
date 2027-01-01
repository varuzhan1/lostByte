// The last step of the picture of the room: only where a creature has left its mark the points are mixed over the size of a point of the video,
// along the slide of a quick turn too, and get its noise. The weapon and the buttons are drawn later and stay sharp.
Shader "Orbit/Lens"
{
    SubShader
    {
        Tags { "Queue"="Transparent+400" "RenderType"="Transparent" "IgnoreProjector"="True" }
        GrabPass { "_LensFrame" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomLens.cginc"
            sampler2D _LensFrame; float4 _LensRect;      // the part of the screen with creatures, from 0 to 1
            struct V { float4 at : SV_POSITION; float4 grab : TEXCOORD0; float2 slide : TEXCOORD1; };
            V vert(float4 v : POSITION)
            {
                float s=_ProjectionParams.x; float2 p=lerp(_LensRect.xy,_LensRect.zw,v.xy)*2-1; V o; o.at=float4(p.x,p.y*s,.5,1);
                o.grab=ComputeGrabScreenPos(o.at); o.slide=ComputeGrabScreenPos(o.at+float4(_LensMore.z*2,_LensMore.w*2*s,0,0)).xy-o.grab.xy; return o;
            }
            float Dot(float2 p) { return frac(sin(dot(p,float2(12.9898,78.233)))*43758.5453); }
            // Noise in spots of the size of a point of the video, not of the screen; the colour differs a little over larger ones, as after the compression.
            half3 Noise(float2 at)
            {
                float2 p=at/max(1,_Lens.w)+_LensMore.y*float2(37.7,17.3),i=floor(p),f=frac(p); f=f*f*(3-2*f);
                half a=lerp(lerp(Dot(i),Dot(i+float2(1,0)),f.x),lerp(Dot(i+float2(0,1)),Dot(i+1),f.x),f.y)-.5;
                float2 q=floor(p*.25); half b=Dot(q+3.1)-.5,c=Dot(q+9.7)-.5; return a+half3(b,-.35*(b+c),c)*.45;
            }
            static const float3 ring[13]={float3(0,0,0),float3(.42,.18,-.46),float3(-.18,.42,.38),float3(-.42,-.18,-.31),float3(.18,-.42,.23),
                float3(.95,-.30,-.15),float3(.46,.89,.08),float3(-.60,.80,.50),float3(-1,.05,-.04),float3(-.55,-.84,-.50),float3(.30,-.95,.42),float3(.88,.48,-.23),float3(-.88,.45,.15)};
            half4 frag(V s) : SV_Target
            {
                float2 uv=s.grab.xy/s.grab.w,r=_Lens.w*.72/_ScreenParams.xy; half4 all=0;
                for(int k=0;k<13;k++) all+=tex2Dlod(_LensFrame,float4(uv+ring[k].xy*r+s.slide*ring[k].z,0,0))*(k<5?1:.55);
                all/=5+8*.55; half part=saturate(1-all.a); clip(part-.004);
                half grey=dot(all.rgb,half3(.3,.59,.11));
                all.rgb+=Noise(s.at.xy)*_Lens.y*(1.15-.7*grey)*part;
                return half4(saturate(all.rgb),smoothstep(0,.10,part));
            }
            ENDCG
        }
    }
}
