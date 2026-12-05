using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Teste: as placas de direção ("Placa · ...") não podem fechar passagens nem ficar em cima dos pontos.
    // Para cada lugar, confere o pé de cada placa contra os anéis de saída, os pontos com E e o caminho
    // reto entre as saídas (um Neto de .35 de raio andando de uma saída à outra).
    public sealed partial class MTMJogo
    {
        // O nome da placa (o próprio objeto ou um dos dois de cima), ou null se não é uma placa de direção.
        private static string NomeDePlaca(Transform t)
        {
            for (int i = 0; i < 3 && t != null; i++, t = t.parent)
                if (t.name.StartsWith("Placa ·", StringComparison.Ordinal))
                    return t.gameObject.activeSelf ? t.name : null;
            return null;
        }

        private void TestarPlacasNoCaminho(Action<bool, string> anotar)
        {
            if (regioes == null)
                return;
            int total = 0;
            foreach (var regiao in regioes)
            {
                if (regiao == null || regiao.dados == null)
                    continue;
                var placas = new List<Collider2D>();
                foreach (var c in regiao.GetComponentsInChildren<Collider2D>(true))
                    if (c != null && !c.isTrigger && NomeDePlaca(c.transform) != null)
                        placas.Add(c);
                if (placas.Count == 0)
                    continue;
                total += placas.Count;
                bool ativa = regiao.gameObject.activeSelf;
                regiao.gameObject.SetActive(true);
                Physics2D.SyncTransforms();
                var pontos = regiao.pontos ?? new MTMPonto[0];
                var saidas = Array.FindAll(pontos, p => p != null && p.dados != null && p.dados.tipo == "saida");
                foreach (var placa in placas)
                {
                    Vector2 pe = placa.bounds.center;
                    // Perto demais de um anel de saída: a placa fica dentro ou na boca da passagem.
                    foreach (var s in saidas)
                    {
                        float d = Vector2.Distance(pe, s.transform.position);
                        anotar(d > 1.9f, "Placas: " + regiao.dados.nome + " · " + NomeDePlaca(placa.transform) + " longe da saída " + s.dados.nome + " (" + d.ToString("0.0") + ")");
                    }
                    // Em cima de algo que se usa com E.
                    foreach (var p in pontos)
                        if (p != null && p.dados != null && p.dados.tipo != "saida" && p.gameObject.activeInHierarchy)
                        {
                            float d = Vector2.Distance(pe, p.transform.position);
                            if (d < .9f)
                                anotar(false, "Placas: " + regiao.dados.nome + " · " + NomeDePlaca(placa.transform) + " em cima de " + p.dados.id + " (" + d.ToString("0.0") + ")");
                        }
                }
                // O caminho reto entre cada par de saídas não pode bater numa placa.
                for (int i = 0; i < saidas.Length; i++)
                    for (int j = i + 1; j < saidas.Length; j++)
                    {
                        Vector2 de = saidas[i].transform.position, ate = saidas[j].transform.position;
                        foreach (var h in Physics2D.CircleCastAll(de, .35f, (ate - de).normalized, Vector2.Distance(de, ate)))
                            if (h.collider != null && placas.Contains(h.collider))
                                anotar(false, "Placas: " + regiao.dados.nome + " · " + NomeDePlaca(h.collider.transform) + " fica no caminho entre " + saidas[i].dados.nome + " e " + saidas[j].dados.nome);
                    }
                regiao.gameObject.SetActive(ativa);
            }
            anotar(total > 0, "Placas: " + total + " placas de direção conferidas");
        }
    }
}
