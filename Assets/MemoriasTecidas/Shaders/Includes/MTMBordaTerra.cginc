#ifndef MTM_BORDA_TERRA_INCLUIDA
#define MTM_BORDA_TERRA_INCLUIDA
// Requer MTMIluminacao.cginc (MTMRuido).
float4 _MTM_BordaTerra,_MTM_BordaLados;
// Faixas de terra: em vez da emenda reta do retângulo, a terra se desfaz aos poucos no chão
// de baixo, com contorno irregular. Só nos lados livres (sem outra faixa encostada).
float MTMBordaTerra(float2 w)
{
    if(_MTM_BordaTerra.z<=_MTM_BordaTerra.x)return 1;
    float4 d=float4(w.x-_MTM_BordaTerra.x,w.y-_MTM_BordaTerra.y,_MTM_BordaTerra.z-w.x,_MTM_BordaTerra.w-w.y);
    d=lerp(float4(1e4,1e4,1e4,1e4),d,_MTM_BordaLados);
    float borda=min(min(d.x,d.y),min(d.z,d.w));
    float ruido=MTMRuido(w*1.3)*.65+MTMRuido(w*4.1+float2(3.7,1.9))*.35;
    float largura=lerp(.25,1.05,ruido);
    return smoothstep(0,largura,borda-.1);
}
#endif
