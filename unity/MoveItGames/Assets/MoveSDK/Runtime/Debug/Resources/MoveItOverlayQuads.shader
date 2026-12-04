// The skeleton mirror's quads (MotionDebugOverlay: its background, the bones, the joints, the gesture lines, the lit
// edges) as one mesh drawn inside OnGUI, where IMGUI drew each as its own draw call (~35 a frame with someone in view,
// ~0.16 ms each of the box's render thread). The vertex colour comes out as it is given, as IMGUI's DrawTexture writes a
// GUI.color tint over its white texture, and blends the same way: the mirror looks as it did on the box (an sRGB screen
// that encodes what it's written) and in the editor (nothing encoded).
Shader "Hidden/MoveIt/OverlayQuads"
{
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return i.color;
            }
            ENDHLSL
        }
    }
}
