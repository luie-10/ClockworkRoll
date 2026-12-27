// 맞물림 무대의 3D 주사위 (RollingDie). 어두운 법랑 면 + 황동 모서리.
//   - 정점 색 r: 0 = 숫자가 박힌 면, 1 = 깎인 모서리(쇠)
//   - 빛은 화면에 고정된 가짜 조명 하나 → 어느 무대에서도 똑같이 또렷하다 (구르는 동안 면마다 밝기가 바뀌어 입체로 보인다)
//   - 볼록한 입체라 뒷면만 빼면 깊이 없이도 제대로 그려진다 → ZTest Always (건물에 가리지 않게)
// RollingDie가 Resources.Load로 불러 쓴다.
Shader "ClockworkRoll/StageDie"
{
    Properties
    {
        _FaceColor ("면", Color) = (0.1, 0.1, 0.13, 1)
        _LineColor ("면의 테두리 줄 (주사위 종류 색)", Color) = (1, 0.8, 0.3, 1)
        _MetalColor ("모서리 쇠", Color) = (0.85, 0.62, 0.3, 1)
        _Flash ("번쩍임", Range(0, 1)) = 0
        _Dim ("흐려짐", Range(0, 1)) = 0
        _Alpha ("투명도", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _FaceColor, _LineColor, _MetalColor;
            half _Flash, _Dim, _Alpha;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; fixed metal : TEXCOORD2; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = normalize(mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal)));
                o.uv = v.uv;
                o.metal = v.color.r;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 l = normalize(float3(-0.45, 0.8, 0.55));
                float3 h = normalize(l + float3(0, 0, 1));
                half diff = saturate(dot(n, l));
                half spec = pow(saturate(dot(n, h)), 28);

                // 면: 가운데가 살짝 밝은 법랑, 가장자리에 종류 색 줄
                float2 p = abs(i.uv);                          // 0 = 가운데, 1 = 가장자리
                float2 q = max(p - 0.62, 0);
                float d = length(q) + max(p.x, p.y) * 0.0001;  // 모서리가 둥근 네모까지의 거리
                float w = fwidth(d) + 0.0001;
                half lineMask = smoothstep(0.13 - w, 0.13 + w, d) * (1 - smoothstep(0.2 - w, 0.2 + w, d));
                half3 face = _FaceColor.rgb * (0.55 + 0.95 * diff) * (1.25 - 0.45 * dot(p, p) * 0.5);
                face += spec * 0.22;
                face = lerp(face, _LineColor.rgb * (0.55 + 0.75 * diff), lineMask * 0.95);

                // 쇠: 색보다 밝기 차이로. 밝은 띠 바로 옆에 어두운 띠
                half band = smoothstep(0.1, 0.55, n.y) - 0.55 * smoothstep(-0.15, -0.6, n.y);
                half3 metal = _MetalColor.rgb * (0.38 + 0.62 * diff + 0.35 * band) + spec * 0.75;

                half3 c = lerp(face, metal, i.metal);
                c = lerp(c, dot(c, half3(0.3, 0.59, 0.11)) * half3(0.55, 0.55, 0.6), _Dim);
                c = lerp(c, half3(1.6, 1.5, 1.3), _Flash);
                return half4(c, _Alpha);
            }
            ENDCG
        }
    }
}
