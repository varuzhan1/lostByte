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
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf StandardSpecular finalcolor:show noshadow noforwardadd nolightmap nodynlightmap nodirlightmap nofog nometa exclude_path:deferred exclude_path:prepass
        sampler2D _MainTex, _BumpMap, _Mask;
        half _Exposure, _Dim;
        struct Input { float2 uv_MainTex; };
        void surf(Input i, inout SurfaceOutputStandardSpecular o)
        {
            fixed4 m=tex2D(_Mask,i.uv_MainTex);
            half3 paint=tex2D(_MainTex,i.uv_MainTex).rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
            paint=GammaToLinearSpace(paint);
            #endif
            o.Albedo=paint*(1-m.r);
            // In gamma space Unity widens the highlight of rough surfaces, so cloth and rubber would look grey.
            o.Specular=lerp(half3(.04,.04,.04)*lerp(.08,1,m.a),paint,m.r);
            o.Normal=UnpackNormal(tex2D(_BumpMap,i.uv_MainTex));
            o.Occlusion=m.g;
            o.Smoothness=m.a;
        }
        void show(Input i, SurfaceOutputStandardSpecular o, inout half4 c)
        {
            half3 light=c.rgb*_Exposure*_Dim;
            light=light*(1+light*.12)/(1+light*.42);      // bright spots roll off instead of burning out
            #ifdef UNITY_COLORSPACE_GAMMA
            light=LinearToGammaSpace(light);
            #endif
            c=half4(light,1);
        }
        ENDCG
    }
}
