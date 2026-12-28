// Flies over the picture of a camera: brighter than the weapon and with a double outline, light inside and dark outside,
// so the shape is clear on a pale curtain and in a dark corner. The outline has the same width in pixels at any distance.
Shader "Orbit/Insect"
{
    Properties { _Edge ("Outline", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" }
        CGINCLUDE
        #pragma target 3.0
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        float _Edge;
        // The outline is wider on a high screen: 1 is about 1/600 of its height.
        float4 Hull(float4 vertex,float3 normal,float width)
        {
            float4 clip=UnityObjectToClipPos(vertex);
            float3 n=mul((float3x3)UNITY_MATRIX_IT_MV,normal);
            float2 d=TransformViewToProjection(n.xy);
            d/=max(length(d),1e-4);
            clip.xy+=d*float2(_ScreenParams.y/_ScreenParams.x,1)*width*_Edge*clip.w/300;
            return clip;
        }
        ENDCG
        Pass
        {
            Cull Front ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(appdata_base v):SV_POSITION { return Hull(v.vertex,v.normal,3.1); }
            half4 frag():SV_Target { return half4(.03,.03,.04,1); }
            ENDCG
        }
        Pass
        {
            Cull Front ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(appdata_base v):SV_POSITION { return Hull(v.vertex,v.normal,1.3); }
            half4 frag():SV_Target { return half4(1,.93,.72,1); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Surface
            {
                float4 clip : SV_POSITION;
                half3 normal : TEXCOORD0;
                half3 eye : TEXCOORD1;
                fixed4 color : COLOR;
            };
            Surface vert(appdata_full v)
            {
                Surface o;
                o.clip=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.eye=WorldSpaceViewDir(v.vertex);
                o.color=v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.color.rgb=GammaToLinearSpace(o.color.rgb);
                #endif
                return o;
            }
            half4 frag(Surface s):SV_Target
            {
                half3 n=normalize(s.normal),v=normalize(s.eye);
                half3 key=normalize(_WorldSpaceLightPos0.xyz+half3(-.31,.68,-.25));
                half nv=saturate(dot(n,v)),nl=saturate(dot(n,key)),nh=saturate(dot(n,normalize(v+key)));
                half gloss=s.color.a;
                half3 pigment=s.color.rgb;
                // A lamp at the eye keeps the side towards the player bright in a dark room too.
                half3 hemi=lerp(half3(.20,.22,.27),half3(.55,.62,.70),n.y*.5+.5);
                half3 lit=pigment*(hemi+.62*nl+.42*nv);
                // Rich colours: a pale fly is lost on a pale curtain.
                lit=max(0,lerp(dot(lit,half3(.3,.59,.11)),lit,1.3));
                half shine=pow(nh,lerp(14,90,gloss));
                lit+=lerp(half3(.10,.11,.13),pigment*1.4+.12,saturate(gloss*1.6-.3))*shine*1.7;
                half3 up=reflect(-v,n);
                lit+=smoothstep(.55,.95,up.y)*(pigment*.3+.02)*(gloss+.2);
                lit+=pow(1-nv,3)*half3(.30,.42,.50)*(gloss+.2);
                return half4(lit,1);
            }
            ENDCG
        }
    }
}
