Shader "Zombie Survival/District Sign Text"
{
    Properties { _MainTex ("Font atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, fixed4 color : COLOR)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.color = color;
                output.uv = uv;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                color.a *= tex2D(_MainTex, input.uv).a;
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDHLSL
        }
    }
}
