// UI shader for card illustrations: the sprite, with a slow drift of twinkling stars and an occasional diagonal glint on top.
// Written for WebGL 2 and mobile GPUs: one texture sample, no loops, no derivatives, no extra passes. Time is wrapped with
// frac() so float precision never degrades over a long session. The fade into the card body is in the mesh's vertex alpha.
// _CardMotionOff (global, default 0): set to 1 by Reduce Motion to freeze the stars and hide the glint.
Shader "StarCartel/UI/Card Illustration"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StarStrength ("Star Strength", Range(0, 1)) = 0.5
        _GlintStrength ("Glint Strength", Range(0, 1)) = 0.18

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float phase : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _StarStrength;
            float _GlintStrength;
            float _CardMotionOff;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                // Cards at different places on the screen glint at different moments. The phase is NOT wrapped here: a frac()
                // per vertex would be interpolated across the one mesh column where it wraps, and that column would sweep
                // its glint out of step with the rest of the card (a rectangular gap). It is wrapped per pixel, in frag().
                OUT.phase = mul(unity_ObjectToWorld, v.vertex).x * 0.0004;
                return OUT;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                float motion = 1.0 - _CardMotionOff;

                // Stars: a grid of cells, some holding a star, scrolling down by three whole cells every 60 seconds (a seamless loop).
                float loop = frac(_Time.y / 60.0) * motion;
                float2 grid = IN.texcoord * float2(22.0, 17.6);
                grid.y += loop * 3.0;
                float2 cell = floor(grid);
                float2 local = frac(grid);
                float seed = hash21(cell);
                float2 spot = float2(0.25 + 0.5 * frac(seed * 7.13), 0.25 + 0.5 * frac(seed * 3.71));
                float star = (seed > 0.9) ? saturate(1.0 - length(local - spot) * 7.0) : 0.0;
                float twinkle = 0.55 + 0.45 * sin(6.2831 * frac(_Time.y * (0.1 + 0.2 * seed) + seed * 9.0) * motion + seed * 20.0);
                // Stars show in the dark parts of the picture, not on top of bright ones.
                float dark = 1.0 - saturate(dot(color.rgb, float3(0.33, 0.33, 0.33)) * 1.6);
                color.rgb += star * twinkle * dark * _StarStrength;

                // Glint: a soft diagonal band that sweeps across once every 7 seconds and is off for the rest of the time.
                float sweep = frac(_Time.y / 7.0 + IN.phase) * 2.2 - 0.6;
                float across = IN.texcoord.x + IN.texcoord.y * 0.6;
                float band = saturate(1.0 - abs(across - sweep) / 0.16);
                color.rgb += band * band * _GlintStrength * motion * color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
