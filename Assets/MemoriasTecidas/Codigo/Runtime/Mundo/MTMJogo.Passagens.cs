using System;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Passagem entre lugares: a tela escurece, o Neto aparece na passagem do outro lado (a que leva de volta
    // para onde ele estava) e entra caminhando alguns passos enquanto a tela clareia e o nome do lugar aparece.
    public sealed partial class MTMJogo
    {
        private const float EscurecerPassagem = .28f, ClarearPassagem = .45f, AndarPassagem = .6f;
        // Distância da chegada até o anel da passagem de volta.
        private const float AfastamentoChegada = 2.4f;

        private int fasePassagem; // 0 parado, 1 escurecendo, 2 entrando
        private float inicioPassagem;
        private MTMPonto saidaPassagem;
        private Vector2 direcaoEntrada;

        private bool PassagemAtiva
        {
            get { return fasePassagem != 0; }
        }

        // Onde o Neto chega no destino de uma saída: ao lado da passagem que leva de volta, para dentro do lugar.
        // Sem passagem de volta, vale a chegada escrita na saída.
        private bool ChegadaDaSaida(MTMPonto saida, out Vector2 chegada, out Vector2 anel)
        {
            chegada = new Vector2(saida.dados.chegadaX, saida.dados.chegadaY);
            anel = chegada;
            var destino = Array.Find(regioes, r => r != null && r.dados != null && r.dados.id == saida.dados.destino);
            if (destino == null || destino.pontos == null || atual == null)
                return false;
            var volta = Array.Find(destino.pontos, p => p != null && p.dados != null && p.dados.tipo == "saida" && p.dados.destino == atual.dados.id);
            if (volta == null)
                return false;
            anel = volta.transform.position;
            Vector2 seguro = new Vector2(destino.dados.seguroX, destino.dados.seguroY);
            Vector2 dentro = seguro - anel;
            // A chegada escrita na saída já aponta para dentro do lugar; o ponto seguro é a reserva.
            Vector2 escrita = chegada - anel;
            Vector2 dir = escrita.sqrMagnitude > .25f && escrita.magnitude < 6f ? escrita.normalized : dentro.sqrMagnitude > .01f ? dentro.normalized : Vector2.up;
            chegada = anel + dir * AfastamentoChegada;
            return true;
        }

        // Usar uma saída: com a transição no jogo; no teste automático, direto.
        private bool PassarPor(MTMPonto saida)
        {
            if (saida == null || saida.dados == null || PassagemAtiva)
                return false;
            if (execucaoDeTeste && !gravandoTeste)
            {
                Vector2 chegada, anel;
                ChegadaDaSaida(saida, out chegada, out anel);
                return IrPara(saida.dados.destino, chegada);
            }

            if (!RegiaoLiberadaRoteiro(saida.dados.destino))
                return IrPara(saida.dados.destino, Vector2.zero); // só mostra o aviso de caminho fechado
            saidaPassagem = saida;
            fasePassagem = 1;
            inicioPassagem = Time.unscaledTime;
            Parar();
            return true;
        }

        // Chamado no Update. Devolve true enquanto a passagem toma conta do Neto.
        private bool AtualizarPassagem()
        {
            if (fasePassagem == 0)
                return false;
            float t = Time.unscaledTime - inicioPassagem;
            if (fasePassagem == 1)
            {
                movimento = Vector2.zero;
                if (corpo != null)
                    corpo.linearVelocity = Vector2.zero;
                if (t < EscurecerPassagem)
                    return true;
                var saida = saidaPassagem;
                saidaPassagem = null;
                Vector2 chegada, anel;
                bool temVolta = ChegadaDaSaida(saida, out chegada, out anel);
                // Começa um pouco dentro do anel e caminha até a chegada.
                Vector2 inicio = temVolta ? Vector2.Lerp(anel, chegada, .3f) : chegada;
                if (!IrPara(saida.dados.destino, inicio))
                {
                    fasePassagem = 0;
                    return false;
                }

                direcaoEntrada = temVolta ? (chegada - anel).normalized : Vector2.zero;
                fasePassagem = 2;
                inicioPassagem = Time.unscaledTime;
                return true;
            }

            // Entrando: alguns passos para dentro do lugar, sem o jogador precisar apertar nada.
            if (t < AndarPassagem && direcaoEntrada.sqrMagnitude > .01f)
            {
                movimento = direcaoEntrada * .8f;
                multiplicador = 1f;
                return true;
            }

            if (t >= ClarearPassagem)
                fasePassagem = 0;
            return t < AndarPassagem;
        }

        // Teste: cada passagem de fora tem a de volta, o Neto chega ao lado dela, e a saída fica no lado da tela
        // que aponta para o outro lugar no mapa da cidade (nunca no lado oposto).
        private void TestarLigacoes(Action<bool, string> anotar)
        {
            if (locaisMapaGuia.Count == 0)
                PrepararMapaGuiaUI();
            var origem = atual;
            int total = 0;
            var erradas = new System.Collections.Generic.List<string>();
            foreach (var r in regioes)
            {
                if (r == null || r.dados == null || r.dados.interior || r.pontos == null)
                    continue;
                foreach (var p in r.pontos)
                {
                    if (p == null || p.dados == null || p.dados.tipo != "saida")
                        continue;
                    var destino = Array.Find(regioes, x => x != null && x.dados != null && x.dados.id == p.dados.destino);
                    if (destino == null || destino.dados.interior)
                        continue;
                    total++;
                    atual = r;
                    Vector2 chegada, anel;
                    bool volta = ChegadaDaSaida(p, out chegada, out anel);
                    if (!volta || Vector2.Distance(chegada, anel) > 3f)
                    {
                        erradas.Add(r.dados.id + "→" + p.dados.destino + " sem volta");
                        continue;
                    }

                    MTMNoMapaGuia a, b;
                    if (!locaisMapaGuia.TryGetValue(r.dados.id, out a) || !locaisMapaGuia.TryGetValue(p.dados.destino, out b))
                        continue;
                    Vector2 noMapa = new Vector2(b.x - a.x, a.y - b.y).normalized;
                    Vector2 lado = DirecaoDaSaida(r, p.transform.position);
                    if (Vector2.Dot(noMapa, lado) < -.2f)
                        erradas.Add(r.dados.id + "→" + p.dados.destino + " no lado contrário");
                }
            }

            atual = origem;
            anotar(erradas.Count == 0 && total > 20, total + " passagens entre lugares seguem o mapa e têm volta ao lado"
                + (erradas.Count == 0 ? "" : ": " + string.Join(", ", erradas)));
        }

        // Escurecimento por cima de tudo (o letreiro do lugar aparece enquanto clareia).
        private void PassagemUI()
        {
            if (fasePassagem == 0)
                return;
            float t = Time.unscaledTime - inicioPassagem;
            float alfa = fasePassagem == 1 ? Mathf.SmoothStep(0f, 1f, t / EscurecerPassagem) : 1f - Mathf.SmoothStep(0f, 1f, t / ClarearPassagem);
            if (alfa <= 0f)
                return;
            Matrix4x4 m = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Fundo(new Rect(0, 0, Screen.width, Screen.height), new Color(.05f, .035f, .025f, alfa));
            GUI.matrix = m;
        }
    }
}
