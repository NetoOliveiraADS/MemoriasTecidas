using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // As placas de direção ficam perto das passagens, mas não na boca delas nem no caminho reto entre duas
    // saídas. Ao montar o mundo, cada placa colada demais num anel de saída se afasta dele, e a que fica no
    // caminho entre duas saídas sai para o lado (o lado em que não bate em nada do cenário).
    public sealed partial class MTMJogo
    {
        private const float DistanciaPlacaSaida = 2.4f, FolgaPlacaCaminho = .8f;

        private void AfastarPlacasDoCaminho()
        {
            if (regioes == null)
                return;
            foreach (var regiao in regioes)
            {
                if (regiao == null || regiao.dados == null)
                    continue;
                var placas = new Dictionary<Transform, Collider2D>();
                foreach (var c in regiao.GetComponentsInChildren<Collider2D>(true))
                {
                    if (c == null || c.isTrigger)
                        continue;
                    var t = c.transform;
                    for (int i = 0; i < 3 && t != null; i++, t = t.parent)
                        if (t.name.StartsWith("Placa ·", System.StringComparison.Ordinal))
                        {
                            // Placa desligada na cena (ex.: a da antiga Casa das Memórias) não conta.
                            if (t.gameObject.activeSelf)
                                placas[t] = c;
                            break;
                        }
                }
                if (placas.Count == 0)
                    continue;
                var saidas = System.Array.FindAll(regiao.pontos ?? new MTMPonto[0], p => p != null && p.dados != null && p.dados.tipo == "saida");
                bool ativa = regiao.gameObject.activeSelf;
                regiao.gameObject.SetActive(true);
                foreach (var par in placas)
                {
                    Transform placa = par.Key;
                    Collider2D pe = par.Value;
                    // Colada num anel de saída: vai para o lado da passagem (e não para dentro do caminho).
                    Physics2D.SyncTransforms();
                    foreach (var s in saidas)
                    {
                        Vector2 centroPe = pe.bounds.center, anel = s.transform.position;
                        if (Vector2.Distance(centroPe, anel) >= DistanciaPlacaSaida)
                            continue;
                        Vector2 fora = DirecaoDaSaida(regiao, anel), lado = new Vector2(-fora.y, fora.x);
                        float sinal = Vector2.Dot(centroPe - anel, lado) < 0f ? -1f : 1f;
                        Vector2 alvo = anel + lado * sinal * (DistanciaPlacaSaida + .3f) - fora * .6f;
                        if (BateNoCenario(pe, placa, alvo))
                            alvo = anel - lado * sinal * (DistanciaPlacaSaida + .3f) - fora * .6f;
                        placa.position += (Vector3)(alvo - centroPe);
                    }
                    for (int volta = 0; volta < 3; volta++)
                    {
                        Physics2D.SyncTransforms();
                        Vector2 centro = pe.bounds.center;
                        Vector2 mover = Vector2.zero;
                        foreach (var s in saidas)
                        {
                            Vector2 d = centro - (Vector2)s.transform.position;
                            if (d.magnitude < DistanciaPlacaSaida)
                                mover += (d.sqrMagnitude < .0001f ? Vector2.right : d.normalized) * (DistanciaPlacaSaida - d.magnitude);
                        }
                        for (int i = 0; i < saidas.Length; i++)
                            for (int j = i + 1; j < saidas.Length; j++)
                            {
                                Vector2 a = saidas[i].transform.position, b = saidas[j].transform.position;
                                Vector2 ab = b - a;
                                float t = Mathf.Clamp01(Vector2.Dot(centro - a, ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
                                if (t <= 0f || t >= 1f)
                                    continue;
                                Vector2 perto = a + ab * t, fora = centro - perto;
                                float folga = FolgaPlacaCaminho + pe.bounds.extents.magnitude;
                                if (fora.magnitude >= folga)
                                    continue;
                                Vector2 lado = fora.sqrMagnitude > .0001f ? fora.normalized : new Vector2(-ab.y, ab.x).normalized;
                                // Para o lado livre: se o empurrão bate em algo do cenário, tenta o outro lado.
                                if (BateNoCenario(pe, placa, centro + lado * (folga - fora.magnitude)))
                                    lado = -lado;
                                mover += lado * (folga - fora.magnitude * Mathf.Sign(Vector2.Dot(fora, lado)));
                            }
                        if (mover.sqrMagnitude < .0001f)
                            break;
                        placa.position += (Vector3)mover;
                    }
                }
                regiao.gameObject.SetActive(ativa);
            }
            Physics2D.SyncTransforms();
        }

        // Para que lado a saída leva: a borda do lugar mais próxima do anel.
        private static Vector2 DirecaoDaSaida(MTMRegiao regiao, Vector2 anel)
        {
            Vector2 local = regiao.transform.InverseTransformPoint(anel);
            float folgaX = regiao.dados.largura * .5f - Mathf.Abs(local.x);
            float folgaY = regiao.dados.altura * .5f - Mathf.Abs(local.y);
            return folgaX < folgaY ? new Vector2(Mathf.Sign(local.x), 0f) : new Vector2(0f, Mathf.Sign(local.y));
        }

        private static bool BateNoCenario(Collider2D pe, Transform placa, Vector2 centro)
        {
            foreach (var c in Physics2D.OverlapBoxAll(centro, pe.bounds.size, 0f))
                if (c != null && !c.isTrigger && !c.transform.IsChildOf(placa))
                    return true;
            return false;
        }
    }
}
