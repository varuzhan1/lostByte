// The hands of the player: skin, gloves and the sleeve. Mask: R occlusion, G roughness, B light through thin skin or the fuzz of cloth.
// Vertex colour: R shade of the pistol grip, G shade of a free hand, A which hand. The light is the same as in Arms/Surface.
Shader "Arms/Hands"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Mask ("Mask", 2D) = "white" {}
        _Kind ("0 skin, 1 glove, 2 sleeve", Float) = 0
        _Exposure ("Exposure", Float) = 1.7
        _Free ("Free hands: right, left", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Hand vertex:vert finalcolor:show noshadow noforwardadd nolightmap nodynlightmap nodirlightmap nofog nometa exclude_path:deferred exclude_path:prepass
        #include "UnityPBSLighting.cginc"
        sampler2D _MainTex, _BumpMap, _Mask;
        half _Kind, _Exposure;
        half4 _Free, _Room;
        struct Input { float2 uv_MainTex; half shade; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.shade=lerp(v.color.r,v.color.g,v.color.a>.5?_Free.y:_Free.x);
        }
        // Red light goes further under the skin than blue: a soft warm edge of the shade.
        half4 LightingHand(SurfaceOutputStandardSpecular s, half3 view, UnityGI gi)
        {
            half4 c=LightingStandardSpecular(s,view,gi);
            half n=dot(s.Normal,gi.light.dir);
            half3 w=half3(.26,.13,.08)*(_Kind<.5?1:0);
            c.rgb+=s.Albedo*gi.light.color*(saturate((n+w)/(1+w))-saturate(n));
            return c;
        }
        void LightingHand_GI(SurfaceOutputStandardSpecular s, UnityGIInput data, inout UnityGI gi) { LightingStandardSpecular_GI(s,data,gi); }
        void surf(Input i, inout SurfaceOutputStandardSpecular o)
        {
            if(_Kind>1.5)
            {
                // Dark twill, drawn without a picture; far away the threads melt together.
                float2 q=i.uv_MainTex*float2(17,14);
                half f=saturate(1.2-max(fwidth(q.x),fwidth(q.y))*1.6), a=sin((q.x+q.y)*6.283), b=sin(q.x*12.566);
                o.Albedo=half3(.013,.0125,.0135)*(1+.3*a*f)*lerp(.65,1.2,i.shade);
                o.Specular=.035;
                o.Smoothness=.16;
                o.Normal=normalize(half3(b*f*.08,a*f*.10,1));
                o.Occlusion=i.shade;
                return;
            }
            half3 colour=tex2D(_MainTex,i.uv_MainTex).rgb, m=tex2D(_Mask,i.uv_MainTex).rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
            colour=GammaToLinearSpace(colour);
            #endif
            half shade=i.shade*(_Kind<.5?lerp(.35,1,m.r):m.r);
            o.Albedo=_Kind<.5?colour*half3(.90,.80,.70):colour;
            o.Specular=_Kind<.5?.028:.04;
            o.Smoothness=(1-m.g)*(_Kind<.5?.92:.85);
            half3 n=UnpackNormal(tex2D(_BumpMap,i.uv_MainTex));
            o.Normal=n;
            o.Occlusion=shade;
        }
        void show(Input i, SurfaceOutputStandardSpecular o, inout half4 c)
        {
            // Light that comes back out of the skin keeps the deep places red instead of grey.
            half3 deep=_Kind<.5?pow(max(o.Occlusion,.03),half3(.36,.54,.60)):sqrt(o.Occlusion);
            half3 light=c.rgb*deep*_Exposure*lerp(half3(1,1,1),_Room.rgb,.85);
            light=max(light,c.rgb*deep*_Exposure*.52);
            light=light*(1+light*.12)/(1+light*.42);
            #ifdef UNITY_COLORSPACE_GAMMA
            light=LinearToGammaSpace(light);
            #endif
            c=half4(light,1);
        }
        ENDCG
    }
}
