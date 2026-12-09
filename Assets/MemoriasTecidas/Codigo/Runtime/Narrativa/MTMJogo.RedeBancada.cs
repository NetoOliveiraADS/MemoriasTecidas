using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // "Construindo a própria rede" sobre a bancada da oficina: a madeira ocupa a tela inteira e as peças ficam soltas
    // em cima dela, com sombra e movimento (voam até o lugar, os fios esticam do carretel, a rede cresce).
    // As respostas e a conferência são as mesmas da tela genérica (MTMJogo.Atividades); as imagens, as de RedeVisual.
    public sealed partial class MTMJogo
    {
        private const float TempoPecaRede = .42f;
        private readonly Dictionary<int, Rect> origemPecaRede = new Dictionary<int, Rect>();
        private MTMPuzzleTecido atividadeNaBancada;
        private int quantidadeNaBancada, ultimaPecaRede = -1;
        private float inicioPecaRede = -9f;

        // Devolve true quando a atividade é um dos passos da rede (a tela toda é desenhada aqui).
        private bool RedeBancadaUI(MTMPuzzleTecido a)
        {
            if (a == null || !(a.id.StartsWith("rede_", StringComparison.Ordinal) || a.id.StartsWith("tear_", StringComparison.Ordinal) || AtividadeIlustrada(a)))
                return false;
            AcompanharPecasRede(a);
            Rect tela = TelaInteiraUI();
            // Fundo próprio da atividade (Interface/Fundos/<id>); sem ele, a bancada da oficina.
            var madeira = ArteInterface("Interface/Fundos/" + a.id);
            if (madeira == null)
                madeira = ArteRede("fundo_bancada");
            if (madeira != null)
                GUI.DrawTexture(tela, madeira, ScaleMode.ScaleAndCrop, false);
            else
                Fundo(tela, new Color(.36f, .2f, .1f, 1f));

            CabecalhoBancada(a);
            if (referenciasAtividade)
                ReferenciasBancada(a);
            else
                switch (a.id)
                {
                    case "rede_selecionar": BancadaSelecionar(a); break;
                    case "tear_tutorial":
                    case "tear_avancado":
                    case "rede_organizar": BancadaOrganizar(a); break;
                    case "rede_entrelacar": BancadaEntrelacar(a); break;
                    case "rede_montar": BancadaMontar(a); break;
                    case "rede_finalizar": BancadaFinalizar(a); break;
                    default: BancadaIlustrada(a); break;
                }

            RodapeBancada(a);
            return true;
        }

        // Percebe a última peça escolhida (por clique, teclado ou pela demonstração) para animar a chegada dela.
        private void AcompanharPecasRede(MTMPuzzleTecido a)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            if (atividadeNaBancada != a)
            {
                atividadeNaBancada = a;
                origemPecaRede.Clear();
                quantidadeNaBancada = respostaAtividade.Count;
                ultimaPecaRede = -1;
            }

            if (respostaAtividade.Count > quantidadeNaBancada)
            {
                ultimaPecaRede = respostaAtividade.Count - 1;
                inicioPecaRede = Time.unscaledTime;
                TocarSom(a.id == "rede_organizar" || a.id == "rede_entrelacar" || a.id.StartsWith("tear_", StringComparison.Ordinal) ? "tear_fio" : "ui_clique", .6f, .05f);
            }
            else if (respostaAtividade.Count < quantidadeNaBancada)
                ultimaPecaRede = -1;
            quantidadeNaBancada = respostaAtividade.Count;
        }

        private bool MovimentoCalmoRede
        {
            get { return apresentacao != null && apresentacao.reduzirMovimento; }
        }

        // 0 a 1 enquanto a peça do lugar indicado está chegando (1 = já chegou).
        private float ChegadaPecaRede(int lugar)
        {
            if (lugar != ultimaPecaRede || MovimentoCalmoRede)
                return 1f;
            float t = Mathf.Clamp01((Time.unscaledTime - inicioPecaRede) / TempoPecaRede);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        // Entre o lugar de onde a peça saiu e o destino, subindo um pouco no meio do caminho.
        private Rect CaminhoPecaRede(int opcao, Rect destino, float t)
        {
            Rect de;
            if (t >= 1f || !origemPecaRede.TryGetValue(opcao, out de))
                return destino;
            float alto = Mathf.Sin(t * Mathf.PI) * 46f;
            return new Rect(Mathf.Lerp(de.x, destino.x, t), Mathf.Lerp(de.y, destino.y, t) - alto, Mathf.Lerp(de.width, destino.width, t), Mathf.Lerp(de.height, destino.height, t));
        }

        // Imagem solta sobre a bancada, com a sombra embaixo.
        private void PecaBancada(Texture2D t, Rect r, float alfa = 1f, float angulo = 0f, float altura = 5f)
        {
            if (t == null)
                return;
            var matriz = GUI.matrix;
            var cor = GUI.color;
            if (angulo != 0f)
                GirarEmVolta(angulo, r.center);
            GUI.color = new Color(.1f, .04f, .01f, .42f * alfa);
            GUI.DrawTexture(new Rect(r.x + altura * .7f, r.y + altura, r.width, r.height), t, ScaleMode.ScaleToFit, true);
            GUI.color = new Color(1f, 1f, 1f, alfa);
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
            GUI.color = cor;
            GUI.matrix = matriz;
        }

        private void MaterialBancada(string opcao, Rect r, float alfa = 1f, float angulo = 0f, float altura = 5f)
        {
            string arte, icone;
            MaterialDaOpcao(opcao, out arte, out icone);
            var t = arte != null ? ArteRede(arte) : null;
            if (t != null)
                PecaBancada(t, r, alfa, angulo, altura);
            else
                DesenharMaterialRede(opcao, r, alfa);
        }

        private bool SobreRede(Rect r)
        {
            return GUI.enabled && r.Contains(Event.current.mousePosition);
        }

        private static Rect CrescerRede(Rect r, float quanto)
        {
            return new Rect(r.x - quanto, r.y - quanto, r.width + quanto * 2f, r.height + quanto * 2f);
        }

        // Etiqueta de tecido escuro com o nome da peça.
        private void EtiquetaBancada(Rect r, string texto, int tamanho = 15, bool destaque = false)
        {
            ArredondadoHUD(new Rect(r.x, r.y + 2, r.width, r.height), new Color(0f, 0f, 0f, .3f));
            ArredondadoHUD(r, AlfaTecido(ouro, destaque ? .95f : .4f));
            ArredondadoHUD(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(.13f, .09f, .06f, .94f));
            TextoTecido(new Rect(r.x + 8, r.y, r.width - 16, r.height), texto, tamanho, claroUI, true, TextAnchor.MiddleCenter);
        }

        // Rebaixo na madeira, onde uma peça se encaixa.
        private void RebaixoBancada(Rect r, string numero, bool errado = false)
        {
            ArredondadoHUD(r, errado ? terracotaUI : AlfaTecido(ouro, .5f));
            ArredondadoHUD(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), new Color(.2f, .1f, .045f, 1f));
            if (numero != null)
                TextoTecido(r, numero, 22, AlfaTecido(claroUI, .4f), true, TextAnchor.MiddleCenter);
        }

        private void CabecalhoBancada(MTMPuzzleTecido a)
        {
            Rect r = new Rect(270, 18, 780, 112);
            PainelTecido(r, new Color(.13f, .09f, .06f, .94f));
            TextoTecido(new Rect(r.x + 24, r.y + 12, 500, 20), missaoAtividade.numero.ToString("00") + " · " + missaoAtividade.titulo, 13, acentoTextoUI, true);
            TextoTecido(new Rect(r.x + 24, r.y + 32, 560, 36), a.titulo, a.titulo.Length > 32 ? 20 : 25, textoSuperficieUI, true);
            TextoTecido(new Rect(r.x + 24, r.y + 72, r.width - 48, 34), a.instrucao, 16, claroUI, false, TextAnchor.MiddleLeft);

            // Os cinco passos: um losango de linha para cada um.
            string[] passos = { "rede_selecionar", "rede_organizar", "rede_entrelacar", "rede_montar", "rede_finalizar" };
            int aqui = Array.IndexOf(passos, a.id);
            float x0 = r.xMax - 250f, y0 = r.y + 32f;
            if (aqui >= 0)
                Fundo(new Rect(x0, y0 - 1f, 4 * 28f, 2f), AlfaTecido(ouro, .35f));
            for (int i = 0; aqui >= 0 && i < passos.Length; i++)
            {
                float lado = i == aqui ? 16f : 11f;
                Vector2 c = new Vector2(x0 + i * 28f, y0);
                var matriz = GUI.matrix;
                GirarEmVolta(45f, c);
                Fundo(new Rect(c.x - lado / 2f, c.y - lado / 2f, lado, lado), i <= aqui ? ouro : new Color(.33f, .25f, .18f, 1f));
                GUI.matrix = matriz;
            }

            if (BotaoTecido(new Rect(r.xMax - 106, r.y + 14, 88, 36), "Sair"))
            {
                LimparAtividadeRoteiro();
                painel = "";
            }
        }

        private void RodapeBancada(MTMPuzzleTecido a)
        {
            if (atividadeRoteiro == null)
                return;
            if (!string.IsNullOrEmpty(retornoAtividade))
                EtiquetaBancada(new Rect(290, 600, 740, 32), retornoAtividade, 15, true);
            if (BotaoTecido(new Rect(292, 642, 176, 42), referenciasAtividade ? "Voltar à atividade" : "Referências"))
                referenciasAtividade = !referenciasAtividade;
            if (BotaoTecido(new Rect(478, 642, 130, 42), "Desfazer"))
            {
                if (respostaAtividade.Count > 0)
                    respostaAtividade.RemoveAt(respostaAtividade.Count - 1);
                retornoAtividade = "";
            }

            if (BotaoTecido(new Rect(618, 642, 148, 42), "Recomeçar"))
            {
                respostaAtividade.Clear();
                retornoAtividade = "";
            }

            if (BotaoTecido(new Rect(778, 640, 262, 46), "Conferir e concluir", true, !referenciasAtividade) && quadroDaAcao != Time.frameCount)
            {
                quadroDaAcao = Time.frameCount;
                ConferirAtividadeRoteiro(a);
            }
        }

        private void ReferenciasBancada(MTMPuzzleTecido a)
        {
            string texto = a.dica + "\n\n";
            foreach (string id in a.requerPistas)
            {
                var p = Array.Find(tramaTecida.pistas, x => x.id == id);
                if (p != null && MTMMotorMissoes.TemPista(estado, tramaTecida, id))
                    texto += p.titulo + "\n" + p.texto + "\n\n";
            }

            PainelTecido(new Rect(240, 170, 800, 380), new Color(.13f, .09f, .06f, .95f));
            float h = AlturaTecido(texto, 730, 19);
            rolagemAtividade = IniciarRolagemUI(new Rect(272, 200, 744, 320), rolagemAtividade, new Rect(0, 0, 734, Mathf.Max(320, h)));
            TextoTecido(new Rect(0, 0, 730, h), texto, 19, claroUI);
            TerminarRolagemUI();
        }

        // 1 · Os materiais espalhados pela bancada; os escolhidos voam para os cinco lugares da receita.
        private static readonly float[] InclinacaoRede = { -5f, 4f, -3f, 6f, -7f, 3f, -4f };

        // Meio de cada divisão do tabuleiro (fração da largura da imagem).
        private static readonly float[] CentroDivisaoCesto = { .130f, .316f, .499f, .682f, .870f };
        private readonly Rect[] origemDivisaoRede = new Rect[8];

        private void BancadaSelecionar(MTMPuzzleTecido a)
        {
            int n = a.opcoes.Length, lugares = a.resposta.Length;
            float passo = 1176f / n;
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(52 + i * passo + (passo - 146f) / 2f, 168 + (i % 2) * 22f, 146, 146);
                bool usado = respostaAtividade.Contains(i);
                bool sobre = !usado && SobreRede(r);
                if (Event.current.type == EventType.Repaint)
                    origemPecaRede[i] = r;
                MaterialBancada(a.opcoes[i], sobre ? CrescerRede(r, 8f) : r, usado ? .22f : 1f, InclinacaoRede[i % InclinacaoRede.Length], sobre ? 12f : 6f);
                EtiquetaBancada(new Rect(52 + i * passo + 6, 350, passo - 12, 30), a.opcoes[i], 13, sobre);
                if (AcaoTecido(new Rect(r.x, r.y, r.width, 380 - r.y), "rede:sel:" + i))
                    EscolherOpcaoRoteiro(i);
            }

            // O tabuleiro de palha tem cinco divisões; sem a imagem (ou com outra quantidade), entram rebaixos na madeira.
            var cesto = lugares == CentroDivisaoCesto.Length ? ArteRede("cesto_receita") : null;
            Rect tabuleiro = new Rect(240, 390, 800, 203);
            if (cesto != null)
                PecaBancada(cesto, tabuleiro, 1f, 0f, 9f);
            const float lado = 132f;
            float x0 = 640f - (lugares * (lado + 16f) - 16f) / 2f;
            for (int i = 0; i < lugares; i++)
            {
                bool cheio = i < respostaAtividade.Count;
                Rect divisao = cesto != null
                    ? new Rect(tabuleiro.x + tabuleiro.width * CentroDivisaoCesto[i] - 54, tabuleiro.center.y - 54, 108, 108)
                    : new Rect(x0 + i * (lado + 16f) + 10, 454, lado - 20, lado - 20);
                string numero = cheio && ChegadaPecaRede(i) >= 1f ? null : (i + 1).ToString();
                if (cesto == null)
                    RebaixoBancada(CrescerRede(divisao, 10f), numero);
                else if (numero != null)
                    TextoTecido(divisao, numero, 26, AlfaTecido(claroUI, .6f), true, TextAnchor.MiddleCenter);
                origemDivisaoRede[i] = divisao;
            }

            for (int i = 0; i < respostaAtividade.Count && i < lugares; i++)
            {
                float t = ChegadaPecaRede(i);
                MaterialBancada(a.opcoes[respostaAtividade[i]], CaminhoPecaRede(respostaAtividade[i], origemDivisaoRede[i], t), 1f, 0f, t < 1f ? 14f : 4f);
            }

            if (respostaAtividade.Count > lugares)
                EtiquetaBancada(new Rect(440, 600, 400, 32), "A receita tem só " + lugares + " lugares.", 15, true);
        }

        // Peça de madeira cortada da própria bancada (moldura do tear), mais escura e com sombra.
        private void VigaBancada(Rect r, bool emPe)
        {
            ArredondadoHUD(new Rect(r.x + 4, r.y + 6, r.width, r.height), new Color(.08f, .03f, .01f, .45f));
            var t = ArteRede("fundo_bancada");
            var cor = GUI.color;
            if (t != null)
            {
                GUI.color = new Color(.62f, .5f, .42f, 1f);
                if (emPe)
                {
                    var matriz = GUI.matrix;
                    GirarEmVolta(90f, r.center);
                    GUI.DrawTextureWithTexCoords(new Rect(r.center.x - r.height / 2f, r.center.y - r.width / 2f, r.height, r.width), t, new Rect(.3f, .53f, .42f, .05f));
                    GUI.matrix = matriz;
                }
                else
                    GUI.DrawTextureWithTexCoords(r, t, new Rect(.3f, .53f, .42f, .05f));
            }
            else
                Fundo(r, new Color(.3f, .16f, .08f, 1f));
            GUI.color = cor;
            Fundo(new Rect(r.x, r.y, r.width, 2), new Color(1f, .8f, .5f, .25f));
            Fundo(new Rect(r.x, r.y, 2, r.height), new Color(1f, .8f, .5f, .2f));
            Fundo(new Rect(r.x, r.yMax - 2, r.width, 2), new Color(0f, 0f, 0f, .4f));
            Fundo(new Rect(r.xMax - 2, r.y, 2, r.height), new Color(0f, 0f, 0f, .35f));
        }

        // Moldura do tear em volta da abertura "dentro" (a arte é vazada; sem ela, quatro vigas da madeira da bancada).
        private void MolduraTearBancada(Rect dentro, float grossura)
        {
            Fundo(dentro, new Color(.1f, .045f, .02f, .5f));
            var moldura = ArteRede("moldura_tear");
            if (moldura != null)
            {
                // Onde a abertura fica na imagem (fração): esquerda, topo, largura e altura.
                const float ex = .1221f, ey = .1549f, el = .7544f, ea = .6869f;
                float largura = dentro.width / el, alto = dentro.height / ea;
                Rect fora = new Rect(dentro.x - largura * ex, dentro.y - alto * ey, largura, alto);
                var cor = GUI.color;
                GUI.color = new Color(.08f, .03f, .01f, .45f);
                GUI.DrawTexture(new Rect(fora.x + 6, fora.y + 9, fora.width, fora.height), moldura, ScaleMode.StretchToFill, true);
                GUI.color = cor;
                GUI.DrawTexture(fora, moldura, ScaleMode.StretchToFill, true);
                return;
            }

            VigaBancada(new Rect(dentro.x - grossura, dentro.y - 14, grossura, dentro.height + 28), true);
            VigaBancada(new Rect(dentro.xMax, dentro.y - 14, grossura, dentro.height + 28), true);
            VigaBancada(new Rect(dentro.x - grossura - 12, dentro.y - grossura, dentro.width + grossura * 2 + 24, grossura), false);
            VigaBancada(new Rect(dentro.x - grossura - 12, dentro.yMax, dentro.width + grossura * 2 + 24, grossura), false);
        }

        // 2 · O modelo, a moldura do tear e os carretéis: o fio sai do carretel e estica de um lado ao outro.
        private void BancadaOrganizar(MTMPuzzleTecido a)
        {
            int n = a.resposta.Length;
            Rect dentro = new Rect(357, 212, 566, 312);
            float altura = dentro.height / n;
            if (a.mostrarModelo)
            {
                EtiquetaBancada(new Rect(82, 190, 160, 30), "Modelo", 15);
                for (int i = 0; i < n; i++)
                    FioBancada(a, a.resposta[i], new Rect(72, 236 + i * 44, 180, 26), 1f);
            }

            MolduraTearBancada(dentro, 34f);
            for (int i = 0; i < n; i++)
            {
                Rect linha = new Rect(dentro.x - 28, dentro.y + i * altura + (altura - 36) / 2f, dentro.width + 56, 36);
                DiscoHUD(new Rect(dentro.x - 38, linha.center.y - 8, 16, 16), new Color(.85f, .62f, .34f, 1f));
                DiscoHUD(new Rect(dentro.xMax + 22, linha.center.y - 8, 16, 16), new Color(.85f, .62f, .34f, 1f));
                if (i < respostaAtividade.Count)
                {
                    float t = ChegadaPecaRede(i);
                    FioBancada(a, respostaAtividade[i], linha, t);
                    if (t < 1f)
                    {
                        var carretel = ArteRede("carretel_" + NomeArquivoRede(a.opcoes[respostaAtividade[i]]));
                        PecaBancada(carretel, new Rect(linha.x + linha.width * t - 30, linha.center.y - 42, 60, 84), 1f, 90f, 10f);
                    }
                }
                else
                {
                    bool proximo = i == respostaAtividade.Count;
                    for (float x = dentro.x + 16; x < dentro.xMax - 16; x += 18)
                        Fundo(new Rect(x, linha.center.y - 1, 9, 2), AlfaTecido(claroUI, proximo ? .6f : .22f));
                }
            }

            for (int i = 0; i < a.opcoes.Length; i++)
            {
                Rect r = new Rect(1030, 158 + i * 148, 170, 108);
                bool sobre = SobreRede(new Rect(r.x, r.y, r.width, 142));
                var t = ArteRede("carretel_" + NomeArquivoRede(a.opcoes[i]));
                if (t != null)
                    PecaBancada(t, sobre ? CrescerRede(r, 7f) : r, 1f, sobre ? -6f : 0f, sobre ? 12f : 6f);
                else
                    IconeTecido("carretel", new Rect(r.center.x - 40, r.y + 10, 80, 80), CorDaOpcaoRede(a, i));
                EtiquetaBancada(new Rect(r.x + 20, r.yMax + 4, r.width - 40, 28), a.opcoes[i], 14, sobre);
                if (AcaoTecido(new Rect(r.x, r.y, r.width, 142), "rede:fio:" + i))
                    EscolherOpcaoRoteiro(i);
            }
        }

        // Fio com sombra; "parte" é quanto dele já saiu do carretel.
        private void FioBancada(MTMPuzzleTecido a, int opcao, Rect r, float parte)
        {
            var t = ArteRede("fio_" + NomeArquivoRede(a.opcoes[opcao]));
            Rect d = new Rect(r.x, r.y, r.width * parte, r.height);
            Fundo(new Rect(d.x + 8, d.y + d.height * .62f, Mathf.Max(0f, d.width - 12), d.height * .5f), new Color(.06f, .02f, .01f, .35f));
            if (t != null)
                GUI.DrawTextureWithTexCoords(d, t, new Rect(0f, 0f, parte, 1f), true);
            else
                FioRede(a, opcao, d, 1f);
        }

        // 3 · Os três fios deitados e os três em pé, inteiros, na moldura; cada cruzamento troca quem passa por cima.
        private void BancadaEntrelacar(MTMPuzzleTecido a)
        {
            const float coluna = 154f, fileira = 93f;
            Rect dentro = new Rect(124, 212, coluna * 3 + 28, fileira * 3 + 21);
            MolduraTearBancada(dentro, 32f);
            Texture2D creme = ArteRede("fio_creme"), dourado = ArteRede("fio_dourado");
            const float fio = 42f;
            for (int i = 0; i < 3; i++)
                TrechoFioBancada(creme, new Rect(dentro.x - 28, dentro.y + 10 + i * fileira + (fileira - fio) / 2f, dentro.width + 56, fio), 0f, 1f, false);
            for (int i = 0; i < 3; i++)
                TrechoFioBancada(dourado, new Rect(dentro.x + 14 + i * coluna + (coluna - fio) / 2f, dentro.y - 26, fio, dentro.height + 52), 0f, 1f, true);
            float comprimento = dentro.width + 56f;
            for (int i = 0; i < 9; i++)
            {
                Rect r = new Rect(dentro.x + 14 + i % 3 * coluna, dentro.y + 10 + i / 3 * fileira, coluna, fileira);
                if (respostaAtividade.Contains(i))
                {
                    float largura = 84f, x = r.center.x - largura / 2f;
                    TrechoFioBancada(creme, new Rect(x, r.center.y - fio / 2f, largura, fio), (x - (dentro.x - 28)) / comprimento, largura / comprimento, false);
                }

                if (SobreRede(r))
                    BordaTecido(CrescerRede(r, -10f), AlfaTecido(claroUI, .75f), 2f);
                if (AcaoTecido(r, "rede:grade:" + i))
                {
                    if (respostaAtividade.Contains(i))
                        TocarSom("tear_fio", .5f, .05f);
                    EscolherOpcaoRoteiro(i);
                }
            }

            // À direita: as duas formas de cruzar, a regra em palavras e como está cada linha agora.
            PainelTecido(new Rect(730, 182, 470, 384), new Color(.13f, .09f, .06f, .92f));
            TextoTecido(new Rect(756, 194, 420, 28), "Como entrelaçar", 19, acentoTextoUI, true);
            CruzamentoRede(new Rect(758, 228, 58, 58), true);
            TextoTecido(new Rect(824, 228, 130, 58), "claro\npor cima", 15, claroUI, true, TextAnchor.MiddleLeft);
            CruzamentoRede(new Rect(966, 228, 58, 58), false);
            TextoTecido(new Rect(1032, 228, 140, 58), "claro\npor baixo", 15, claroUI, true, TextAnchor.MiddleLeft);
            TextoTecido(new Rect(756, 296, 424, 66), "O fio claro troca de lado a cada fio dourado. Cada linha começa ao contrário da linha de cima.", 15, claroUI);
            var verde = new Color(.62f, .84f, .5f, 1f);
            var aviso = new Color(.95f, .62f, .45f, 1f);
            for (int linha = 0; linha < 3; linha++)
            {
                float y = 372 + linha * 62;
                bool certa = true;
                TextoTecido(new Rect(756, y, 84, 50), "Linha " + (linha + 1), 15, claroUI, true, TextAnchor.MiddleLeft);
                for (int c = 0; c < 3; c++)
                {
                    int i = linha * 3 + c;
                    bool cima = respostaAtividade.Contains(i);
                    certa &= cima == (i % 2 == 0);
                    CruzamentoRede(new Rect(842 + c * 52, y + 3, 44, 44), cima);
                }

                string estado = certa ? "certa" : linha == 1 ? "comece por baixo\ne alterne" : "comece por cima\ne alterne";
                TextoTecido(new Rect(1004, y, 180, 50), estado, 14, certa ? verde : aviso, true, TextAnchor.MiddleLeft);
            }
        }

        private void TrechoFioBancada(Texture2D t, Rect r, float inicio, float parte, bool emPe)
        {
            Fundo(emPe ? new Rect(r.x + r.width * .55f, r.y + 8, r.width * .55f, r.height - 12) : new Rect(r.x + 6, r.y + r.height * .55f, r.width - 8, r.height * .55f), new Color(.05f, .02f, .01f, .38f));
            if (t == null)
            {
                Fundo(r, emPe ? ouro : CorTecido("#F4E9D5", Color.white));
                return;
            }

            if (!emPe)
            {
                GUI.DrawTextureWithTexCoords(r, t, new Rect(inicio, 0f, parte, 1f), true);
                return;
            }

            var matriz = GUI.matrix;
            GirarEmVolta(90f, r.center);
            GUI.DrawTextureWithTexCoords(new Rect(r.center.x - r.height / 2f, r.center.y - r.width / 2f, r.height, r.width), t, new Rect(inicio, 0f, parte, 1f), true);
            GUI.matrix = matriz;
        }

        // 4 · A rede cresce no meio da bancada; as partes ficam soltas à direita e a ordem, nos encaixes embaixo.
        private void BancadaMontar(MTMPuzzleTecido a)
        {
            int certas = 0;
            while (certas < respostaAtividade.Count && certas < a.resposta.Length && respostaAtividade[certas] == a.resposta[certas])
                certas++;
            Rect mesa = new Rect(60, 138, 620, 352);
            float chegada = certas > 0 ? ChegadaPecaRede(certas - 1) : 1f;
            if (certas == 0)
                EtiquetaBancada(new Rect(mesa.center.x - 180, mesa.center.y - 18, 360, 36), "Escolha a primeira parte da rede.", 16);
            else
            {
                int visivel = chegada < 1f ? certas - 1 : certas;
                if (visivel > 0)
                {
                    float pulso = MovimentoCalmoRede ? 0f : Mathf.Max(0f, 1f - (Time.unscaledTime - inicioPecaRede - TempoPecaRede) / .3f) * (ultimaPecaRede == certas - 1 && chegada >= 1f ? 8f : 0f);
                    PecaBancada(ArteRede("rede_etapa_" + visivel), CrescerRede(mesa, pulso), 1f, 0f, 9f);
                }
            }

            // Até o "Sair"/HUD da direita: três partes em cima e duas embaixo.
            for (int i = 0; i < a.opcoes.Length; i++)
            {
                Rect r = new Rect(i < 3 ? 716 + i * 170 : 801 + (i - 3) * 170, i < 3 ? 166 : 336, 118, 112);
                bool usada = respostaAtividade.Contains(i);
                Rect toque = new Rect(r.x - 18, r.y, 154, 152);
                bool sobre = !usada && SobreRede(toque);
                if (Event.current.type == EventType.Repaint)
                    origemPecaRede[i] = r;
                MaterialBancada(a.opcoes[i], sobre ? CrescerRede(r, 7f) : r, usada ? .2f : 1f, InclinacaoRede[i], sobre ? 12f : 6f);
                EtiquetaBancada(new Rect(r.x - 22, r.yMax + 6, 162, 30), a.opcoes[i], 12, sobre);
                if (AcaoTecido(toque, "rede:montar:" + i) && !usada)
                    EscolherOpcaoRoteiro(i);
            }

            for (int i = 0; i < a.resposta.Length; i++)
            {
                Rect r = new Rect(640f - 5 * 59f + i * 118f + 4, 500, 110, 88);
                bool errada = i < respostaAtividade.Count && i >= certas;
                RebaixoBancada(r, i < respostaAtividade.Count ? null : (i + 1).ToString(), errada);
                if (i < respostaAtividade.Count)
                {
                    float t = ChegadaPecaRede(i);
                    MaterialBancada(a.opcoes[respostaAtividade[i]], CaminhoPecaRede(respostaAtividade[i], CrescerRede(r, -8f), t), 1f, 0f, t < 1f ? 14f : 3f);
                }
            }
        }

        // 5 · A rede pronta na bancada e três detalhes ampliados dela, como por uma lente; conferir um cuidado põe o selo.
        private static readonly Rect[] DetalheRede =
        {
            new Rect(.36f, .22f, .28f, .28f),   // trama: o losango do meio
            new Rect(.02f, .60f, .30f, .40f),   // punhos: a ponta esquerda
            new Rect(.30f, .00f, .40f, .24f)    // acabamento: a varanda
        };

        private void BancadaFinalizar(MTMPuzzleTecido a)
        {
            var arte = ArteRede("rede_etapa_5");
            Rect mesa = new Rect(60, 152, 640, 436);
            float s = arte != null ? Mathf.Min(mesa.width / arte.width, mesa.height / arte.height) : 1f;
            Rect rede = arte != null ? new Rect(mesa.center.x - arte.width * s / 2f, mesa.center.y - arte.height * s / 2f, arte.width * s, arte.height * s) : mesa;
            if (arte != null)
                PecaBancada(arte, rede, 1f, 0f, 10f);
            else
                DesenharRedeEtapa(5, mesa);

            for (int i = 0; i < a.opcoes.Length && i < PontosCuidadoRede.Length; i++)
            {
                bool feito = respostaAtividade.Contains(i);
                foreach (var p in PontosCuidadoRede[i])
                {
                    Rect alvo = new Rect(rede.x + rede.width * p.x - 23, rede.y + rede.height * p.y - 23, 46, 46);
                    SeloBancada(alvo, feito, i);
                    if (AcaoTecido(alvo, "rede:cuidado:" + i + ":" + p.x))
                        EscolherOpcaoRoteiro(i);
                }
            }

            for (int i = 0; i < a.opcoes.Length; i++)
            {
                bool feito = respostaAtividade.Contains(i);
                Rect r = new Rect(744, 152 + i * 148, 470, 136);
                bool sobre = SobreRede(r);
                ArredondadoHUD(new Rect(r.x + 3, r.y + 5, r.width, r.height), new Color(.08f, .03f, .01f, .4f));
                ArredondadoHUD(r, feito ? ouro : AlfaTecido(ouro, sobre ? .8f : .4f));
                ArredondadoHUD(CrescerRede(r, feito ? -3f : -1f), new Color(.13f, .09f, .06f, .95f));
                Rect foto = new Rect(r.x + 14, r.y + 13, 170, 110);
                Fundo(foto, new Color(.42f, .25f, .13f, 1f));
                if (arte != null && i < DetalheRede.Length)
                {
                    Rect uv = DetalheRede[i];
                    float razao = foto.width / foto.height, atual = uv.width * arte.width / (uv.height * arte.height);
                    if (atual < razao)
                    {
                        float h = uv.height * atual / razao;
                        uv = new Rect(uv.x, uv.center.y - h / 2f, uv.width, h);
                    }
                    else
                    {
                        float w = uv.width * razao / atual;
                        uv = new Rect(uv.center.x - w / 2f, uv.y, w, uv.height);
                    }

                    GUI.DrawTextureWithTexCoords(foto, arte, uv, true);
                }

                BordaTecido(foto, AlfaTecido(claroUI, .55f), 2f);
                TextoTecido(new Rect(r.x + 204, r.y, 170, r.height), a.opcoes[i], 19, claroUI, true, TextAnchor.MiddleLeft);
                SeloBancada(new Rect(r.xMax - 78, r.center.y - 28, 56, 56), feito, i);
                if (AcaoTecido(r, "rede:lista:" + i))
                    EscolherOpcaoRoteiro(i);
            }
        }

        // Selo redondo: vazio, numerado e pulsando até ser conferido; depois, o selo de madeira cai como um carimbo.
        private void SeloBancada(Rect r, bool feito, int numero)
        {
            var selo = feito ? ArteRede("selo_conferido") : null;
            if (selo != null)
            {
                float t = ChegadaPecaRede(respostaAtividade.IndexOf(numero));
                PecaBancada(selo, CrescerRede(r, 4f + (1f - t) * r.width * .55f), Mathf.Clamp01(t * 2f), (1f - t) * -18f, 3f + (1f - t) * 16f);
                return;
            }

            float pulso = feito || MovimentoCalmoRede ? 0f : 2f * Mathf.Sin(Time.unscaledTime * 4f + numero);
            Rect d = CrescerRede(r, pulso);
            DiscoHUD(new Rect(d.x + 2, d.y + 4, d.width, d.height), new Color(0f, 0f, 0f, .4f));
            DiscoHUD(d, feito ? ouro : AlfaTecido(ouro, .9f));
            DiscoHUD(CrescerRede(d, -3f), feito ? new Color(.95f, .82f, .52f, 1f) : new Color(.15f, .1f, .06f, .92f));
            if (feito)
                IconeTecido("check", CrescerRede(d, -d.width * .14f), new Color(.2f, .1f, .04f, 1f));
            else
                TextoTecido(d, (numero + 1).ToString(), 18, ouro, true, TextAnchor.MiddleCenter);
        }
    }
}
