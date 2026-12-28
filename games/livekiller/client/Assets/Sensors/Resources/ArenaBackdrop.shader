Shader "Arena/Backdrop" {
    Properties { _MainTex("Camera",2D)="black" {} }
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Pass {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Crop;
            float _Flip;
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varying vert(appdata_base input) {
                Varying o;
                o.position = UnityObjectToClipPos(input.vertex);
                float2 p = (input.texcoord.xy - 0.5) * _Crop.xy;
                o.uv = float2(dot(p, float2(_Crop.z, -_Crop.w)), dot(p, _Crop.wz) * _Flip) + 0.5;
                return o;
            }
            fixed4 frag(Varying i) : SV_Target { return fixed4(tex2D(_MainTex,i.uv).rgb,1); }
            ENDCG
        }
    }
}
