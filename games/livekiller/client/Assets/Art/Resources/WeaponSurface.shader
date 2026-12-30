// Weapons and gloves: colour, normal and mask (R metal, G occlusion, B unused, A smoothness).
// The project works in gamma space. Metal needs linear light, so the colour is converted here before and after the light.
// Reflections come from a drawn studio (Rig.Studio), not from the room.
Shader "Arms/Surface"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Mask ("Mask", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1.7
        _Dim ("Brightness", Float) = 1
        _InRoom ("How much the light of the real room changes it", Range(0,1)) = 1
        _Paint ("Paint, share", Vector) = (1,1,1,0)
        _Gloss ("Gloss of the paint", Float) = 0
        _Grain ("Size of the pattern", Float) = 30
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf StandardSpecular finalcolor:show noshadow noforwardadd nolightmap nodynlightmap nodirlightmap nofog nometa exclude_path:deferred exclude_path:prepass
        sampler2D _MainTex, _BumpMap, _Mask;
        half _Exposure, _Dim, _Gloss, _InRoom;
        half4 _Room;      // set by the game every frame, see Boss.cs; the menu keeps the light of the studio
        half4 _Paint;
        float _Grain;
        float dot2(float2 p) { return frac(sin(dot(p,float2(41.3,289.1)))*4375.85); }
        float cloud(float2 p)
        {
            float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
            return lerp(lerp(dot2(i),dot2(i+float2(1,0)),f.x),lerp(dot2(i+float2(0,1)),dot2(i+1),f.x),f.y);
        }
        struct Input { float2 uv_MainTex; };
        void surf(Input i, inout SurfaceOutputStandardSpecular o)
        {
            fixed4 m=tex2D(_Mask,i.uv_MainTex);
            half3 paint=tex2D(_MainTex,i.uv_MainTex).rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
            paint=GammaToLinearSpace(paint);
            #endif
            // A paint of the workshop: worn in patches, the relief and the dark parts of the original stay visible.
            if(_Paint.a>0)
            {
                half3 coat=_Paint.rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                coat=GammaToLinearSpace(coat);
                #endif
                half n=cloud(i.uv_MainTex*_Grain)*.65+cloud(i.uv_MainTex*_Grain*2.7+7)*.35;
                half light=dot(paint,half3(.3,.59,.11));
                half cover=_Paint.a*smoothstep(.22,.46,n);
                paint=lerp(paint,coat*(.35+1.5*sqrt(light))*(.8+.4*n),cover);
                m.a=saturate(m.a+_Gloss*cover);
                m.r=lerp(m.r,m.r*.6,cover*step(_Gloss,0));
            }
            o.Albedo=paint*(1-m.r);
            // In gamma space Unity widens the highlight of rough surfaces, so cloth and rubber would look grey.
            o.Specular=lerp(half3(.04,.04,.04)*lerp(.08,1,m.a),paint,m.r);
            o.Normal=UnpackNormal(tex2D(_BumpMap,i.uv_MainTex));
            o.Occlusion=m.g;
            o.Smoothness=m.a;
        }
        void show(Input i, SurfaceOutputStandardSpecular o, inout half4 c)
        {
            // In the hands of the player the weapon stands in his room: darker and warmer with it, but never lost in the dark.
            half3 light=c.rgb*_Exposure*_Dim*lerp(half3(1,1,1),max(half3(.52,.52,.52),lerp(half3(1,1,1),_Room.rgb,.85)),_InRoom);
            light=light*(1+light*.12)/(1+light*.42);      // bright spots roll off instead of burning out
            #ifdef UNITY_COLORSPACE_GAMMA
            light=LinearToGammaSpace(light);
            #endif
            c=half4(light,1);
        }
        ENDCG
    }
}
