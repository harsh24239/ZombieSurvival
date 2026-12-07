Shader "Zombie Survival/District Dusk"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.35, 0.31, 0.29, 1)
        _Zenith ("Zenith", Color) = (0.085, 0.16, 0.25, 1)
        _Cloud ("Cloud shadow", Color) = (0.12, 0.17, 0.23, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Horizon, _Zenith, _Cloud;
            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.direction = vertex.xyz;
                return output;
            }

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float height = saturate(ray.y);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(0.0, 0.70, height));
                float2 cloud = ray.xz / (0.22 + height) * float2(4.0, 6.0) + float2(_Time.y * 0.013, 0.0);
                float cover = Noise(cloud) * 0.64 + Noise(cloud * 2.13) * 0.25 + Noise(cloud * 4.16) * 0.11;
                float cloudWeight = smoothstep(0.43, 0.78, cover) * smoothstep(0.018, 0.22, height);
                return half4(lerp(sky, _Cloud.rgb, cloudWeight * 0.78), 1.0);
            }
            ENDHLSL
        }
    }
}
