Shader "MemoriasTecidas/Acabamento/Faisca"
{
    // Faísca de fogueira: um ponto redondo e macio, na cor de cada partícula, somado à luz da cena (brilha sem escurecer).
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct A{float4 pos:POSITION;float4 cor:COLOR;float2 uv:TEXCOORD0;};
            struct V{float4 pos:SV_POSITION;float4 cor:COLOR;float2 uv:TEXCOORD0;};
            V vert(A a){V o;o.pos=UnityObjectToClipPos(a.pos);o.cor=a.cor;o.uv=a.uv;return o;}
            float4 frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float d=dot(p,p);
                float miolo=1-smoothstep(0,.18,d);
                float halo=1-smoothstep(.05,1,d);
                float3 cor=lerp(i.cor.rgb,float3(1,.97,.85),miolo*.7);
                return float4(cor,(halo*.55+miolo*.45)*i.cor.a);
            }
            ENDCG
        }
    }
}
