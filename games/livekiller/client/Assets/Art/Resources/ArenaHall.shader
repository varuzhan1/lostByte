// A virtual training hall for playing without the camera. Drawn from the position on the walls, without textures.
Shader "Arena/Hall" {
    Properties { _Level("Brightness",Float)=1 }
    SubShader {
        Tags { "Queue"="Background+10" "RenderType"="Opaque" }
        Pass {
            Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            half _Level;
            float4 _Size;
            struct Varying { float4 position : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; };
            Varying vert(appdata_base v) {
                Varying o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.p = v.vertex.xyz * _Size.xyz;
                o.n = -v.normal;
                return o;
            }
            // A line of the given half width every step metres, smooth at any distance.
            half seam(float x, float step, float width) {
                float d = abs(frac(x/step + .5) - .5) * step, w = fwidth(x) + 1e-4;
                return (1 - smoothstep(width, width + w, d)) * saturate(width * 3 / w);
            }
            half band(float x, float at, float width) { float w = fwidth(x) + 1e-4; return 1 - smoothstep(width, width + w, abs(x - at)); }
            fixed4 frag(Varying i) : SV_Target {
                float3 p = i.p, h = _Size.xyz * .5, e = h - abs(p);
                half floorPart = step(.5, i.n.y), roof = step(.5, -i.n.y), wall = 1 - floorPart - roof;
                float along = abs(i.n.x) > .5 ? p.z : p.x, y = p.y + h.y;
                // Light of the ceiling lamps falls on everything below them.
                half lamps = .5 + .5 * cos(p.z * 6.2832 / 5);
                half3 c = 0;
                half3 concrete = half3(.50,.52,.54) * (.93 + .07 * sin(p.x*1.7 + sin(p.z*1.3)*1.6));
                concrete = lerp(concrete, half3(.33,.35,.37), max(seam(p.x,1.6,.006), seam(p.z,1.6,.006)));
                half2 lane = half2(band(abs(p.x), 3.2, .05), 0);
                concrete = lerp(concrete, half3(.86,.50,.20), lane.x * .85);
                half shine = exp(-p.x*p.x*.10) * (.35 + .65 * lamps);
                c += floorPart * (concrete * (.72 + .22 * lamps) + shine * .13);
                half3 panel = lerp(half3(.60,.62,.64), half3(.40,.43,.47), step(y, 1.55));
                panel *= .96 + .05 * frac(sin(floor(along/1.6 + .5) * 12.99 + floor(y/1.55) * 78.2) * 43758.5);
                panel = lerp(panel, half3(.24,.26,.29), max(seam(along,1.6,.008), seam(y,1.55,.007)));
                half glow = exp(-abs(y - 3.1) * 2.4);
                panel = panel * (.78 + .13 * lamps + .10 * y / _Size.y) + half3(.10,.30,.34) * glow * .55;
                panel = lerp(panel, half3(.62,.95,1), band(y, 3.1, .035));
                c += wall * panel;
                half beam = seam(p.z, 5, .16) , tube = band(abs(p.x), 2.6, .16) * step(.18, abs(frac(p.z/5) - .5));
                half3 top = lerp(half3(.27,.29,.32), half3(.18,.19,.21), beam);
                c += roof * lerp(top, half3(1,.98,.94), tube);
                // Soft shadow in the corners.
                float3 q = lerp(e, 9, abs(i.n)); half corner = 1 - .38 * exp(-min(q.x, min(q.y, q.z)) * 1.9);
                c *= lerp(corner, 1, roof * tube);
                c = lerp(c, half3(.52,.56,.60), saturate(length(p.xz) / 60));
                return fixed4(c * _Level, 1);
            }
            ENDCG
        }
    }
}
