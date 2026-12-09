using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Gravação de trechos do jogo, só no modo de fotos do teste (-telaTeste), para a apresentação do projeto:
    // ":gravar=<segundos>" guarda os quadros (15 por segundo, tempo de jogo fixo por quadro) numa pasta com o nome
    // do arquivo da foto; ":piloto" joga sozinho enquanto grava: nas lendas esquiva do chão vermelho, golpeia quando
    // ela cansa, acende as fogueiras na ordem inversa e segura L; no tear acha o pedal e a cor de cada linha.
    // Nada disso roda fora do teste nem grava preferências ou o save do jogador.
    public sealed partial class MTMJogo
    {
        private const int QuadrosPorSegundoGravacao = 15;
        private bool gravandoTeste, pilotoTeste, pilotoViuTearPronto;
        private Vector2 pilotoAndar;

        private IEnumerator GravarQuadros(string pasta, float segundos)
        {
            Directory.CreateDirectory(pasta);
            int total = Mathf.Max(1, Mathf.RoundToInt(segundos * QuadrosPorSegundoGravacao));
            Time.captureFramerate = QuadrosPorSegundoGravacao;
            gravandoTeste = true;
            if (pilotoTeste)
                StartCoroutine(PilotoTeste());
            try
            {
                for (int i = 0; i < total; i++)
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(pasta, "q" + i.ToString("00000") + ".jpg"), tex.EncodeToJPG(88));
                    Destroy(tex);
                }
            }
            finally
            {
                gravandoTeste = false;
                Time.captureFramerate = 0;
                MTMEntrada.MovimentoDeTeste = null;
                MTMEntrada.EscutaDeTeste = false;
            }

            Debug.Log("Gravação: " + total + " quadros em " + pasta);
        }

        // Um quadro do piloto por quadro de jogo, enquanto a gravação durar.
        private IEnumerator PilotoTeste()
        {
            float proximoGolpe = 0f, proximaTecla = 0f, proximoTear = 0f;
            while (gravandoTeste)
            {
                yield return null;
                MTMEntrada.EscutaDeTeste = false;
                if (EmConfronto && sessaoConfronto != null && confrontoAtual != null && !contandoConfronto && !encerrandoConfronto)
                {
                    PilotoConfronto(ref proximoGolpe, ref proximaTecla);
                    continue;
                }

                if (painel == "primeiro_fio" && sessaoTear != null && Time.time >= proximoTear)
                {
                    proximoTear = Time.time + PilotoTear();
                    continue;
                }

                if (painel == "banda")
                {
                    PilotoBanda();
                    continue;
                }

                if (!EmConfronto)
                    MTMEntrada.MovimentoDeTeste = pilotoAndar.sqrMagnitude > 0f && falas == null ? pilotoAndar : (Vector2?)null;
                if (falas != null && Time.time >= proximaTecla)
                {
                    proximaTecla = Time.time + 1.6f;
                    MTMEntrada.TeclaDeTeste = 'e';
                }
            }
        }

        private int pilotoNotaBanda;

        // Na banda: toca cada nota na hora, deixando passar uma a cada 23 (para aparecer um erro na gravação).
        // No convite começa; no resultado fica parado na tela.
        private void PilotoBanda()
        {
            if (faseBanda != 1 || sessaoBanda == null)
            {
                pilotoNotaBanda = 0;
                return;
            }

            float t = TempoBanda;
            var notas = sessaoBanda.Notas;
            while (pilotoNotaBanda < notas.Count && notas[pilotoNotaBanda].t <= t + .012f)
            {
                if (pilotoNotaBanda % 23 != 11)
                    MTMEntrada.TrilhasDeTeste |= 1 << notas[pilotoNotaBanda].trilha;
                pilotoNotaBanda++;
            }
        }

        private void PilotoConfronto(ref float proximoGolpe, ref float proximaTecla)
        {
            var s = sessaoConfronto;
            var c = confrontoAtual;
            if (s.Encerrado)
            {
                MTMEntrada.MovimentoDeTeste = null;
                return;
            }

            Vector2 rel = corpo.position - centroConfronto;
            Vector2 lenda = new Vector2(s.Ix, s.Iy);
            Vector2 ate = lenda - rel;
            Vector2 mover = Vector2.zero;
            switch (s.Fase)
            {
                case MTMFaseConfronto.Luta:
                case MTMFaseConfronto.Esquiva:
                    if (s.Estado == MTMEstadoInimigo.Preparando || s.Estado == MTMEstadoInimigo.Investindo)
                    {
                        // Sai da linha da investida, para o lado que fica mais perto do centro da arena.
                        Vector2 lado = new Vector2(-ate.y, ate.x).normalized;
                        if (Vector2.Dot(lado, -rel) < 0f)
                            lado = -lado;
                        // Para o lado e um pouco para longe dela: sai da faixa vermelha antes do disparo.
                        mover = (lado - ate.normalized * .35f).normalized;
                    }
                    else if (s.Estado == MTMEstadoInimigo.Cansado && s.Fase == MTMFaseConfronto.Luta)
                    {
                        if (ate.magnitude > 1.15f)
                            mover = ate.normalized;
                        else if (Time.time >= proximoGolpe)
                        {
                            proximoGolpe = Time.time + .45f;
                            MTMEntrada.GolpeDeTeste = true;
                        }
                    }
                    else if (ate.magnitude < 3.4f)
                        mover = -ate.normalized * .8f;
                    else if (rel.magnitude > c.raio * .55f)
                        mover = -rel.normalized * .6f;
                    break;

                case MTMFaseConfronto.Cerco:
                    int f = s.ProximaFogueira;
                    if (f >= 0 && c.fogueiras != null && f < c.fogueiras.Length)
                    {
                        Vector2 alvo = new Vector2(c.fogueiras[f].x, c.fogueiras[f].y) - rel;
                        if (alvo.magnitude > .9f)
                            mover = alvo.normalized;
                        else if (Time.time >= proximaTecla)
                        {
                            proximaTecla = Time.time + .6f;
                            MTMEntrada.TeclaDeTeste = 'e';
                        }
                    }

                    break;

                case MTMFaseConfronto.Escuta:
                    if (ate.magnitude > 2.8f)
                        mover = ate.normalized * .55f;
                    else
                        MTMEntrada.EscutaDeTeste = true;
                    break;
            }

            MTMEntrada.MovimentoDeTeste = mover;
        }

        // Escolhe o pedal e a cor que combinam com a amostra e passa a lançadeira, um passo por vez para ficar visível.
        // Devolve quanto esperar até o próximo passo.
        private float PilotoTear()
        {
            if (passandoTear)
                return .2f;
            if (nivelTearPronto || sessaoTear.Terminou)
            {
                // A amostra pronta (e a vitrine do fim) fica 3 s na tela antes de seguir.
                if (!pilotoViuTearPronto)
                {
                    pilotoViuTearPronto = true;
                    return 3f;
                }

                pilotoViuTearPronto = false;
                PassarOuConcluirPrimeiroFio();
                return 1.4f;
            }

            if (sessaoTear.Pedal >= 0 && sessaoTear.Cor >= 0 && sessaoTear.Combina)
            {
                PassarOuConcluirPrimeiroFio();
                return .9f;
            }

            int pedais = sessaoTear.NivelAtual.pedais.Length, cores = tearDados != null ? tearDados.cores.Length : 3;
            for (int p = 0; p < pedais; p++)
                for (int k = 0; k < cores; k++)
                {
                    if (!sessaoTear.PedalAutomatico)
                        sessaoTear.EscolherPedal(p);
                    sessaoTear.EscolherCor(k);
                    if (sessaoTear.Combina)
                        return .5f;
                }

            return .5f;
        }

        // Procissão gravada: Neto segue ao lado da cruz enquanto a gravação durar (o cortejo espera quem fica longe).
        private IEnumerator SeguirLiderTeste(MTMPonto lider, Vector2 deslocamento)
        {
            bool comecou = false;
            while (lider != null && (!comecou || gravandoTeste))
            {
                comecou |= gravandoTeste;
                if (etapaEscolta != null)
                    Reposicionar((Vector2)lider.transform.position + deslocamento);
                yield return null;
            }
        }

        // "demo:rede": os cinco passos de "Construindo a própria rede" resolvidos um a um, e no fim, se ela estiver ligada, o Neto deitado na
        // rede da oficina. Roda enquanto a gravação acontece.
        private IEnumerator DemoRedeTeste(MTMMissaoTecido missao)
        {
            while (!gravandoTeste)
                yield return null;
            foreach (var e in missao.etapas)
            {
                if (string.IsNullOrEmpty(e.atividade))
                    continue;
                AbrirAtividadeRoteiro(missao, e);
                yield return new WaitForSeconds(1.2f);
                var a = atividadeRoteiro;
                if (a == null)
                    continue;
                foreach (int r in a.resposta)
                {
                    EscolherOpcaoRoteiro(r);
                    yield return new WaitForSeconds(.55f);
                }

                yield return new WaitForSeconds(1.1f);
                if (!ConferirAtividadeRoteiro(a))
                {
                    LimparAtividadeRoteiro();
                    painel = "";
                    foreach (var ev in e.eventos)
                        estado.Concluir(ev);
                }

                while (falas != null)
                {
                    yield return new WaitForSeconds(1.4f);
                    Avancar();
                }

                yield return new WaitForSeconds(.4f);
            }

            estado.rede = true;
            AtualizarRedesArmadas();
            yield return new WaitForSeconds(.5f);
            foreach (var p in atual.pontos)
                if (p != null && p.dados != null && p.dados.tipo == TipoRedeArmada && p.gameObject.activeInHierarchy)
                {
                    Reposicionar((Vector2)p.transform.position + new Vector2(0f, -1.2f));
                    yield return new WaitForSeconds(.8f);
                    DeitarNaRede(p);
                    break;
                }
        }
    }
}
