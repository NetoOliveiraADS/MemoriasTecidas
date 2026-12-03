using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Qualquer banco do cenário (prefabs "banco_verde" e "banco": raiz com o filho "Desenho") vira um ponto de
    // descanso, igual ao banco da praça: E abre a pergunta de descansar até a noite (ou até a manhã).
    // Bancos que já têm um descanso feito na cena por perto ficam como estão.
    public sealed partial class MTMJogo
    {
        private static readonly string[] DesenhosDeBanco = { "banco_verde", "banco" };
        private const string PrefixoBanco = "descanso_banco_";

        private void PrepararBancos()
        {
            if (regioes == null)
                return;
            int n = 0;
            foreach (var regiao in regioes)
            {
                if (regiao == null)
                    continue;
                var lista = new List<MTMPonto>(regiao.pontos ?? new MTMPonto[0]);
                var feitos = lista.FindAll(p => p != null && p.dados != null && p.dados.tipo == "descanso");
                foreach (var sr in regiao.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.name != "Desenho" || sr.sprite == null || System.Array.IndexOf(DesenhosDeBanco, sr.sprite.name) < 0 || sr.transform.parent == null)
                        continue;
                    var raiz = sr.transform.parent;
                    if (raiz.GetComponentInChildren<MTMPonto>(true) != null)
                        continue;
                    if (feitos.Exists(p => Vector2.Distance(p.transform.position, raiz.position) < 2.5f))
                        continue;
                    var go = new GameObject("Ponto_descanso");
                    go.transform.SetParent(raiz, false);
                    var ponto = go.AddComponent<MTMPonto>();
                    ponto.dados = new MTMPontoDados { id = PrefixoBanco + (++n), nome = "Descansar no banco", tipo = "descanso" };
                    ponto.alcance = 1.6f;
                    lista.Add(ponto);
                }

                regiao.pontos = lista.ToArray();
            }
        }
    }
}
