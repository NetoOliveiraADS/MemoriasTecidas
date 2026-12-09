using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Imagens das atividades que eram só texto (missões 9, 10, 13, 18, 21, 23 e 24) e do caderno.
    // Objetos: Cenario/Roteiro e Interface/Pistas. Lugares e cenas: Interface/Lugares (capturas do próprio jogo).
    public sealed partial class MTMJogo
    {
        private readonly Dictionary<string, Texture2D> arteInterface = new Dictionary<string, Texture2D>();

        private Texture2D ArteInterface(string caminho)
        {
            if (string.IsNullOrEmpty(caminho))
                return null;
            Texture2D t;
            if (!arteInterface.TryGetValue(caminho, out t))
            {
                t = Resources.Load<Texture2D>("MemoriasTecidas/" + caminho);
                arteInterface[caminho] = t;
            }

            return t;
        }

        // Item da bolsa e da receita: a imagem pintada ou, sem ela, o ícone do jogo.
        private void ItemIlustradoUI(string id, Rect r, Color cor)
        {
            string arte = null;
            switch (id)
            {
                case "fio_simples": arte = "material_carretel"; break;
                case "fio": arte = "material_fios"; break;
                case "corda": arte = "material_corda"; break;
                case "pano": arte = "material_pano"; break;
                case "punho": arte = "material_punhos"; break;
                case "enfeite": arte = "material_enfeite"; break;
                case "cera": arte = "material_cera"; break;
                case "fita_padroeira": arte = "material_fita"; break;
                case "rede": arte = "rede_etapa_5"; break;
            }

            var t = id == "enfeite_festa" ? ArteInterface("Cenario/Roteiro/pdf_decoracoes") : id == "ferradura" || id == "galho_florido" ? ArteInterface("Cenario/Roteiro/pdf_" + id) : arte != null ? ArteRede(arte) : null;
            if (t != null)
                GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
            else
                IconeTecido(id, r, cor);
        }

        private Texture2D ImagemLugar(string regiao)
        {
            return ArteInterface("Interface/Lugares/" + regiao);
        }

        // A imagem própria da pista (Interface/Pistas) ou a do objeto que aparece no cenário.
        private Texture2D ImagemPista(string id)
        {
            var propria = ArteInterface("Interface/Pistas/" + id);
            if (propria != null)
                return propria;
            switch (id)
            {
                case "tear": return ArteInterface("Cenario/Roteiro/pdf_peca_tear");
                case "rio": return ArteInterface("Cenario/Roteiro/pdf_peca_rio");
                case "fotografia": return ArteInterface("Cenario/Roteiro/pdf_foto");
                case "mapa": return ArteInterface("Cenario/Roteiro/pdf_fragmento");
                case "chave": return ArteInterface("Cenario/Roteiro/pdf_chave");
                case "documento": return ArteInterface("Cenario/Roteiro/pdf_bau");
                case "medalhao": return ArteInterface("Cenario/Roteiro/pdf_medalhao");
                default: return null;
            }
        }

        // A imagem de cada opção; "cena" diz que ela é um lugar (cobre o cartão inteiro).
        private Texture2D ImagemOpcao(MTMPuzzleTecido a, int i, out bool cena)
        {
            cena = false;
            switch (a.id)
            {
                case "procissao_ordem":
                    return i == 0 ? ArteInterface("Interface/Pistas/placa_sino") : ArteInterface("Cenario/Roteiro/" + (i == 1 ? "pdf_placa_praca" : "pdf_placa_mercado"));
                case "praca_pistas":
                    string[] provas = { "bilhete", "tear", "rio", "documento" };
                    return i < provas.Length ? ImagemPista(provas[i]) : i == 4 ? ArteRede("material_fita") : ArteInterface("Cenario/Roteiro/pdf_decoracoes");
                case "convergencia":
                    string[] cadeia = { "fotografia", "bilhete", "mapa", "tear", "documento", "chave", "rio", "medalhao" };
                    return i < cadeia.Length ? ImagemPista(cadeia[i]) : null;
                case "rio_passagem":
                case "serra_passagem":
                case "praca_caminho":
                    cena = true;
                    return ArteInterface("Interface/Lugares/" + a.id + "_" + i);
                default:
                    return null;
            }
        }

        private static bool AtividadeIlustrada(MTMPuzzleTecido a)
        {
            switch (a.id)
            {
                case "procissao_ordem":
                case "praca_pistas":
                case "convergencia":
                case "rio_passagem":
                case "serra_passagem":
                case "praca_caminho": return true;
                default: return false;
            }
        }

        private void ImagemCheiaUI(Rect r, Texture2D t, float alfa = 1f)
        {
            if (t == null)
                return;
            var cor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alfa);
            GUI.DrawTexture(r, t, ScaleMode.ScaleAndCrop, true);
            GUI.color = cor;
        }

        // A peça solta na bancada; sem imagem ainda, uma folha de papel com o símbolo da pista.
        private void PecaAtividade(Texture2D t, bool cena, Rect r, float alfa, float altura)
        {
            if (t == null)
            {
                float alto = Mathf.Min(r.height, r.width * 1.1f);
                Rect folha = new Rect(r.center.x - alto * .36f, r.center.y - alto / 2f, alto * .72f, alto);
                Fundo(new Rect(folha.x + 4, folha.y + altura, folha.width, folha.height), new Color(.1f, .04f, .01f, .4f * alfa));
                Fundo(folha, new Color(.93f, .85f, .68f, alfa));
                IconeTecido("diario", new Rect(folha.center.x - 22, folha.center.y - 22, 44, 44), new Color(.45f, .25f, .12f, alfa));
            }
            else if (cena)
            {
                Fundo(new Rect(r.x + 3, r.y + altura, r.width + 2, r.height + 2), new Color(.08f, .03f, .01f, .5f * alfa));
                Fundo(CrescerRede(r, 5f), new Color(.93f, .87f, .74f, alfa));
                ImagemCheiaUI(r, t, alfa);
            }
            else
                PecaBancada(t, r, alfa, 0f, altura);
        }

        private void BancadaIlustrada(MTMPuzzleTecido a)
        {
            bool sequencia = a.tipo == "sequencia";
            int n = a.opcoes.Length, lugares = a.resposta.Length;
            int colunas = n > 6 ? 4 : n > 3 ? 3 : n;
            int linhas = (n + colunas - 1) / colunas;
            // As opções em cima; nas sequências, os lugares numerados embaixo.
            float topo = 152f, fundoOpcoes = sequencia ? 440f : 588f;
            float passoX = Mathf.Min(1180f / colunas, linhas == 1 ? 390f : 300f), passoY = (fundoOpcoes - topo) / linhas;
            float x0 = 640f - passoX * colunas / 2f;
            for (int i = 0; i < n; i++)
            {
                bool cena;
                var t = ImagemOpcao(a, i, out cena);
                Rect cartao = new Rect(x0 + i % colunas * passoX + 8, topo + i / colunas * passoY, passoX - 16, passoY - 6);
                float larguraEtiqueta = Mathf.Min(cartao.width - 8f, 248f);
                Rect etiqueta = new Rect(cartao.center.x - larguraEtiqueta / 2f, cartao.yMax - 38, larguraEtiqueta, 34);
                if (cena)
                    etiqueta = new Rect(cartao.x + 4, cartao.yMax - 58, cartao.width - 8, 54);
                Rect imagem = new Rect(cartao.x + 8, cartao.y + 4, cartao.width - 16, etiqueta.y - cartao.y - 14);
                if (cena)
                {
                    float w = Mathf.Min(imagem.width, imagem.height * 1.6f), h = Mathf.Min(imagem.height, w / 1.6f);
                    imagem = new Rect(imagem.center.x - w / 2f, imagem.center.y - h / 2f, w, h);
                    etiqueta.y = Mathf.Min(etiqueta.y, imagem.yMax + 16f);
                }

                bool marcado = respostaAtividade.Contains(i);
                bool gasto = sequencia && marcado;
                bool sobre = !gasto && SobreRede(cartao);
                if (Event.current.type == EventType.Repaint)
                    origemPecaRede[i] = imagem;
                // Sobre a praça cheia de detalhes, cada peça ganha um fundo escuro para aparecer.
                if (a.id == "convergencia" && !cena)
                    Fundo(new Rect(etiqueta.x, cartao.y, etiqueta.width, etiqueta.y - cartao.y), new Color(.11f, .06f, .03f, sobre ? .9f : .72f));
                if (!sequencia && marcado)
                    Fundo(CrescerRede(imagem, cena ? 10f : 4f), AlfaTecido(ouro, cena ? 1f : .38f));
                PecaAtividade(t, cena, sobre && !cena ? CrescerRede(imagem, 5f) : imagem, gasto ? .25f : 1f, sobre ? 11f : 6f);
                if (!sequencia && marcado)
                {
                    var selo = ArteRede("selo_conferido");
                    if (selo != null)
                        PecaBancada(selo, new Rect(imagem.xMax - 48, imagem.y + 2, 46, 46), 1f, 0f, 3f);
                }

                EtiquetaBancada(etiqueta, a.opcoes[i], cena ? 15 : 14, sobre || (!sequencia && marcado));
                if (AcaoTecido(cartao, "atv:" + a.id + ":" + i) && !gasto)
                    EscolherOpcaoRoteiro(i);
            }

            if (!sequencia)
                return;
            float lado = Mathf.Min(132f, 1160f / lugares - 12f), passo = lado + 12f;
            float lx = 640f - (passo * lugares - 12f) / 2f;
            for (int i = 0; i < lugares; i++)
            {
                Rect r = new Rect(lx + i * passo, 452, lado, 132);
                bool cheio = i < respostaAtividade.Count;
                RebaixoBancada(r, cheio && ChegadaPecaRede(i) >= 1f ? null : (i + 1).ToString());
                if (!cheio)
                    continue;
                bool cena;
                var t = ImagemOpcao(a, respostaAtividade[i], out cena);
                float chegada = ChegadaPecaRede(i);
                Rect alvo = CrescerRede(r, -12f);
                if (cena)
                    alvo = new Rect(r.x + 10, r.center.y - (r.width - 20) / 3.2f, r.width - 20, (r.width - 20) / 1.6f);
                PecaAtividade(t, cena, CaminhoPecaRede(respostaAtividade[i], alvo, chegada), 1f, 4f);
            }
        }

        // Caderno: o lugar do registro e, quando foi uma conversa, o retrato da pessoa por cima.
        private void ImagemRegistroUI(Rect r, string regiao, string idPonto)
        {
            Fundo(CrescerRede(r, 2f), AlfaTecido(ouro, .45f));
            Fundo(r, tinta);
            var lugar = ImagemLugar(regiao);
            if (lugar != null)
                ImagemCheiaUI(r, lugar);
            else
                IconeTecido("mapa", new Rect(r.center.x - 32, r.center.y - 32, 64, 64), acentoTextoUI);
            var ponto = PontoTecido(regiao, idPonto);
            if (ponto != null && ponto.retrato != null)
            {
                Rect rosto = new Rect(r.x + 7, r.yMax - 79, 66, 72);
                Fundo(CrescerRede(rosto, 2f), ouro);
                Fundo(rosto, tinta);
                DesenharRetratoTecido(CrescerRede(rosto, -3f), ponto.retrato, ponto.recorteRosto);
                return;
            }

            var objeto = string.IsNullOrEmpty(idPonto) ? null : ArteInterface("Cenario/Roteiro/" + idPonto);
            if (objeto != null)
            {
                Rect caixa = new Rect(r.x + 8, r.yMax - 98, 90, 90);
                Fundo(CrescerRede(caixa, 2f), ouro);
                Fundo(caixa, tinta);
                GUI.DrawTexture(CrescerRede(caixa, -6f), objeto, ScaleMode.ScaleToFit, true);
            }
        }
    }
}
