using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Religa as passagens entre os lugares de fora seguindo o mapa de Jaguaruana: cada lugar só leva aos vizinhos
    // de verdade, e a saída fica no lado da tela que aponta para o vizinho (quem sai pela direita chega pela
    // esquerda do outro lugar). Muda o destino, o nome e a posição das saídas, cria as que faltam, apaga as que
    // sobram, troca a imagem de cada placa de direção e recalcula onde o Neto chega.
    // Linha de comando (Unity fechado):
    //   unity run <projeto> -- -executeMethod MemoriasTecidas.MundoV2.MTMLigacoesMapa.Religar
    public static class MTMLigacoesMapa
    {
        private const string Cena = "Assets/MemoriasTecidas/Cenas/Jaguaruana.unity";
        private const string PastaPlacas = "Assets/MemoriasTecidas/Arte/Placas/";
        // Quem chega fica a esta distância do anel da passagem de volta, para dentro do lugar.
        private const float AfastamentoChegada = 2.4f;

        // regiao, saída atual (destino antigo) ou null para criar, destino novo ou null para apagar,
        // posição nova (NaN = fica onde está) e, para as novas, a saída cuja placa e anel servem de modelo.
        private struct Mudanca
        {
            public string regiao, antigo, destino, modelo;
            public Vector2 posicao;

            public Mudanca(string regiao, string antigo, string destino, float x = float.NaN, float y = float.NaN, string modelo = null)
            {
                this.regiao = regiao;
                this.antigo = antigo;
                this.destino = destino;
                posicao = new Vector2(x, y);
                this.modelo = modelo;
            }
        }

        private static readonly Mudanca[] Mudancas =
        {
            // Entrada da cidade: Fábrica a oeste, Mercado a leste, Largo ao norte, Vila ao sul.
            new Mudanca("entrada", "largo", "fabrica"),
            new Mudanca("entrada", "praca", "mercado"),
            new Mudanca("entrada", null, "largo", 9f, 22.5f, "praca"),
            new Mudanca("entrada", null, "vila", 0f, -22.5f, "praca"),
            // Praça Matriz: as três ruas de baixo levam ao Largo, à Prefeitura e à Rua do Comércio.
            new Mudanca("praca", "entrada", "largo"),
            new Mudanca("praca", "carnaubal", "prefeitura"),
            new Mudanca("praca", "mercado", "rua"),
            new Mudanca("praca", "rua", null),
            new Mudanca("praca", "largo", null),
            // Mercado: Entrada a oeste, Rua do Comércio a leste, Prefeitura ao norte.
            new Mudanca("mercado", "praca", "entrada"),
            new Mudanca("mercado", "fabrica", "rua"),
            new Mudanca("mercado", "prefeitura", "prefeitura", 16f, 25.5f),
            new Mudanca("mercado", "rua", null),
            // Prefeitura e Praça: Mercado ao sul, Praça Matriz ao norte.
            new Mudanca("prefeitura", "mercado", "mercado", 0f, -25.5f),
            new Mudanca("prefeitura", null, "praca", -36f, 24.8f, "mercado"),
            // Rua do Comércio: Mercado a oeste, Beira-Rio a leste, Praça pelo beco entre os sobrados.
            new Mudanca("rua", "praca", "mercado"),
            new Mudanca("rua", "mercado", "beira"),
            new Mudanca("rua", null, "praca", 18.2f, 8f, "mercado"),
            // Fábrica: Entrada a leste, Sítio a oeste, Carnaubal ao norte (e a porta da Oficina).
            new Mudanca("fabrica", "sitio", "entrada"),
            new Mudanca("fabrica", "mercado", "sitio"),
            new Mudanca("fabrica", null, "carnaubal", -15.3f, 13.5f, "mercado"),
            // Carnaubal: só a trilha do sul, para a Fábrica (e a porta do Memorial).
            new Mudanca("carnaubal", "vila", "fabrica"),
            new Mudanca("carnaubal", "praca", null),
            new Mudanca("carnaubal", "rio", null),
            // Rio: Vila a oeste, Beira-Rio ao norte, pela ponte.
            new Mudanca("rio", "carnaubal", "vila"),
            new Mudanca("rio", "beira", "beira", .2f, 23.5f),
            new Mudanca("rio", "sitio", null),
            // Beira-Rio: Rio Jaguaribe ao sul, Serra pela ponte do norte, Rua do Comércio a oeste.
            new Mudanca("beira", "rio", "serra"),
            new Mudanca("beira", null, "rio", .2f, -21.5f, "rio"),
            new Mudanca("beira", "vila", "rua"),
            // Serra Dantas: a trilha do sul desce para a Beira-Rio.
            new Mudanca("serra", "sitio", "beira"),
            // Sítio do Algodão: Fábrica e Vila, as duas a leste.
            new Mudanca("sitio", "rio", "vila", 25.9f, -6.9f),
            new Mudanca("sitio", "serra", null),
            // Vila das Tecelãs: Sítio a oeste, Rio a leste, Entrada ao norte.
            new Mudanca("vila", "carnaubal", "sitio"),
            new Mudanca("vila", "beira", "rio"),
            new Mudanca("vila", null, "entrada", 6f, 18.5f, "beira"),
        };

        [MenuItem("Memorias Tecidas/Religar as passagens pelo mapa")]
        public static void Religar()
        {
            try
            {
                AssetDatabase.Refresh();
                var cena = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
                var regioes = UnityEngine.Object.FindObjectsByType<MTMRegiao>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                MTMRegiao Regiao(string id) => regioes.FirstOrDefault(r => r.dados != null && r.dados.id == id)
                    ?? throw new InvalidOperationException("região \"" + id + "\" não encontrada.");

                // Tudo é achado antes de mudar (os nomes antigos e novos se cruzam).
                MTMPonto Saida(MTMRegiao r, string destino) => (r.pontos ?? new MTMPonto[0]).FirstOrDefault(p => p != null && p.dados != null && p.dados.tipo == "saida" && p.dados.destino == destino)
                    ?? throw new InvalidOperationException("saída de " + r.dados.id + " para " + destino + " não encontrada.");
                var saidas = new Dictionary<string, MTMPonto>();
                var placas = new Dictionary<string, Transform>();
                foreach (var m in Mudancas)
                    foreach (var destino in new[] { m.antigo, m.modelo })
                    {
                        if (destino == null || saidas.ContainsKey(m.regiao + "/" + destino))
                            continue;
                        var r = Regiao(m.regiao);
                        saidas[m.regiao + "/" + destino] = Saida(r, destino);
                        placas[m.regiao + "/" + destino] = Placa(r, m.regiao, destino);
                    }

                var trocas = new Dictionary<MTMRegiao, List<(string idAntigo, MTMPonto ponto)>>();
                var apagadas = new List<(MTMRegiao regiao, string id)>();
                foreach (var m in Mudancas)
                {
                    var regiao = Regiao(m.regiao);
                    if (!trocas.ContainsKey(regiao))
                        trocas[regiao] = new List<(string, MTMPonto)>();
                    if (m.destino == null)
                    {
                        var velha = saidas[m.regiao + "/" + m.antigo];
                        apagadas.Add((regiao, velha.dados.id));
                        var placaVelha = placas[m.regiao + "/" + m.antigo];
                        if (placaVelha != null)
                            UnityEngine.Object.DestroyImmediate(placaVelha.gameObject);
                        UnityEngine.Object.DestroyImmediate(velha.gameObject);
                        continue;
                    }

                    MTMPonto ponto;
                    Transform placa;
                    string idAntigo;
                    if (m.antigo != null)
                    {
                        ponto = saidas[m.regiao + "/" + m.antigo];
                        placa = placas[m.regiao + "/" + m.antigo];
                        idAntigo = ponto.dados.id;
                    }
                    else
                    {
                        var modelo = saidas[m.regiao + "/" + m.modelo];
                        ponto = UnityEngine.Object.Instantiate(modelo.gameObject, modelo.transform.parent).GetComponent<MTMPonto>();
                        ponto.dados = JsonUtility.FromJson<MTMPontoDados>(JsonUtility.ToJson(modelo.dados));
                        var placaModelo = placas[m.regiao + "/" + m.modelo];
                        placa = placaModelo == null ? null : UnityEngine.Object.Instantiate(placaModelo.gameObject, placaModelo.parent).transform;
                        idAntigo = null;
                    }

                    var destino = Regiao(m.destino);
                    string id = m.regiao + "_para_" + m.destino;
                    Vector3 antes = ponto.transform.position;
                    if (!float.IsNaN(m.posicao.x))
                        ponto.transform.position = new Vector3(m.posicao.x, m.posicao.y, antes.z) + regiao.transform.position;
                    Vector2 local = regiao.transform.InverseTransformPoint(ponto.transform.position);
                    ponto.gameObject.name = "Interacao_" + id;
                    ponto.dados.id = id;
                    ponto.dados.destino = m.destino;
                    ponto.dados.nome = destino.dados.nome;
                    ponto.dados.x = local.x;
                    ponto.dados.y = local.y;
                    EditorUtility.SetDirty(ponto);

                    if (placa != null)
                    {
                        placa.gameObject.name = "Placa · " + destino.dados.nome;
                        var desenho = placa.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.sprite != null && s.sprite.name.StartsWith("placa_", StringComparison.Ordinal));
                        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PastaPlacas + "placa_" + id + ".png")
                            ?? throw new InvalidOperationException("imagem da placa \"placa_" + id + "\" não encontrada.");
                        if (desenho != null)
                        {
                            desenho.sprite = sprite;
                            EditorUtility.SetDirty(desenho);
                        }

                        if (m.antigo == null)
                        {
                            // Placa nova: ao lado do anel, um pouco para dentro (o jogo ainda a afasta do caminho).
                            Vector2 fora = Direcao(regiao, ponto.transform.position), lado = new Vector2(-fora.y, fora.x);
                            placa.position = ponto.transform.position + (Vector3)(lado * 2.7f - fora * .6f);
                        }
                        else
                            placa.position += ponto.transform.position - antes;
                    }

                    trocas[regiao].Add((idAntigo, ponto));
                }

                // As listas guardadas na cena acompanham a mudança.
                foreach (var par in trocas)
                {
                    var regiao = par.Key;
                    var apagar = new HashSet<string>(apagadas.Where(a => a.regiao == regiao).Select(a => a.id));
                    regiao.pontos = (regiao.pontos ?? new MTMPonto[0]).Where(p => p != null).ToArray();
                    var dados = (regiao.dados.pontos ?? new MTMPontoDados[0]).Where(d => d == null || !apagar.Contains(d.id)).ToList();
                    foreach (var (idAntigo, ponto) in par.Value)
                    {
                        if (idAntigo == null)
                        {
                            regiao.pontos = regiao.pontos.Append(ponto).ToArray();
                            dados.Add(ponto.dados);
                        }
                        else
                        {
                            int i = dados.FindIndex(d => d != null && d.id == idAntigo);
                            if (i >= 0)
                                dados[i] = ponto.dados;
                        }
                    }

                    regiao.dados.pontos = dados.ToArray();
                }

                // Onde o Neto chega: ao lado da passagem de volta, para dentro do lugar.
                foreach (var regiao in regioes)
                {
                    if (regiao.dados == null || regiao.dados.interior || regiao.pontos == null)
                        continue;
                    foreach (var p in regiao.pontos)
                    {
                        if (p == null || p.dados == null || p.dados.tipo != "saida")
                            continue;
                        var destino = regioes.FirstOrDefault(r => r.dados != null && r.dados.id == p.dados.destino);
                        if (destino == null || destino.dados.interior)
                            continue;
                        var volta = (destino.pontos ?? new MTMPonto[0]).FirstOrDefault(q => q != null && q.dados != null && q.dados.tipo == "saida" && q.dados.destino == regiao.dados.id)
                            ?? throw new InvalidOperationException(destino.dados.id + " não tem passagem de volta para " + regiao.dados.id + ".");
                        Vector2 anel = volta.transform.position;
                        Vector2 chegada = anel - Direcao(destino, anel) * AfastamentoChegada;
                        p.dados.chegadaX = chegada.x;
                        p.dados.chegadaY = chegada.y;
                        foreach (var d in regiao.dados.pontos ?? new MTMPontoDados[0])
                            if (d != null && d.id == p.dados.id)
                            {
                                d.chegadaX = chegada.x;
                                d.chegadaY = chegada.y;
                            }
                        EditorUtility.SetDirty(p);
                    }

                    EditorUtility.SetDirty(regiao);
                }

                EditorSceneManager.MarkSceneDirty(cena);
                if (!EditorSceneManager.SaveScene(cena))
                    throw new InvalidOperationException("não foi possível salvar a cena.");
                Debug.Log("Ligações: as passagens agora seguem o mapa de Jaguaruana.");
            }
            catch (Exception erro)
            {
                Debug.LogError("Ligações: " + erro.Message + "\n" + erro.StackTrace);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        // A placa de direção de uma saída: a que mostra a imagem "placa_<lugar>_para_<destino>".
        private static Transform Placa(MTMRegiao regiao, string de, string para)
        {
            string nome = "placa_" + de + "_para_" + para;
            foreach (var s in regiao.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (s.sprite == null || s.sprite.name != nome)
                    continue;
                for (var t = s.transform; t != null && t != regiao.transform; t = t.parent)
                    if (t.name.StartsWith("Placa ·", StringComparison.Ordinal))
                        return t;
                return s.transform;
            }

            return null;
        }

        // Para que lado a saída leva: a borda do lugar mais próxima do anel.
        private static Vector2 Direcao(MTMRegiao regiao, Vector2 anel)
        {
            Vector2 local = regiao.transform.InverseTransformPoint(anel);
            float folgaX = regiao.dados.largura * .5f - Mathf.Abs(local.x);
            float folgaY = regiao.dados.altura * .5f - Mathf.Abs(local.y);
            return folgaX < folgaY ? new Vector2(Mathf.Sign(local.x), 0f) : new Vector2(0f, Mathf.Sign(local.y));
        }
    }
}
