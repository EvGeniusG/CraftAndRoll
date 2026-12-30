Shader "CraftAndRoll/Veil"
{
    Properties
    {
        _MainTex("Image", 2D) = "white" {}
        _Tint("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Destination("Destination", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        _Solid("Uniform color", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull [_Cull]
            Blend SrcAlpha [_Destination]
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Tint;
            half _Solid;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = lerp(v.color,half4(1,1,1,1),_Solid) * _Tint;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return tex2D(_MainTex,i.uv)*i.color; }
            ENDCG
        }
    }
    Fallback Off
}
