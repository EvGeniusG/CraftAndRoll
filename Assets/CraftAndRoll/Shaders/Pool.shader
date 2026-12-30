Shader "CraftAndRoll/Pool"
{
    Properties
    {
        _Boat("Wake",Vector) = (0,0,0,0)
        _Seconds("Simulation time",Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            // S and L are measured in curvilinear course coordinates so the
            // waves, current and wake stay tangent to the bends of the pool.
            float4 _Boat;
            float _Seconds;
            struct Input { float4 vertex : POSITION; float3 pool : TEXCOORD0; };
            struct Output { float4 vertex : SV_POSITION; float3 pool : TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                float2 q = v.pool.xy;
                float d = length(q-_Boat.xy), t = _Seconds;
                float4 p = v.vertex;
                p.y += .04*sin(1.48*q.x+t*2.7+.3*q.y)+.015*sin(q.y*2.7+t*3.1);
                p.y += _Boat.z*.08*sin(d*5.5-t*7)*exp(-.47*d);
                o.vertex = UnityObjectToClipPos(p);
                o.pool = v.pool;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float t = _Seconds;
                float2 st = i.pool.xy;
                st.x += i.pool.z*.19*t;
                half stripe = sin(st.x*.592+t*.91)+sin(st.y*2.14+t*.82);
                half sheen = sin(st.x*2.35+sin(st.y*2.2+t))+.48*cos(st.y*4.86+t*2.71);
                half shine = smoothstep(.88,1.15,sheen)*.19+smoothstep(1.34,1.4,sheen)*.29;
                float2 d = i.pool.xy-_Boat.xy;
                float trail = abs(abs(d.y)-(.88-.38*d.x));
                float r = length(d);
                half wake = _Boat.z*exp(-r*.267)*max(
                    (1-smoothstep(0,.347,trail))*smoothstep(-.17,.49,-d.x)*(.75+.25*cos(7*d.x+t*8)),
                    smoothstep(.72,1,sin(r*4.2-t*5))*.32);
                half lane = 1-smoothstep(.016,.038,abs(abs(i.pool.y)-1.56));
                lane *= smoothstep(.58,.68,cos(i.pool.x*2.61));
                half3 rgb = lerp(half3(.054,.403,.593),half3(.052,.798,.815),.51+.179*stripe+.095*sheen);
                half edge = smoothstep(4.966,5.25,abs(i.pool.y));
                rgb = lerp(rgb,half3(.94,1,.989),saturate(shine+wake*1.29+edge*.43+lane*.48));
                return half4(rgb,.714+.176*shine+.109*wake);
            }
            ENDCG
        }
    }
    Fallback Off
}
