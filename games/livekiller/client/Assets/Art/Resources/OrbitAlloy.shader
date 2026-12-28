Shader "Orbit/Alloy"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            struct Surface
            {
                float4 clip : SV_POSITION;
                half3 normal : TEXCOORD0;
                half3 eye : TEXCOORD1;
                float3 model : TEXCOORD2;
                fixed4 color : COLOR;
            };
            Surface vert(appdata_full v)
            {
                Surface o;
                o.clip=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.eye=WorldSpaceViewDir(v.vertex);
                o.model=v.vertex.xyz;
                o.color=v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.color.rgb=GammaToLinearSpace(o.color.rgb);
                #endif
                return o;
            }
            half4 frag(Surface s) : SV_Target
            {
                half3 n=normalize(s.normal), v=normalize(s.eye);
                half3 key=normalize(_WorldSpaceLightPos0.xyz+half3(-.31,.68,-.25));
                half3 h=normalize(v+key);
                half nv=saturate(dot(n,v));
                half nl=saturate(dot(n,key));
                half nh=saturate(dot(n,h));
                half gloss=s.color.a;
                half metal=saturate(gloss*1.9-.41);
                half emissive=step(.9,gloss);
                half3 pigment=s.color.rgb;
                half3 hemi=lerp(half3(.14,.17,.23),half3(.63,.76,.88),n.y*.5+.5);
                half3 direct=lerp(half3(1,.87,.74),_LightColor0.rgb,.55);
                half3 reflection=reflect(-v,n);
                half strip=smoothstep(.83,.88,abs(reflection.y));
                half rim=pow(1-nv,3);
                half3 spec=lerp(half3(.05,.07,.09),pigment,metal);
                half shine=pow(nh,lerp(12,93,gloss));
                half3 lit=pigment*(hemi+.81*direct*nl)*(1-.42*metal)
                        + spec*(shine*direct*3+strip*.65)
                        + rim*half3(.21,.39,.51)*(gloss+.15);
                // Fine brushed highlights are object-locked and fade with distance.
                float brush=dot(s.model,float3(.53,1.2,.06));
                float damp=saturate(1-fwidth(brush));
                lit+=.016*metal*damp*sin(brush);
                half3 energy=pigment*(1.24+.07*sin(_Time.y*4))+.32*pow(nv,4);
                return half4(lerp(lit,energy,emissive),1);
            }
            ENDCG
        }
    }
}
