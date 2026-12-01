Shader "GreenGatekeeper/Menu/Overcast Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MenuCloudNoise.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 skyDirection : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.skyDirection = position.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.skyDirection);
                float2 uv = dir.xz / (0.18 + max(0.0, dir.y));
                float n = MenuClouds(uv * 2.4 + float2(_Time.y * 0.018, 3.7));
                float3 cloud = lerp(float3(0.024,0.024,0.023), float3(0.19,0.18,0.16), smoothstep(0.22,0.80,n));
                // Distant clouds remain visible through haze even directly overhead.
                float elevation = smoothstep(-0.04, 0.25, dir.y);
                float haze = lerp(0.82, 0.47, elevation) + (n - 0.5) * 0.15;
                return half4(lerp(cloud, unity_FogColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
