Shader "CraftAndRoll/Workshop"
{
    Properties
    {
        _MainTex("Surface", 2D) = "white" {}
        _Coating("Texture on entire mesh", Range(0,1)) = 0
        _Tint("Tint", Color) = (1,1,1,1)
        _Accent("Selection", Color) = (1,0.65,0.17,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            // Mesh UV1 encodes the toy's finish. Grouping by texture instead of
            // finish keeps the small screws, trim and paint in one draw call.
            struct Surface {
                float4 vertex : POSITION;
                half3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 finish : TEXCOORD1;
            };
            struct Fragment {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 uv : TEXCOORD2;
                half3 albedo : COLOR0;
                SHADOW_COORDS(3)
            };
            sampler2D _MainTex;
            half _Coating;
            half4 _Tint, _Accent;
            float _RouteMist;
            half _Running;

            Fragment vert(Surface v)
            {
                Fragment o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = float3(v.uv,v.finish.x);
                o.albedo = v.color.rgb * _Tint.rgb;
                TRANSFER_SHADOW(o)
                return o;
            }

            half3 highlight(half3 light, half3 normal, half3 eye, half power, half3 specular)
            {
                half nl = saturate(dot(normal, light));
                half nh = saturate(dot(normal, normalize(light + eye)));
                return specular * (pow(nh, power) * nl * ((power+2.0h)*0.039789h));
            }

            half4 frag(Fragment i) : SV_Target
            {
                half finish = i.uv.z;
                half wood = saturate(1.0h - abs(finish-1.0h));
                half enamel = saturate(1.0h - abs(finish-2.0h));
                half brass = saturate(1.0h - abs(finish-3.0h));
                half rubber = saturate(1.0h - abs(finish-4.0h));
                half lit = saturate(1.0h - abs(finish-5.0h));
                half diffuseOnly = step(5.5h,finish);
                half3 sampleRGB = tex2D(_MainTex,i.uv.xy).rgb;
                half3 paint = GammaToLinearSpace(i.albedo * lerp(1.0h, sampleRGB, max(_Coating,wood)));
                half3 n = normalize(i.normal);
                float3 toViewer = _WorldSpaceCameraPos.xyz - i.world;
                half3 eye = normalize(lerp(normalize(toViewer),UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
                half3 key = normalize(_WorldSpaceLightPos0.xyz);
                half3 rim = normalize(half3(1.4h,4.0h,4.4h));
                half3 fill = normalize(half3(5.0h,1.4h,-3.6h));
                half3 warm = half3(1,0.795,0.503)*lerp(2.54h,2.04h,_Running)*SHADOW_ATTENUATION(i);
                half3 cool = half3(0.434,0.791,1)*lerp(2.83h,2.07h,_Running);
                half3 front = half3(0.63,0.524,0.477);
                half3 ambient = lerp(half3(0.96,0.475,0.342),half3(1,0.888,0.783),n.y*0.5h+0.5h);
                ambient *= lerp(0.79h,0.93h,_Running);
                ambient += lerp(half3(0.135,0.064,0.047),half3(0.32,0.32,0.367),saturate(n.y));
                half3 irradiance = ambient + warm*saturate(dot(n,key)) + cool*saturate(dot(n,rim)) + front*saturate(dot(n,fill));
                half metal = brass*0.64h + enamel*0.14h;
                half3 rgb = paint*(1.0h-metal)*irradiance*0.31831h;
                half power = 19.0h + enamel*115.0h + brass*152.0h - rubber*13.0h;
                half3 reflectance = lerp(0.04h,paint,metal)*(1.0h-0.8h*rubber);
                half3 gloss = highlight(key,n,eye,power,reflectance)*warm
                            + highlight(rim,n,eye,power,reflectance)*cool
                            + highlight(fill,n,eye,power,reflectance)*front;
                half3 reflection = reflect(-eye,n);
                half fresnel = pow(1.0h-saturate(dot(eye,n)),4.0h);
                half window = smoothstep(0.55h,0.8h,reflection.y);
                gloss += (reflectance + fresnel*0.105h) * (0.117h+window*(0.255h+0.38h*metal));
                rgb += gloss*(1.0h-diffuseOnly);
                rgb = lerp(rgb,paint,lit);
                rgb = lerp(rgb,GammaToLinearSpace(_Accent.rgb),_Accent.a*(0.45h+0.55h*fresnel));
                float density = _RouteMist * length(toViewer);
                half3 color = lerp(half3(0.196,0.161,0.251),LinearToGammaSpace(rgb),exp(-density*density));
                return half4(color,1);
            }
            ENDCG
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct ShadowVertex { V2F_SHADOW_CASTER; };
            ShadowVertex shadowVert(appdata_base v)
            {
                ShadowVertex o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(ShadowVertex i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback Off
}
