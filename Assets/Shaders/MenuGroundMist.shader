Shader "GreenGatekeeper/Menu/Ground Mist"
{
    Properties { _Opacity ("Mist opacity", Range(0,1)) = 0.42 _Center ("Mist center XZ", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MenuCloudNoise.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
                float4 _Center;
            CBUFFER_END
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz - _Center.xy;
                float2 drift = float2(-0.09,0.04) * _Time.y;
                float n = MenuClouds((p + drift) * float2(0.15,0.29) + i.positionWS.y * 3.6);
                float edge = 1.0 - smoothstep(12.0,21.0,length(p));
                float nearFade = smoothstep(1.0,3.5,distance(i.positionWS,_WorldSpaceCameraPos));
                float alpha = _Opacity * smoothstep(0.26,0.72,n) * edge * nearFade;
                return half4(0.44,0.43,0.39,alpha);
            }
            ENDHLSL
        }
    }
}
