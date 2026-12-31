Shader "Hidden/MixedSpace/ComposeEye"
{
    SubShader
    {
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MSLayer;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings o;
                float2 p = float2((vertexID << 1) & 2, vertexID & 2);
                o.position = float4(p * 2.0 - 1.0, 0, 1);
                o.uv = p;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half coverage = tex2D(_MSLayer, input.uv).a;
                return half4(1, 1, 1, coverage);
            }
            ENDHLSL
        }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ClearVert
            #pragma fragment ClearFrag
            float4 ClearVert(uint id : SV_VertexID) : SV_POSITION
            {
                float2 p = float2((id << 1) & 2, id & 2);
                return float4(p * 2.0 - 1.0, 0, 1);
            }
            half4 ClearFrag() : SV_Target { return half4(0,0,0,0); }
            ENDHLSL
        }
    }
    Fallback Off
}
