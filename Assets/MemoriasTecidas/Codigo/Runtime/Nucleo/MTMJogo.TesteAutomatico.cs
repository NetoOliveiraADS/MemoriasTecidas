using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Teste automático do jogo, ligado só com "-testeAutomatico <pasta>" na linha de comando:
    // percorre as regiões e fotografa cada uma, abre as leituras da Sala das Memórias (no Memorial da Carnaúba), confere se os
    // moradores andam (de perfil, virados para onde vão) e freiam perto do jogador e se os móveis novos
    // bloqueiam a passagem, e anota
    // qualquer erro. Não carrega nem grava o progresso e não mexe nas preferências. No fim fecha o
    // jogo (código 1 se algo falhou) e deixa relatorio.txt e as fotos na pasta pedida.
    // Com "-telaTeste <página> <arquivo.png>", só abre a tela inicial ("inicio") ou uma página dos menus
    // (sobre, creditos, ajuda...) sobre ela, salva uma imagem da tela e fecha. Atenção: ao fechar, o Windows guarda o tamanho
    // de janela usado (ex.: -screen-fullscreen 0 -screen-width 1280); exporte e reimporte a chave
    // HKCU\Software\Equipe Memórias Tecidas\Memórias Tecidas em volta da execução para não mudar o do jogador.
    public sealed partial class MTMJogo
    {
        private string pastaTeste;

        // Verdadeiro nas execuções de teste e de fotos: elas mudam zoom, lanterna e telas à vontade, e nada disso
        // pode ficar gravado nas preferências do jogador (ver as funções Salvar...Preferencias e AlternarLanterna).
        private bool execucaoDeTeste, vistaInteiraTeste;

        private void PrepararTesteAutomatico()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-testeAutomatico")
                    pastaTeste = args[i + 1];
                if (args[i] == "-telaTeste" && i + 2 < args.Length && args[i + 2].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    carregarProgresso = false;
                    execucaoDeTeste = true;
                    StartCoroutine(FotografarTelaTeste(args[i + 1], args[i + 2]));
                    return;
                }
            }

            if (string.IsNullOrEmpty(pastaTeste))
                return;
            carregarProgresso = false;
            execucaoDeTeste = true;
            Directory.CreateDirectory(pastaTeste);
            StartCoroutine(RodarTesteAutomatico());
        }

        private IEnumerator FotografarTelaTeste(string pagina, string arquivo)
        {
            // A foto não pode travar se outra janela ganhar o foco: sem isto o jogo pausa e nunca fecha.
            Application.runInBackground = true;
            float limite = Time.realtimeSinceStartup + 90f;
            while (!pronto && Time.realtimeSinceStartup < limite)
                yield return null;
            yield return new WaitForSecondsRealtime(1f);
            // "<página>:alternar": depois da foto, troca o modo de tela e volta (o log anota cada modo).
            bool alternar = pagina.EndsWith(":alternar", StringComparison.Ordinal);
            if (alternar)
                pagina = pagina.Substring(0, pagina.Length - ":alternar".Length);
            // ":zoom=<distância>" e ":espera=<segundos>" (opcionais, em qualquer página): a distância da câmera
            // e uma espera a mais antes da foto. Saem do texto da página antes de montar a cena.
            // ":semhud": a foto sem a interface (só o cenário).
            float zoomFoto = -1f, esperaFoto = 0f, gravarFoto = 0f;
            bool semHudFoto = false, ocultarFoto = false;
            int olharFoto = -1, bannerFoto = 0;
            var partesFoto = new System.Collections.Generic.List<string>(pagina.Split(':'));
            for (int i = partesFoto.Count - 1; i >= 0; i--)
            {
                if (partesFoto[i].StartsWith("zoom=", StringComparison.Ordinal))
                    float.TryParse(partesFoto[i].Substring(5), NumberStyles.Float, CultureInfo.InvariantCulture, out zoomFoto);
                else if (partesFoto[i].StartsWith("espera=", StringComparison.Ordinal))
                    float.TryParse(partesFoto[i].Substring(7), NumberStyles.Float, CultureInfo.InvariantCulture, out esperaFoto);
                else if (partesFoto[i] == "semhud")
                    semHudFoto = true;
                // ":ocultar": a interface oculta como o jogador a vê (só o botão de mostrar).
                else if (partesFoto[i] == "ocultar")
                    ocultarFoto = true;
                // ":banner" (ou ":banner=novo"): o nome do lugar aberto no alto da tela, como na chegada
                // (com "novo", o rótulo "Novo lugar" e a descrição da primeira visita).
                else if (partesFoto[i] == "banner" || partesFoto[i] == "banner=novo")
                    bannerFoto = partesFoto[i] == "banner" ? 1 : 2;
                // ":olhar=<0 a 7>": o Neto parado virado para essa direção (0 baixo, 4 cima, 2 esquerda, 6 direita).
                else if (partesFoto[i].StartsWith("olhar=", StringComparison.Ordinal))
                    int.TryParse(partesFoto[i].Substring(6), out olharFoto);
                // ":gravar=<segundos>": grava um trecho em quadros (MTMJogo.Gravacao); ":piloto": joga sozinho enquanto grava.
                else if (partesFoto[i].StartsWith("gravar=", StringComparison.Ordinal))
                    float.TryParse(partesFoto[i].Substring(7), NumberStyles.Float, CultureInfo.InvariantCulture, out gravarFoto);
                else if (partesFoto[i] == "piloto")
                    pilotoTeste = true;
                // ":inteiro": a câmera mostra a região toda (para planejar o cenário).
                else if (partesFoto[i] == "inteiro")
                    vistaInteiraTeste = true;
                // ":andar=x,y": o piloto empurra o Neto nessa direção (para gravar uma passagem entre lugares).
                else if (partesFoto[i].StartsWith("andar=", StringComparison.Ordinal))
                {
                    string[] xy = partesFoto[i].Substring(6).Split(',');
                    pilotoTeste = true;
                    pilotoAndar = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                }
                // ":lanterna=0" ou ":lanterna=1": a lanterna do Neto desligada ou ligada (só nesta execução).
                else if (partesFoto[i].StartsWith("lanterna=", StringComparison.Ordinal))
                    lanternaLigada = partesFoto[i].EndsWith("1", StringComparison.Ordinal);
                else
                    continue;
                partesFoto.RemoveAt(i);
            }

            pagina = string.Join(":", partesFoto);
            inicioAbertoUI = true;
            retornoOpcoesUI = "inicio";
            painel = pagina == "inicio" ? "" : pagina; // "inicio": a própria tela inicial
            // "diario:<aba>": o caderno numa aba; os encontros contam como vividos só nesta execução (nada é salvo).
            if (pagina.StartsWith("diario:", StringComparison.Ordinal))
            {
                painel = "diario";
                abaCaderno = pagina.Substring(7);
                // "diario:<aba>:ate=<missão>": a jornada avançada até o começo dessa missão.
                int ate = abaCaderno.IndexOf(":ate=", StringComparison.Ordinal);
                if (ate >= 0)
                {
                    var missaoLimite = MissaoTecido(abaCaderno.Substring(ate + 5));
                    abaCaderno = abaCaderno.Substring(0, ate);
                    if (missaoLimite != null)
                        ConcluirAteTeste(null, missaoLimite.etapas[0]);
                }
                foreach (var r in regioes)
                    if (r != null && r.pontos != null)
                        foreach (var p in r.pontos)
                            if (p != null && p.dados != null && !string.IsNullOrEmpty(p.dados.evento))
                                estado.Concluir(p.dados.evento);
                // As etapas das primeiras missões também, para a aba Memórias ter registros.
                if (tramaTecida != null && tramaTecida.missoes != null)
                    for (int m = 0; m < tramaTecida.missoes.Length && m < 4; m++)
                        if (tramaTecida.missoes[m].etapas != null)
                            foreach (var e in tramaTecida.missoes[m].etapas)
                                if (e.eventos != null)
                                    foreach (var ev in e.eventos)
                                        estado.Concluir(ev);
            }
            // "foto_viva:<id>": a atividade da foto antiga aberta no próprio lugar, já com uma diferença achada.
            if (pagina.StartsWith("foto_viva:", StringComparison.Ordinal))
            {
                string id = pagina.Substring("foto_viva:".Length);
                var f = memoriaViva != null && memoriaViva.fotos != null ? Array.Find(memoriaViva.fotos, x => x != null && x.id == id) : null;
                if (f != null)
                {
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + f.regiao);
                    if (!string.IsNullOrEmpty(f.requer))
                        estado.Concluir(f.requer);
                    IrParaPontoSeguro(f.regiao);
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    var ponto = PontoTecido(f.regiao, PrefixoPontoVivo + f.id);
                    if (ponto != null)
                        Reposicionar((Vector2)ponto.transform.position + Vector2.down * .5f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    AbrirFotoViva(f);
                    AcharDiferencaViva(0);
                }
            }

            // "entrevista_viva:<id>": a entrevista aberta no lugar, depois da primeira pergunta.
            if (pagina.StartsWith("entrevista_viva:", StringComparison.Ordinal))
            {
                string id = pagina.Substring("entrevista_viva:".Length);
                var e = memoriaViva != null && memoriaViva.entrevistas != null ? Array.Find(memoriaViva.entrevistas, x => x != null && x.id == id) : null;
                if (e != null)
                {
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + e.regiao);
                    if (!string.IsNullOrEmpty(e.requer))
                        estado.Concluir(e.requer);
                    IrParaPontoSeguro(e.regiao);
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    var ponto = PontoTecido(e.regiao, PrefixoPontoVivo + e.id);
                    if (ponto != null)
                        Reposicionar((Vector2)ponto.transform.position + Vector2.down * .5f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    AbrirEntrevistaViva(e);
                    for (int passo = 0; passo < 12 && falas != null && painel != "entrevista_viva"; passo++)
                    {
                        Avancar();
                        yield return null;
                    }

                    EscolherEntrevistaViva(0);
                }
            }

            // "jogo:<região>[:noite][:perto]": o jogo rodando na região, com o HUD na tela.
            // "conversa:<região>:<ponto>": Neto ao lado da pessoa, com a conversa aberta (câmera perto).
            // Só nesta execução: a distância da câmera não é gravada nas preferências.
            bool jogo = pagina.StartsWith("jogo:", StringComparison.Ordinal), conversa = pagina.StartsWith("conversa:", StringComparison.Ordinal);
            if (jogo || conversa)
            {
                string[] partes = pagina.Split(':');
                // "ate=<missão>" (opcional): a jornada avançada até o começo dessa missão.
                string ateJogo = Array.Find(partes, p => p.StartsWith("ate=", StringComparison.Ordinal));
                var missaoAte = ateJogo != null ? MissaoTecido(ateJogo.Substring(4)) : null;
                if (missaoAte != null)
                    ConcluirAteTeste(null, missaoAte.etapas[0]);
                // "evento=<id>" (opcional): marca esse acontecimento como vivido só nesta execução (ex.: cf_curupira).
                foreach (var parte in partes)
                    if (parte.StartsWith("evento=", StringComparison.Ordinal))
                        estado.Concluir(parte.Substring(7));
                inicioAbertoUI = false;
                jornadaIniciadaUI = true;
                possuiJornadaUI = true;
                painel = "";
                estado.Concluir("visitou_" + partes[1]);
                IrParaPontoSeguro(partes[1]);
                if (missaoAte != null)
                    AtualizarVisibilidadeRoteiro();
                estado.relogio = Array.IndexOf(partes, "noite") > 0 ? .9f : .42f;
                if (conversa || Array.IndexOf(partes, "perto") > 0)
                    zoomPreferido = .65f;
                yield return new WaitForSecondsRealtime(3f);
                LimparPainelTeste();
                // "em=x,y" (opcional): põe o Neto nesse ponto da região antes da foto.
                string em = Array.Find(partes, p => p.StartsWith("em=", StringComparison.Ordinal));
                if (em != null)
                {
                    var xy = em.Substring(3).Split(',');
                    Reposicionar(new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)));
                    yield return new WaitForSecondsRealtime(1.5f);
                }

                // "placa=<parte do nome>" (opcional): o Neto ao lado da placa de direção da região que tem esse nome.
                string placa = Array.Find(partes, p => p.StartsWith("placa=", StringComparison.Ordinal));
                if (placa != null && atual != null)
                {
                    string procura = placa.Substring(6);
                    foreach (var t in atual.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith("Placa ·", StringComparison.Ordinal) && t.name.IndexOf(procura, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Debug.Log("[Foto] placa " + t.name + " em " + t.position);
                            Reposicionar((Vector2)t.position + new Vector2(1.5f, .4f));
                            yield return new WaitForSecondsRealtime(1.5f);
                            break;
                        }
                }

                // "ponto=<id ou tipo>" (opcional): o Neto parado perto desse ponto, para o HUD mostrar a ação dele
                // ("Conversar", "Ir para ...", "Descansar"). Numa saída, fica do lado de dentro, antes do anel.
                string pontoFoto = Array.Find(partes, p => p.StartsWith("ponto=", StringComparison.Ordinal));
                if (pontoFoto != null && atual != null && atual.pontos != null)
                {
                    string procura = pontoFoto.Substring(6);
                    var alvo = Array.Find(atual.pontos, p => p != null && p.dados != null && p.gameObject.activeInHierarchy && (p.dados.id == procura || p.dados.tipo == procura));
                    if (alvo != null)
                    {
                        Vector2 pos = alvo.transform.position;
                        Vector2 dentro = alvo.dados.tipo == "saida" ? ((Vector2)atual.transform.position - pos).normalized * 1.6f : new Vector2(1.2f, -.6f);
                        Reposicionar(pos + dentro);
                        Debug.Log("[Foto] ponto " + alvo.dados.id + " em " + pos);
                        yield return new WaitForSecondsRealtime(1.5f);
                    }
                    else
                        Debug.LogWarning("[Foto] ponto não encontrado: " + procura);
                }

                // "pegar=<id do ponto>" (opcional): o Neto pega esse objeto do chão (fala até o fim);
                // "bolsa" (opcional): e a bolsa aberta em Lembranças na foto.
                string pegar = Array.Find(partes, p => p.StartsWith("pegar=", StringComparison.Ordinal));
                if (pegar != null)
                {
                    AtualizarVisibilidadeRoteiro();
                    var obj = PontoTecido(partes[1], pegar.Substring(6));
                    Debug.Log("[Foto] pegar " + pegar.Substring(6) + ": " + (obj == null ? "não existe" : obj.gameObject.activeInHierarchy ? "visível" : "escondido"));
                    if (obj != null && obj.gameObject.activeInHierarchy)
                    {
                        Reposicionar((Vector2)obj.transform.position + new Vector2(0f, -1.1f));
                        yield return new WaitForSecondsRealtime(1f);
                        Interagir(obj);
                        for (int k = 0; k < 40 && falas != null; k++)
                        {
                            yield return new WaitForSecondsRealtime(.05f);
                            Avancar();
                        }

                        yield return new WaitForSecondsRealtime(.6f);
                        AtualizarVisibilidadeRoteiro();
                        yield return null;
                        Debug.Log("[Foto] depois de pegar: no chão " + obj.gameObject.activeInHierarchy + ", na bolsa " + MTMTrama.Quantidade(estado, ColecionavelRoteiro[obj.dados.id]) + ", item na lista " + Array.Exists(tramaTecida.itens, x => x.id == ColecionavelRoteiro[obj.dados.id]) + ", falas " + (falas != null));
                    }
                }

                if (Array.IndexOf(partes, "bolsa") > 0)
                {
                    painel = "bolsa";
                    abaBolsa = "lembranca";
                    yield return new WaitForSecondsRealtime(.8f);
                }

                // "bicicleta" (opcional): o Neto sobe na bicicleta parada mais próxima;
                // "pedalar=dx,dy" (opcional): e segue pedalando nessa direção (como se a tecla estivesse apertada) na foto.
                if (Array.IndexOf(partes, "bicicleta") > 0)
                {
                    MontarBicicletaMaisProxima();
                    yield return new WaitForSecondsRealtime(1f);
                    string pedalar = Array.Find(partes, p => p.StartsWith("pedalar=", StringComparison.Ordinal));
                    if (pedalar != null && DeBicicleta)
                    {
                        var d = pedalar.Substring(8).Split(',');
                        MTMEntrada.MovimentoDeTeste = new Vector2(float.Parse(d[0], CultureInfo.InvariantCulture), float.Parse(d[1], CultureInfo.InvariantCulture)).normalized;
                        yield return new WaitForSecondsRealtime(.7f);
                    }
                }

                // "rede" (opcional): a rede da missão 13 já pronta (só nesta execução), para os lugares dela aparecerem;
                // "deitar": e o Neto deita na rede armada mais próxima.
                if (Array.IndexOf(partes, "rede") > 0 || Array.IndexOf(partes, "deitar") > 0)
                {
                    estado.rede = true;
                    AtualizarRedesArmadas();
                    yield return new WaitForSecondsRealtime(.5f);
                    if (Array.IndexOf(partes, "deitar") > 0)
                    {
                        MTMPonto rede = null;
                        foreach (var p in atual.pontos)
                            if (p != null && p.dados != null && p.dados.tipo == TipoRedeArmada && p.gameObject.activeInHierarchy &&
                                (rede == null || Vector2.Distance(corpo.position, p.transform.position) < Vector2.Distance(corpo.position, rede.transform.position)))
                                rede = p;
                        if (rede != null)
                            DeitarNaRede(rede);
                        yield return new WaitForSecondsRealtime(2.5f);
                    }
                }

                var pessoa = conversa && partes.Length > 2 ? PontoTecido(partes[1], partes[2]) : null;
                if (pessoa != null)
                {
                    Reposicionar((Vector2)pessoa.transform.position + new Vector2(1.2f, -.6f));
                    yield return new WaitForSecondsRealtime(1.5f);
                    Interagir(pessoa);
                }

                yield return new WaitForSecondsRealtime(1.5f);
            }

            // "medir:<regiao>:<segundos>[:bicicleta]": anda (ou pedala) em círculo pela região e grava, em <arquivo>.txt,
            // o tempo dos quadros: média, os mais lentos e onde cada travada (> 50 ms) aconteceu.
            if (pagina.StartsWith("medir:", StringComparison.Ordinal))
            {
                string[] partesMedir = pagina.Split(':');
                float segundos;
                float.TryParse(partesMedir[2], NumberStyles.Float, CultureInfo.InvariantCulture, out segundos);
                inicioAbertoUI = false;
                jornadaIniciadaUI = true;
                possuiJornadaUI = true;
                painel = "";
                estado.Concluir("visitou_" + partesMedir[1]);
                IrParaPontoSeguro(partesMedir[1]);
                yield return new WaitForSecondsRealtime(3f);
                LimparPainelTeste();
                bool deBike = Array.IndexOf(partesMedir, "bicicleta") > 0;
                if (deBike)
                    MontarBicicletaMaisProxima();
                yield return new WaitForSecondsRealtime(1f);
                var tempos = new List<float>();
                var travadas = new List<string>();
                int coletas = GC.CollectionCount(0);
                float fimMedir = Time.realtimeSinceStartup + segundos, angulo = 0f;
                while (Time.realtimeSinceStartup < fimMedir)
                {
                    angulo += Time.unscaledDeltaTime * .7f;
                    MTMEntrada.MovimentoDeTeste = new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo));
                    yield return null;
                    float ms = Time.unscaledDeltaTime * 1000f;
                    tempos.Add(ms);
                    if (ms > 50f)
                        travadas.Add(string.Format(CultureInfo.InvariantCulture, "{0:0} ms em ({1:0.0}, {2:0.0}) · região {3} · {4:0.0} s",
                            ms, corpo.position.x, corpo.position.y, atual != null ? atual.dados.id : "?", segundos - (fimMedir - Time.realtimeSinceStartup)));
                }

                MTMEntrada.MovimentoDeTeste = null;
                var ordenados = new List<float>(tempos);
                ordenados.Sort();
                float media = 0f;
                foreach (var t in tempos)
                    media += t;
                media /= Mathf.Max(1, tempos.Count);
                var texto = new System.Text.StringBuilder();
                texto.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} · {1} · {2} quadros · média {3:0.0} ms · p95 {4:0.0} ms · p99 {5:0.0} ms · pior {6:0.0} ms",
                    pagina, deBike ? (DeBicicleta ? "de bicicleta" : "bicicleta NÃO montada") : "a pé", tempos.Count, media,
                    ordenados.Count > 0 ? ordenados[(int)(ordenados.Count * .95f)] : 0f, ordenados.Count > 0 ? ordenados[(int)(ordenados.Count * .99f)] : 0f,
                    ordenados.Count > 0 ? ordenados[ordenados.Count - 1] : 0f));
                texto.AppendLine("quadros > 33 ms: " + tempos.FindAll(t => t > 33f).Count + " · > 50 ms: " + travadas.Count + " · coletas de lixo: " + (GC.CollectionCount(0) - coletas));
                foreach (var t in travadas)
                    texto.AppendLine("  " + t);
                File.WriteAllText(Path.ChangeExtension(Path.GetFullPath(arquivo), ".txt"), texto.ToString());
            }

            // "procissao:<segundos>": a missão da procissão (13) na caminhada em volta da Matriz, depois de andar esse tempo
            // com Neto ao lado do cortejo (câmera perto).
            if (pagina.StartsWith("procissao:", StringComparison.Ordinal))
            {
                // "procissao:<segundos>:limpo:<zoom>:<dx>:<dy>": sem interface, com Neto deslocado do líder (para capa e figuras).
                string[] partesProc = pagina.Split(':');
                float segundos;
                float.TryParse(partesProc[1], NumberStyles.Float, CultureInfo.InvariantCulture, out segundos);
                bool limpo = partesProc.Length > 2 && partesProc[2] == "limpo";
                float zoomProc = .75f, dxProc = 0f, dyProc = -1.6f;
                if (limpo && partesProc.Length > 5)
                {
                    float.TryParse(partesProc[3], NumberStyles.Float, CultureInfo.InvariantCulture, out zoomProc);
                    float.TryParse(partesProc[4], NumberStyles.Float, CultureInfo.InvariantCulture, out dxProc);
                    float.TryParse(partesProc[5], NumberStyles.Float, CultureInfo.InvariantCulture, out dyProc);
                }
                var m08 = MissaoTecido("m08");
                MTMEtapaTecido caminhada = null;
                foreach (var m in tramaTecida.missoes)
                {
                    foreach (var e in m.etapas)
                    {
                        if (m == m08 && e.acao == "escolta")
                        {
                            caminhada = e;
                            break;
                        }

                        foreach (var ev in e.eventos)
                            estado.Concluir(ev);
                    }

                    if (m == m08)
                        break;
                }

                inicioAbertoUI = false;
                jornadaIniciadaUI = true;
                possuiJornadaUI = true;
                painel = "";
                estado.Concluir("visitou_praca");
                IrParaPontoSeguro("praca");
                estado.relogio = .42f;
                zoomPreferido = zoomProc;
                yield return new WaitForSecondsRealtime(2f);
                LimparPainelTeste();
                AtualizarVisibilidadeRoteiro();
                var lider = caminhada != null ? PontoTecido("praca", caminhada.ponto) : null;
                if (lider != null)
                {
                    // A janela pode perder o foco durante a espera; sem foco o jogo para.
                    StartCoroutine(ManterFocoNoTeste());
                    IniciarEscoltaRoteiro(m08, caminhada);
                    float fim = Time.realtimeSinceStartup + segundos;
                    while (Time.realtimeSinceStartup < fim && etapaEscolta != null)
                    {
                        // Neto anda ao lado da cruz, um pouco para baixo na tela.
                        Reposicionar((Vector2)lider.transform.position + new Vector2(dxProc, dyProc));
                        yield return null;
                    }

                    LimparPainelTeste();
                    // Numa gravação, Neto continua acompanhando a cruz enquanto grava.
                    if (gravarFoto > 0f)
                        StartCoroutine(SeguirLiderTeste(lider, new Vector2(dxProc, dyProc)));
                }

                if (limpo)
                {
                    interfaceVisivel = false;
                    fotoSemInterface = true;
                }
                yield return new WaitForSecondsRealtime(.5f);
            }

            // "tela:<nome>": telas que só abrem durante a jornada (abertura, pausa, receita, tear, atividade).
            if (pagina.StartsWith("tela:", StringComparison.Ordinal))
            {
                string qual = pagina.Substring("tela:".Length);
                // "tela:abertura:<segundos>": a abertura depois desse tempo (para fotografar um quadro adiante).
                float esperaAbertura = 2.5f;
                if (qual.StartsWith("abertura:", StringComparison.Ordinal) && !qual.StartsWith("abertura:quadro=", StringComparison.Ordinal))
                {
                    float.TryParse(qual.Substring(9), NumberStyles.Float, CultureInfo.InvariantCulture, out esperaAbertura);
                    qual = "abertura";
                }

                // "tela:abertura:quadro=<n>": vai direto ao quadro n da abertura (0 = o primeiro).
                int quadroAbertura = 0;
                if (qual.StartsWith("abertura:quadro=", StringComparison.Ordinal))
                {
                    int.TryParse(qual.Substring(16), out quadroAbertura);
                    qual = "abertura";
                }

                if (qual == "abertura")
                {
                    inicioAbertoUI = false;
                    IniciarPrologo();
                    StartCoroutine(ManterFocoNoTeste());
                    for (int q = 0; q < quadroAbertura; q++)
                    {
                        yield return new WaitForSecondsRealtime(.5f);
                        AvancarPrologo();
                    }

                    yield return new WaitForSecondsRealtime(esperaAbertura);
                }
                else
                {
                    var m08 = MissaoTecido("m08");
                    var ordem = Array.Find(m08.etapas, e => e.acao == "atividade");
                    // Receita: tudo até a montagem da rede (missão 12), para a bolsa ter os materiais.
                    if (qual == "receita" || qual == "bolsa")
                        ConcluirAteTeste(null, MissaoTecido("m13").etapas[0]);
                    else
                        ConcluirAteTeste(null, ordem);
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    // "passagens": lista no log cada saída, a chegada dela e onde fica a passagem de volta.
                    if (qual == "passagens")
                        foreach (var r in regioes)
                        {
                            if (r == null || r.pontos == null)
                                continue;
                            foreach (var p in r.pontos)
                            {
                                if (p == null || p.dados == null || p.dados.tipo != "saida")
                                    continue;
                                var destino = Array.Find(regioes, x => x != null && x.dados.id == p.dados.destino);
                                MTMPonto volta = destino == null || destino.pontos == null ? null
                                    : Array.Find(destino.pontos, x => x != null && x.dados != null && x.dados.tipo == "saida" && x.dados.destino == r.dados.id);
                                Vector2 chegada = new Vector2(p.dados.chegadaX, p.dados.chegadaY);
                                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                                    "[Passagem] {0} -> {1} | saida {2} em ({3:0.0};{4:0.0}) | chegada ({5:0.0};{6:0.0}) | volta {7} em ({8:0.0};{9:0.0}) dist {10:0.0} | centro destino ({11:0.0};{12:0.0}) interior={13}",
                                    r.dados.id, p.dados.destino, p.dados.id, p.transform.position.x, p.transform.position.y, chegada.x, chegada.y,
                                    volta != null ? volta.dados.id : "-", volta != null ? volta.transform.position.x : 0f, volta != null ? volta.transform.position.y : 0f,
                                    volta != null ? Vector2.Distance(chegada, volta.transform.position) : -1f,
                                    destino != null ? destino.transform.position.x : 0f, destino != null ? destino.transform.position.y : 0f, destino != null && destino.dados.interior));
                            }
                        }

                    // "caminhantes": só a conferência dos moradores que andam pela Rua do Comércio, três vezes, no log.
                    if (qual == "caminhantes")
                        for (int vez = 0; vez < 3; vez++)
                            yield return TestarCaminhantes("rua", "Rua do Comércio", (ok, msg) => Debug.Log("[Caminhantes] " + (ok ? "OK " : "FALHA ") + msg));
                    bool tear = qual == "tear" || qual == "tear_extra";
                    // O tear do primeiro fio pede a amostra já observada (senão não conclui no fim);
                    // "tear_extra": a abertura já concluída, e o tear abre direto na amostra extra.
                    if (tear)
                    {
                        estado.Concluir(MTMPrimeiroFio.Convite);
                        estado.Concluir(MTMPrimeiroFio.Observou);
                        if (qual == "tear_extra")
                            estado.Concluir(MTMPrimeiroFio.Teceu);
                    }

                    // "banda": o convite do maestro na praça em festa; "banda_tocar": já tocando (com ":piloto" o
                    // piloto das gravações toca as notas).
                    bool banda = qual == "banda" || qual == "banda_tocar";
                    if (banda)
                    {
                        estado.Concluir(tramaTecida.eventoFesta);
                        AtualizarVisibilidadeRoteiro();
                    }

                    string lugar = tear ? "entrada" : "praca";
                    estado.Concluir("visitou_" + lugar);
                    IrParaPontoSeguro(lugar);
                    estado.relogio = .45f;
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    if (qual == "pausa")
                        painel = "pausa";
                    else if (qual == "bolsa")
                        painel = "bolsa";
                    else if (qual == "receita")
                        painel = "receita";
                    else if (tear)
                        AbrirPrimeiroFio();
                    else if (banda)
                    {
                        AbrirBanda();
                        if (qual == "banda_tocar")
                        {
                            yield return null;
                            ComecarBanda();
                        }
                    }
                    else if (qual == "atividade")
                        AbrirAtividadeRoteiro(m08, ordem);
                    yield return new WaitForSecondsRealtime(.8f);
                }
            }

            // "demo:rede": "Construindo a própria rede" resolvida passo a passo durante uma gravação (MTMJogo.Gravacao).
            if (pagina == "demo:rede")
            {
                var redeM = MissaoTecido("m13");
                var primeira = redeM != null ? Array.Find(redeM.etapas, x => !string.IsNullOrEmpty(x.atividade)) : null;
                if (primeira != null)
                {
                    ConcluirAteTeste(null, primeira);
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + primeira.regiao);
                    IrParaPontoSeguro(primeira.regiao);
                    estado.relogio = .45f;
                    zoomPreferido = .8f;
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    var tear = PontoTecido(primeira.regiao, primeira.ponto);
                    if (tear != null)
                        Reposicionar((Vector2)tear.transform.position + new Vector2(0f, -1.4f));
                    StartCoroutine(DemoRedeTeste(redeM));
                    yield return new WaitForSecondsRealtime(1f);
                }
            }

            // "etapa:<missão>:<número>": a jornada parada nessa etapa (1 = primeira), com Neto ao lado do ponto dela.
            if (pagina.StartsWith("etapa:", StringComparison.Ordinal))
            {
                string[] partes = pagina.Split(':');
                var missao = MissaoTecido(partes[1]);
                int indice;
                int.TryParse(partes[2], out indice);
                var alvo = missao != null && indice >= 1 && indice <= missao.etapas.Length ? missao.etapas[indice - 1] : null;
                if (alvo != null)
                {
                    ConcluirAteTeste(null, alvo);
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + alvo.regiao);
                    IrParaPontoSeguro(alvo.regiao);
                    // "etapa:<missão>:<n>:noite": a mesma etapa à noite.
                    estado.relogio = Array.IndexOf(partes, "noite") > 2 ? .9f : .45f;
                    zoomPreferido = .7f;
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    AtualizarVisibilidadeRoteiro();
                    var p = PontoTecido(alvo.regiao, alvo.ponto);
                    if (p != null)
                        Reposicionar((Vector2)p.transform.position + new Vector2(-1.3f, -.8f));
                    yield return new WaitForSecondsRealtime(1.5f);
                    // "etapa:<missão>:<n>:falar": já com a conversa da etapa aberta.
                    if (p != null && Array.IndexOf(partes, "falar") > 2)
                    {
                        Interagir(p);
                        yield return new WaitForSecondsRealtime(1f);
                    }

                    // "etapa:<missão>:<n>:atividade": já com a tela da atividade da etapa aberta (ex.: os passos da rede).
                    if (Array.IndexOf(partes, "atividade") > 2 && !string.IsNullOrEmpty(alvo.atividade))
                    {
                        AbrirAtividadeRoteiro(missao, alvo);
                        // "resposta=0,1,2" (opcional): já com essas escolhas feitas, na ordem.
                        string resposta = Array.Find(partes, x => x.StartsWith("resposta=", StringComparison.Ordinal));
                        if (resposta != null)
                            foreach (var n in resposta.Substring(9).Split(','))
                            {
                                int escolha;
                                if (int.TryParse(n, out escolha))
                                    EscolherOpcaoRoteiro(escolha);
                            }
                        yield return new WaitForSecondsRealtime(1f);
                    }
                }
            }

            // "missao_concluida": a missão da procissão (13) terminando com o Padre Ducéu (aviso de missão concluída e vinheta).
            // "encerramento": a reunião final da missão 24 na Praça Matriz, com as últimas falas do capítulo.
            if (pagina == "missao_concluida" || pagina == "encerramento")
            {
                bool fim = pagina == "encerramento";
                var missao = MissaoTecido(fim ? "m24" : "m08");
                var ultima = missao.etapas[missao.etapas.Length - 1];
                ConcluirAteTeste(missao, ultima);
                inicioAbertoUI = false;
                jornadaIniciadaUI = true;
                possuiJornadaUI = true;
                painel = "";
                estado.Concluir("visitou_praca");
                estado.Concluir(tramaTecida.eventoFesta);
                IrParaPontoSeguro("praca");
                estado.relogio = fim ? .7f : .45f;
                zoomPreferido = .8f;
                yield return new WaitForSecondsRealtime(2f);
                LimparPainelTeste();
                AtualizarVisibilidadeRoteiro();
                var p = PontoTecido(ultima.regiao, ultima.ponto);
                if (p != null)
                    Reposicionar((Vector2)p.transform.position + new Vector2(fim ? 0f : 1.4f, -2.2f));
                yield return new WaitForSecondsRealtime(1.5f);
                if (fim)
                {
                    Abrir(missao.titulo, FonteRoteiro, ultima.falasConclusao, null);
                    Avisar("Missão concluída: " + missao.titulo + ".");
                    TocarSom("vinheta_missao", .8f, 0f);
                }
                else
                {
                    ConcluirEtapaRoteiro(missao, ultima, null, false);
                    LimparPainelTeste();
                    // O aviso do motivo da rede chega logo depois; a foto mostra o aviso da missão.
                    Avisar("Missão concluída: " + missao.titulo + ".");
                }

                yield return new WaitForSecondsRealtime(.6f);
            }

            // "derrota:<id>": a luta contra a lenda terminando sem fôlego (aviso antes do diálogo).
            if (pagina.StartsWith("derrota:", StringComparison.Ordinal))
            {
                string id = pagina.Substring("derrota:".Length);
                MTMConfrontoDados c = null;
                foreach (var par in confrontosPorPonto)
                    if (par.Value != null && par.Value.id == id)
                        c = par.Value;
                if (c != null)
                {
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + c.regiao);
                    estado.Concluir(c.requer);
                    IrParaPontoSeguro(c.regiao);
                    estado.relogio = 20f / 24f;
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    var regiao = RegiaoTecido(c.regiao);
                    Reposicionar(regiao.transform.TransformPoint(new Vector3(c.x - 2.5f, c.y - 1f, 0f)));
                    IniciarConfronto(c);
                    // O zoom pedido vale desde o começo: a foto da derrota é tirada no instante da faixa, sem espera.
                    if (zoomFoto > 0f)
                    {
                        zoomPreferido = zoomFoto;
                        zoomFoto = -1f;
                    }
                    // Espera a luta começar de verdade: fecha as falas de preparo e deixa a contagem terminar.
                    float prazoLuta = Time.realtimeSinceStartup + 12f;
                    while (Time.realtimeSinceStartup < prazoLuta && (contandoConfronto || falas != null))
                    {
                        if (falas != null)
                            Avancar();
                        yield return new WaitForSecondsRealtime(.2f);
                    }

                    yield return new WaitForSecondsRealtime(1.5f);
                    IniciarEncerramento(false);
                    yield return new WaitForSecondsRealtime(.6f);
                }
            }

            // "luta:<id>": a luta contra a lenda já começada, à noite, no lugar dela.
            if (pagina.StartsWith("luta:", StringComparison.Ordinal))
            {
                // "luta:<id>:ajuda=<derrotas>": a luta já com a ajuda de quem perdeu essas vezes.
                string id = pagina.Substring("luta:".Length);
                // "luta:<id>:cerco=<acesas>": já no cerco das fogueiras, com essas acesas na ordem certa.
                int cerco = -1;
                int marcaCerco = id.IndexOf(":cerco=", StringComparison.Ordinal);
                if (marcaCerco >= 0)
                {
                    int.TryParse(id.Substring(marcaCerco + 7).Split(':')[0], out cerco);
                    id = id.Remove(marcaCerco, Math.Min(id.Length - marcaCerco, 7 + cerco.ToString().Length));
                }

                int ajuda = 0;
                int marca = id.IndexOf(":ajuda=", StringComparison.Ordinal);
                if (marca >= 0)
                {
                    int.TryParse(id.Substring(marca + 7), out ajuda);
                    id = id.Substring(0, marca);
                }

                if (ajuda > 0)
                    derrotasConfronto[id] = ajuda;
                MTMConfrontoDados c = null;
                foreach (var par in confrontosPorPonto)
                    if (par.Value != null && par.Value.id == id)
                        c = par.Value;
                if (c != null)
                {
                    inicioAbertoUI = false;
                    jornadaIniciadaUI = true;
                    possuiJornadaUI = true;
                    painel = "";
                    estado.Concluir("visitou_" + c.regiao);
                    estado.Concluir(c.requer);
                    IrParaPontoSeguro(c.regiao);
                    estado.relogio = 20f / 24f;
                    yield return new WaitForSecondsRealtime(2f);
                    LimparPainelTeste();
                    var regiao = RegiaoTecido(c.regiao);
                    Reposicionar(regiao.transform.TransformPoint(new Vector3(c.x - 2.5f, c.y - 1f, 0f)));
                    IniciarConfronto(c);
                    if (cerco >= 0 && sessaoConfronto != null && sessaoConfronto.PularParaCerco())
                    {
                        AoMudarFaseConfronto();
                        for (int i = 0; i < cerco; i++)
                            sessaoConfronto.AcenderFogueira(sessaoConfronto.ProximaFogueira);
                    }

                    yield return new WaitForSecondsRealtime(3f);
                }
            }

            if (zoomFoto > 0f)
            {
                zoomPreferido = zoomFoto;
                yield return new WaitForSecondsRealtime(1.5f);
            }

            if (esperaFoto > 0f)
            {
                StartCoroutine(ManterFocoNoTeste());
                yield return new WaitForSecondsRealtime(esperaFoto);
            }

            if (olharFoto >= 0 && atorNeto != null)
            {
                atorNeto.OlharPara(olharFoto);
                yield return new WaitForSecondsRealtime(1f);
            }

            if (ocultarFoto)
            {
                interfaceVisivel = false;
                yield return new WaitForSecondsRealtime(.5f);
            }

            if (semHudFoto)
            {
                interfaceVisivel = false;
                fotoSemInterface = true;
                yield return new WaitForSecondsRealtime(.5f);
            }

            if (bannerFoto > 0 && atual != null)
            {
                MostrarBannerRegiao(atual.dados.id, bannerFoto == 2);
                // O nome sobe letra a letra: a foto espera o banner terminar de abrir.
                yield return new WaitForSecondsRealtime(1.6f);
            }

            LimparFocoUI();
            // A derrota é fotografada no instante da faixa "Sem fôlego", antes do diálogo.
            yield return new WaitForSecondsRealtime(pagina.StartsWith("derrota:", StringComparison.Ordinal) ? 0f : 1.5f);
            string caminho = Path.GetFullPath(arquivo);
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            if (gravarFoto > 0f)
            {
                StartCoroutine(ManterFocoNoTeste());
                yield return GravarQuadros(Path.ChangeExtension(caminho, null), gravarFoto);
            }
            else
                ScreenCapture.CaptureScreenshot(caminho);
            yield return new WaitForSecondsRealtime(1.5f);
            bool trocou = true;
            if (alternar)
            {
                var inicial = Screen.fullScreenMode;
                Debug.Log("Tela de teste: antes " + Screen.fullScreenMode + " " + Screen.width + "x" + Screen.height);
                AlternarTelaCheia();
                yield return new WaitForSecondsRealtime(2f);
                Debug.Log("Tela de teste: trocada " + Screen.fullScreenMode + " " + Screen.width + "x" + Screen.height);
                trocou = Screen.fullScreenMode != inicial;
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(caminho, null) + "_trocada.png");
                yield return new WaitForSecondsRealtime(1.5f);
                AlternarTelaCheia();
                yield return new WaitForSecondsRealtime(2f);
                Debug.Log("Tela de teste: de volta " + Screen.fullScreenMode + " " + Screen.width + "x" + Screen.height);
                trocou &= Screen.fullScreenMode == inicial;
            }

            Application.Quit(File.Exists(caminho) && trocou ? 0 : 1);
        }

        private IEnumerator RodarTesteAutomatico()
        {
            var relatorio = new StringBuilder();
            var erros = new List<string>();
            int falhas = 0;
            Application.logMessageReceived += (texto, pilha, tipo) =>
            {
                if (tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Assert)
                    erros.Add(tipo + ": " + texto + (string.IsNullOrEmpty(pilha) ? "" : "\n" + pilha.Trim()));
            };

            void Anotar(bool ok, string texto)
            {
                if (!ok)
                    falhas++;
                relatorio.AppendLine((ok ? "OK     " : "FALHA  ") + texto);
            }

            relatorio.AppendLine("Teste automático · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " · " + SystemInfo.graphicsDeviceName);
            float limite = Time.realtimeSinceStartup + 90f;
            while (!pronto && Time.realtimeSinceStartup < limite)
                yield return null;
            Anotar(pronto, "o jogo ficou pronto (história, kit HD2D e regiões carregados)");
            if (pronto)
            {
                StartCoroutine(ManterFocoNoTeste());
                // Vai direto para a jornada, sem abrir a abertura nem tocar nas preferências.
                inicioAbertoUI = false;
                jornadaIniciadaUI = true;
                possuiJornadaUI = true;
                LimparPainelTeste();
                yield return new WaitForSecondsRealtime(1f);

                foreach (var r in regioes)
                {
                    if (r == null || r.dados == null)
                        continue;
                    string id = r.dados.id;
                    int antes = erros.Count;
                    estado.Concluir("visitou_" + id); // libera a região só nesta execução (nada é salvo)
                    bool entrou = IrParaPontoSeguro(id);
                    yield return new WaitForSecondsRealtime(3f);
                    LimparPainelTeste();
                    float inicio = Time.realtimeSinceStartup;
                    int quadro = Time.frameCount;
                    yield return new WaitForSecondsRealtime(2f);
                    float ms = (Time.realtimeSinceStartup - inicio) * 1000f / Mathf.Max(1, Time.frameCount - quadro);
                    FotografarTeste(id);
                    Anotar(entrou && atual == r && erros.Count == antes, string.Format(CultureInfo.InvariantCulture,
                        "{0}: entrou e foi fotografada · {1:0.0} ms por quadro · {2} erro(s) novo(s)", id, ms, erros.Count - antes));
                }

                TestarMoradores(Anotar);
                TestarPlacasNoCaminho(Anotar);
                TestarLigacoes(Anotar);
                TestarPontosDasPessoas(Anotar);
                TestarFalasSemBastidores(Anotar);
                yield return TestarConversaDePerto("mercado", "npc_feirante", Anotar);
                yield return TestarConversaDePerto("beira", "npc_v23_barraqueiro", Anotar);
                yield return TestarCasaDasMemorias(Anotar);
                // Os moradores que andam de um lado para o outro: Zeca, Seu Bento e Dona Cida.
                yield return TestarCaminhantes("rua", "Rua do Comércio", Anotar);
                yield return TestarCaminhantes("mercado", "Mercado", Anotar);
                yield return TestarCaminhantes("vila", "Vila", Anotar);
                yield return TestarArteDoRoteiro(Anotar);
                yield return TestarMusicas(Anotar);
                yield return TestarBanda(Anotar);
                yield return TestarCasasDoRio(Anotar);
                TestarAbaFontes(Anotar); // por último: registra encontros na memória desta execução
                yield return TestarMemoriaViva(Anotar);
                // Por último: troca o estado da memória por uma Nova jornada e joga a história toda.
                yield return TestarHistoriaCompleta(Anotar);
            }

            relatorio.AppendLine();
            relatorio.AppendLine("Falhas: " + falhas + " · erros e exceções no log: " + erros.Count);
            foreach (var e in erros)
                relatorio.AppendLine("  " + e.Replace("\n", "\n    "));
            File.WriteAllText(Path.Combine(pastaTeste, "relatorio.txt"), relatorio.ToString(), new UTF8Encoding(true));
            MTMEntrada.MovimentoDeTeste = null;
            Application.Quit(falhas > 0 || erros.Count > 0 ? 1 : 0);
        }

        private IEnumerator TestarCasaDasMemorias(Action<bool, string> anotar)
        {
            estado.Concluir("visitou_memorias");
            if (!IrParaPontoSeguro("memorias"))
            {
                anotar(false, "Sala das Memórias: não foi possível entrar");
                yield break;
            }

            yield return new WaitForSecondsRealtime(2f);
            LimparPainelTeste();
            // A sala fica no fundo do Memorial da Carnaúba: a porta é no Memorial, e não mais na Praça Matriz.
            MTMPonto volta = atual.pontos == null ? null : Array.Find(atual.pontos, x => x != null && x.dados != null && x.dados.tipo == "saida");
            anotar(volta != null && volta.dados.destino == "museu", "Sala das Memórias: a saída leva ao Memorial da Carnaúba (" + (volta != null ? volta.dados.destino : "sem saída") + ")");
            MTMRegiao memorial = Array.Find(regioes, r => r != null && r.dados != null && r.dados.id == "museu");
            MTMRegiao praca = Array.Find(regioes, r => r != null && r.dados != null && r.dados.id == "praca");
            bool portaNoMemorial = memorial != null && memorial.pontos != null && Array.Exists(memorial.pontos, x => x != null && x.dados != null && x.dados.tipo == "saida" && x.dados.destino == "memorias");
            bool portaNaPraca = praca != null && praca.pontos != null && Array.Exists(praca.pontos, x => x != null && x.dados != null && x.dados.tipo == "saida" && x.dados.destino == "memorias");
            anotar(portaNoMemorial && !portaNaPraca, "Sala das Memórias: a porta fica no Memorial da Carnaúba, não na Praça Matriz");
            if (portaNoMemorial)
            {
                MTMPonto anelPorta = Array.Find(memorial.pontos, x => x != null && x.dados != null && x.dados.destino == "memorias");
                bool ativa = memorial.gameObject.activeSelf;
                memorial.gameObject.SetActive(true);
                Physics2D.SyncTransforms();
                // Do ponto de chegada até a borda de baixo do anel, sem parede no meio.
                Vector2 de = memorial.transform.TransformPoint(new Vector3(0f, 2.6f)), ate = (Vector2)anelPorta.transform.position + Vector2.down * .5f;
                Collider2D parede = Array.Find(Physics2D.CircleCastAll(de, .3f, (ate - de).normalized, Vector2.Distance(de, ate)),
                    x => x.collider != null && !x.collider.isTrigger && x.collider.transform.IsChildOf(memorial.transform)).collider;
                memorial.gameObject.SetActive(ativa);
                anotar(parede == null && memorial.transform.Find("Porta_sala_memorias") != null, "Sala das Memórias: dá para andar até a porta (" + (parede != null ? parede.name : "livre") + ")");
            }
            foreach (var id in new[] { "memorias_galeria", "memorias_moldura", "memorias_escolas", "memorias_prefeitura1965",
                "memorias_rua", "memorias_matriz", "memorias_duceu", "memorias_raimundo", "memorias_ivonete", "memorias_bandeira", "memorias_praca" })
            {
                MTMPonto p = atual.pontos == null ? null : Array.Find(atual.pontos, x => x != null && x.dados != null && x.dados.id == id);
                anotar(p != null, "Sala das Memórias: a leitura " + id + " existe");
                if (p == null)
                    continue;
                anotar(!string.IsNullOrEmpty(p.dados.legenda), "  " + id + " tem legenda para quem chega perto");
                Reposicionar((Vector2)p.transform.position + Vector2.down * .6f);
                yield return new WaitForSecondsRealtime(.6f);
                var maisPerto = MaisProximo();
                anotar(maisPerto == p, "  chegando perto, " + id + " é o que o [E] pega (pegou: " + (maisPerto != null ? maisPerto.dados.id : "nenhum") + ")");
                Interagir(p);
                anotar(falas != null && falas.Length > 0, "  " + id + " abre a leitura (" + (falas != null ? falas.Length : 0) + " falas)");
                if (falas != null)
                {
                    PrepararFalaLegivelUI();
                    anotar(retratoExibidoDialogo != null, "  " + id + " mostra imagem na conversa (" + (retratoExibidoDialogo != null ? retratoExibidoDialogo.name : "nenhuma") + ")");
                }

                LimparPainelTeste();
                yield return null;
            }

            // Os móveis novos bloqueiam a passagem: empurra o Neto para cima, contra a mesa de redação.
            Transform mesa = null;
            foreach (var t in atual.GetComponentsInChildren<Transform>(true))
                if (t.name == "Mesa de redação")
                    mesa = t;
            anotar(mesa != null, "Sala das Memórias: a mesa de redação está na sala");
            if (mesa == null)
                yield break;
            Vector2 partida = (Vector2)mesa.position + new Vector2(-.6f, -.9f);
            Reposicionar(partida);
            yield return new WaitForSecondsRealtime(.3f);
            MTMEntrada.MovimentoDeTeste = Vector2.up;
            yield return new WaitForSecondsRealtime(1.5f);
            MTMEntrada.MovimentoDeTeste = null;
            float subiu = corpo.position.y - partida.y;
            anotar(subiu > .1f && corpo.position.y < mesa.position.y + .05f, string.Format(CultureInfo.InvariantCulture,
                "  a mesa barra o Neto (andou {0:0.00} para cima e parou em y={1:0.00}; a mesa começa em y={2:0.00})", subiu, corpo.position.y, mesa.position.y));
            FotografarTeste("memorias_mesa");
        }

        // Moradores com a arte revisada ficam nas proporções do desenho: a malha não estica o corpo nem
        // diminui a cabeça (o ajuste da arte antiga os deixava finos e tortos).
        private void TestarMoradores(Action<bool, string> anotar)
        {
            int n = 0;
            var ajustados = new List<string>();
            foreach (var r in regioes)
            {
                if (r == null)
                    continue;
                foreach (var ator in r.GetComponentsInChildren<MTMAtorV22>(true))
                {
                    var sr = ator.GetComponent<SpriteRenderer>();
                    var malha = ator.GetComponent<MTMDeformacaoV22>();
                    if (ator.tipo != MTMAtorV22.Tipo.Morador || sr == null || sr.sprite == null || !sr.sprite.name.StartsWith("HD2D_", StringComparison.Ordinal) ||
                        malha == null || malha.tipo != MTMDeformacaoV22.Tipo.Pessoa)
                        continue;
                    n++;
                    if (malha.escalaCabeca != 1f || malha.alongamentoCorpo != 1f)
                        ajustados.Add(ator.transform.parent != null ? ator.transform.parent.name : ator.name);
                }
            }

            anotar(n > 0 && ajustados.Count == 0, string.Format(CultureInfo.InvariantCulture,
                "moradores com a arte revisada nas proporções do desenho: {0} de {1}{2}", n - ajustados.Count, n,
                ajustados.Count > 0 ? " (ainda esticados: " + string.Join(", ", ajustados) + ")" : ""));
        }

        // O ponto de conversa de cada pessoa fica em cima dela, então o balão "E Conversar" aparece sobre a
        // pessoa (o do Seu Bento ficava 1,6 à esquerda e o balão aparecia sobre o Neto).
        private void TestarPontosDasPessoas(Action<bool, string> anotar)
        {
            int n = 0;
            var fora = new List<string>();
            foreach (var r in regioes)
            {
                if (r == null)
                    continue;
                var atores = r.GetComponentsInChildren<MTMAtorV22>(true);
                foreach (var p in r.GetComponentsInChildren<MTMPonto>(true))
                {
                    if (p.dados == null || string.IsNullOrEmpty(p.dados.nome))
                        continue;
                    var ator = Array.Find(atores, a => a.tipo == MTMAtorV22.Tipo.Morador && a.nomeDaConversa == p.dados.nome);
                    if (ator == null)
                        continue;
                    n++;
                    float dx = p.transform.position.x - ator.transform.position.x;
                    if (Mathf.Abs(dx) > .3f)
                        fora.Add(string.Format(CultureInfo.InvariantCulture, "{0} ({1:+0.00;-0.00})", p.dados.nome, dx));
                }
            }

            anotar(n > 0 && fora.Count == 0, "pontos de conversa em cima da própria pessoa: " + (n - fora.Count) + " de " + n +
                (fora.Count > 0 ? " (fora: " + string.Join(", ", fora) + ")" : ""));
        }

        // As falas ficam dentro da história: quem conversa não diz que foi "criado para o jogo" nem fala da
        // "versão" do jogo. O aviso de ficção mora na fonte de cada encontro, no caderno.
        private static readonly System.Text.RegularExpressions.Regex Bastidores = new System.Text.RegularExpressions.Regex(
            @"nesta vers[aã]o|criad[oa]s? para (?:o|este) jogo|fict[ií]ci[oa] desta aventura|(?:foi|foram) inspirad|adaptad[oa] ao jogo|s[aã]o decorativ|\(fic[cç][aã]o\)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private void TestarFalasSemBastidores(Action<bool, string> anotar)
        {
            int falasVistas = 0;
            var achadas = new List<string>();
            foreach (var r in regioes)
            {
                if (r == null)
                    continue;
                foreach (var p in r.GetComponentsInChildren<MTMPonto>(true))
                {
                    if (p.dados == null)
                        continue;
                    if (!string.IsNullOrEmpty(p.dados.nome) && Bastidores.IsMatch(p.dados.nome))
                        achadas.Add(p.dados.id + " (nome)");
                    if (p.dados.falas == null)
                        continue;
                    foreach (var f in p.dados.falas)
                    {
                        falasVistas++;
                        if (!string.IsNullOrEmpty(f) && Bastidores.IsMatch(f))
                            achadas.Add(p.dados.id);
                    }
                }
            }

            anotar(falasVistas > 0 && achadas.Count == 0, "falas dentro da história (sem \"criado para o jogo\" nem \"(ficção)\"): " + falasVistas + " falas" +
                (achadas.Count > 0 ? " · fora: " + string.Join(", ", achadas) : ""));
        }

        // Memória Viva: cada foto antiga tem seu ponto no lugar certo, a imagem carrega, o [E] pega o ponto e
        // achar o mínimo de diferenças registra a foto; as escutas também carregam. Registros só nesta execução.
        private IEnumerator TestarMemoriaViva(Action<bool, string> anotar)
        {
            int fotos = memoriaViva != null && memoriaViva.fotos != null ? memoriaViva.fotos.Length : 0;
            anotar(memoriaViva != null && fotos > 0, "Memória Viva ligada: " + fotos + " foto(s) antiga(s), " + sonsVivos.Count + " escuta(s)");
            if (memoriaViva == null || fotos == 0)
                yield break;
            anotar(sonsVivos.Count == 3, "  escutas carregadas: " + sonsVivos.Count + " de 3");
            foreach (var f in memoriaViva.fotos)
            {
                var ponto = PontoTecido(f.regiao, PrefixoPontoVivo + f.id);
                var textura = Resources.Load<Texture2D>(f.imagem);
                anotar(ponto != null && textura != null, string.Format(CultureInfo.InvariantCulture, "  {0}: ponto em {1} {2}, imagem {3}",
                    f.nome, f.regiao, ponto != null ? "ok" : "AUSENTE", textura != null ? textura.width + "x" + textura.height : "AUSENTE"));
                if (ponto == null || textura == null)
                    continue;
                estado.Concluir("visitou_" + f.regiao);
                if (!string.IsNullOrEmpty(f.requer))
                    estado.Concluir(f.requer);
                if (!IrParaPontoSeguro(f.regiao))
                {
                    anotar(false, "  " + f.regiao + ": não foi possível entrar");
                    continue;
                }

                yield return new WaitForSecondsRealtime(1f);
                LimparPainelTeste();
                Reposicionar((Vector2)ponto.transform.position + Vector2.down * .5f);
                yield return new WaitForSecondsRealtime(.5f);
                var pegou = MaisProximo();
                anotar(pegou == ponto, "  " + f.nome + ": chegando perto, o [E] pega " + (pegou != null && pegou.dados != null ? pegou.dados.id : "nenhum"));
                AbrirFotoViva(f);
                bool abriu = painel == "foto_viva" && fotoTextura != null;
                for (int i = 0; i < f.minimo; i++)
                    AcharDiferencaViva(i);
                anotar(abriu && estado.Tem(f.evento), "  " + f.nome + ": abre a foto e registra com " + f.minimo + " diferença(s)");
                LimparPainelTeste();
                yield return null;
            }

            // Entrevistas: chega perto, conversa até o fim buscando o que a pessoa guarda (final dourado).
            if (memoriaViva.entrevistas != null)
                foreach (var e in memoriaViva.entrevistas)
                {
                    var ponto = PontoTecido(e.regiao, PrefixoPontoVivo + e.id);
                    anotar(ponto != null, "  " + e.titulo + ": ponto em " + e.regiao + (ponto != null ? " ok" : " AUSENTE"));
                    if (ponto == null)
                        continue;
                    estado.Concluir("visitou_" + e.regiao);
                    if (!string.IsNullOrEmpty(e.requer))
                        estado.Concluir(e.requer);
                    if (!IrParaPontoSeguro(e.regiao))
                    {
                        anotar(false, "  " + e.regiao + ": não foi possível entrar");
                        continue;
                    }

                    yield return new WaitForSecondsRealtime(1f);
                    LimparPainelTeste();
                    Reposicionar((Vector2)ponto.transform.position + Vector2.down * .5f);
                    yield return new WaitForSecondsRealtime(.5f);
                    var pegou = MaisProximo();
                    anotar(pegou == ponto, "  " + e.titulo + ": chegando perto, o [E] pega " + (pegou != null && pegou.dados != null ? pegou.dados.id : "nenhum"));
                    AbrirEntrevistaViva(e);
                    // A entrevista começa com a conversa de abertura; as perguntas vêm quando ela termina.
                    for (int passo = 0; passo < 12 && falas != null && painel != "entrevista_viva"; passo++)
                    {
                        Avancar();
                        yield return null;
                    }

                    bool abriu = painel == "entrevista_viva" && sessaoViva != null;
                    for (int volta = 0; abriu && volta < 8 && !sessaoViva.Encerrada; volta++)
                    {
                        var opcoes = OpcoesVivas();
                        int escolha = opcoes.FindIndex(p => p != null && p.id == "guardado");
                        if (escolha < 0)
                            escolha = opcoes.FindIndex(p => p != null && p != e.silencio);
                        quadroDaAcao = -1;
                        EscolherEntrevistaViva(Mathf.Max(0, escolha));
                    }

                    if (abriu)
                        ConcluirEntrevistaViva();
                    bool dourado = estado.Tem(e.evento) && estado.Tem(e.evento + "_f0");
                    anotar(abriu && dourado, "  " + e.titulo + ": conversa até o fim e guarda o fio dourado" + (falas != null && falas.Length > 0 ? " (\"" + falas[0] + "\")" : ""));
                    LimparPainelTeste();
                    yield return null;
                }
        }

        // Aba Fontes do caderno: depois de conversar, a fonte do encontro aparece na lista. Usa encontros com fonte
        // própria (uma pessoa fictícia e uma real); os registros valem só nesta execução.
        private void TestarAbaFontes(Action<bool, string> anotar)
        {
            int antes = FontesDosEncontros().Count;
            var esperados = new List<string>();
            foreach (var r in regioes)
                if (r != null && r.pontos != null)
                    foreach (var p in r.pontos)
                        if (p != null && p.dados != null && (p.dados.id == "npc_v23_barraqueiro" || p.dados.id == "npc_ivonete") && !string.IsNullOrEmpty(p.dados.evento))
                        {
                            estado.Concluir(p.dados.evento);
                            esperados.Add(p.dados.id);
                        }

            var lista = FontesDosEncontros();
            bool todos = esperados.Count == 2 && esperados.TrueForAll(id => lista.Exists(f => f.id == id && !string.IsNullOrEmpty(f.fonte)));
            int semFonte = 0;
            foreach (var r in regioes)
                if (r != null && r.pontos != null)
                    foreach (var p in r.pontos)
                        if (p != null && p.dados != null && p.dados.tipo == "conversa" && p.dados.falas != null && p.dados.falas.Length > 0 && string.IsNullOrEmpty(p.dados.fonte))
                            semFonte++;
            anotar(todos, string.Format(CultureInfo.InvariantCulture, "aba Fontes: {0} encontro(s) antes, {1} depois de conversar com Tião e Ivonete", antes, lista.Count));
            anotar(semFonte == 0, "conversas e observações com texto têm fonte: " + (semFonte == 0 ? "todas" : semFonte + " sem fonte"));
        }

        // Chegando à pessoa pela esquerda, pela direita ou por baixo, o [E] pega a conversa com ela
        // (Seu Bento e Tião tinham o ponto de conversa longe do desenho).
        private IEnumerator TestarConversaDePerto(string regiao, string idPonto, Action<bool, string> anotar)
        {
            estado.Concluir("visitou_" + regiao);
            if (!IrParaPontoSeguro(regiao))
            {
                anotar(false, regiao + ": não foi possível entrar");
                yield break;
            }

            yield return new WaitForSecondsRealtime(1.5f);
            LimparPainelTeste();
            MTMPonto ponto = null;
            foreach (var p in atual.GetComponentsInChildren<MTMPonto>(true))
                if (p.dados != null && p.dados.id == idPonto)
                    ponto = p;
            MTMAtorV22 pessoa = null;
            if (ponto != null)
                foreach (var a in atual.GetComponentsInChildren<MTMAtorV22>(true))
                    if (a.tipo == MTMAtorV22.Tipo.Morador && a.nomeDaConversa == ponto.dados.nome)
                        pessoa = a;
            string nome = ponto != null ? ponto.dados.nome : idPonto;
            anotar(ponto != null && pessoa != null, regiao + ": " + nome + " e o ponto de conversa estão na cena");
            if (ponto == null || pessoa == null)
                yield break;
            Vector2 pe = pessoa.transform.position;
            foreach (var lado in new[] { Vector2.left, Vector2.right, Vector2.down })
            {
                Reposicionar(pe + lado * 2.4f);
                yield return new WaitForSecondsRealtime(.3f);
                MTMEntrada.MovimentoDeTeste = -lado;
                float fim = Time.realtimeSinceStartup + 1.5f;
                while (Time.realtimeSinceStartup < fim && Vector2.Distance(corpo.position, pe) > .9f)
                    yield return null;
                MTMEntrada.MovimentoDeTeste = null;
                yield return new WaitForSecondsRealtime(.3f);
                var pegou = MaisProximo();
                string nomeLado = lado.x < 0f ? "pela esquerda" : lado.x > 0f ? "pela direita" : "por baixo";
                anotar(pegou == ponto, string.Format(CultureInfo.InvariantCulture, "  {0} {1}: o [E] pega {2} (Neto a {3:0.00} do desenho)",
                    nome, nomeLado, pegou != null && pegou.dados != null ? pegou.dados.id : "nenhum", Vector2.Distance(corpo.position, pe)));
            }

            FotografarTeste(regiao + "_" + idPonto);
        }

        private IEnumerator TestarCaminhantes(string regiao, string nomeRegiao, Action<bool, string> anotar)
        {
            estado.Concluir("visitou_" + regiao);
            if (!IrParaPontoSeguro(regiao))
            {
                anotar(false, nomeRegiao + ": não foi possível entrar");
                yield break;
            }

            yield return new WaitForSecondsRealtime(2f);
            LimparPainelTeste();
            int pessoas = 0, fotos = 0;
            foreach (var c in atual.GetComponentsInChildren<MTMCaminhanteV22>())
                if (!c.animal)
                    pessoas++;
            anotar(pessoas > 0, nomeRegiao + ": " + pessoas + " morador(es) andando pela região");
            foreach (var c in atual.GetComponentsInChildren<MTMCaminhanteV22>())
            {
                if (c.animal)
                    continue;
                string nome = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
                var ator = c.GetComponentInChildren<MTMAtorV22>();
                var desenho = ator != null ? ator.GetComponent<SpriteRenderer>() : null;
                // Sem a arte de perfil, o teste usa cópias da pose de frente para conferir a troca e o espelhamento.
                bool provisorio = ator != null && (ator.quadrosLado == null || ator.quadrosLado.Length == 0);
                if (provisorio)
                    ator.quadrosLado = PosesProvisorias(ator);
                var ladosVistos = new HashSet<Sprite>();
                int viradas = 0, viradasErradas = 0;
                // Longe do Neto, o morador anda o seu caminho.
                if (((Vector2)c.transform.position - corpo.position).magnitude < 4f)
                    Reposicionar(corpo.position + new Vector2(0f, -4f));
                float percorrido = 0f;
                Vector3 anterior = c.transform.position;
                float fim = Time.realtimeSinceStartup + 9f;
                var motivos = new Dictionary<string, int>();
                while (Time.realtimeSinceStartup < fim)
                {
                    string m = c.Motivo ?? "";
                    motivos[m] = motivos.TryGetValue(m, out int q) ? q + 1 : 1;
                    percorrido += Vector3.Distance(c.transform.position, anterior);
                    anterior = c.transform.position;
                    yield return null;
                    if (desenho == null || ator.quadrosLado == null || ator.RapidezReal <= 0f)
                        continue;
                    if (Array.IndexOf(ator.quadrosLado, desenho.sprite) >= 0)
                        ladosVistos.Add(desenho.sprite);
                    if (Mathf.Abs(ator.VelocidadeReal.x) > .05f)
                    {
                        viradas++;
                        if (desenho.flipX != ator.VelocidadeReal.x < 0f)
                            viradasErradas++;
                    }
                }

                var listaMotivos = new List<string>();
                foreach (var kv in motivos)
                    listaMotivos.Add(kv.Key + " ×" + kv.Value);
                anotar(percorrido > .3f, string.Format(CultureInfo.InvariantCulture, "{0}: {1} andou {2:0.00} unidades em 9 s", nomeRegiao, nome, percorrido)
                    + (percorrido > .3f ? "" : " (" + string.Join(", ", listaMotivos) + "; em " + (Vector2)c.transform.position + ")"));
                if (desenho != null)
                    anotar(ladosVistos.Count >= 2 && viradas > 0 && viradasErradas == 0, string.Format(CultureInfo.InvariantCulture,
                        "  {0} anda de perfil ({1}): {2} pose(s) de lado, virado para onde vai em {3} de {4} quadros",
                        nome, provisorio ? "poses provisórias" : "arte de perfil", ladosVistos.Count, viradas - viradasErradas, viradas));
                // Com o Neto ao lado, ele freia e fica parado.
                Reposicionar((Vector2)c.transform.position + new Vector2(1.3f, -.4f));
                yield return new WaitForSecondsRealtime(1.5f);
                Vector3 parado = c.transform.position;
                yield return new WaitForSecondsRealtime(1.5f);
                float mexeu = Vector3.Distance(parado, c.transform.position);
                anotar(mexeu < .02f, string.Format(CultureInfo.InvariantCulture, "  {0} para com o Neto por perto (mexeu {1:0.000})", nome, mexeu));
                if (desenho != null)
                    anotar((ator.quadrosLado == null || Array.IndexOf(ator.quadrosLado, desenho.sprite) < 0) && !desenho.flipX,
                        "  " + nome + " parado volta à pose de frente, sem espelhar");
                FotografarTeste(regiao + "_caminhante_" + (++fotos));
                if (provisorio)
                    ator.quadrosLado = null;
            }
        }

        // Joga a história inteira a partir de uma Nova jornada (só na memória): para cada etapa, na ordem em que
        // o jogo as oferece, acerta o horário, viaja pela regra real de liberação das regiões, confere se o ponto
        // está visível e disponível e interage com ele como o E faz (falas, atividade com a resposta certa,
        // escolta acompanhando o grupo, aparição). Só a luta da lenda é pulada (as lutas têm teste próprio).
        // Se uma etapa travar, anota o motivo e a conclui à força para o resto da história ser testado.
        private IEnumerator TestarHistoriaCompleta(Action<bool, string> anotar)
        {
            LimparPainelTeste();
            NovaJornada();
            yield return new WaitForSecondsRealtime(1f);
            LimparPainelTeste();
            int etapas = 0;
            var problemas = new List<string>();
            float limite = Time.realtimeSinceStartup + 900f;
            while (Time.realtimeSinceStartup < limite)
            {
                MTMMissaoTecido m;
                MTMEtapaTecido e;
                if (!ProximaEtapaHistoria(out m, out e))
                    break;
                string nome = m.id + "." + (Array.IndexOf(m.etapas, e) + 1) + " (" + e.texto + ")";
                estado.relogio = e.horario == "noite" ? .9f : e.horario == "entardecer" ? .72f : .45f;
                if (atual == null || atual.dados.id != e.regiao)
                {
                    if (!IrParaPontoSeguro(e.regiao))
                    {
                        problemas.Add(nome + ": a região '" + e.regiao + "' continua bloqueada");
                        ForcarEtapaTeste(e);
                        continue;
                    }

                    yield return new WaitForSecondsRealtime(.4f);
                }

                LimparPainelTeste();
                AtualizarVisibilidadeRoteiro();
                yield return null;
                var p = PontoTecido(e.regiao, e.ponto);
                if (p == null || !p.gameObject.activeInHierarchy || !DisponivelRoteiro(p))
                {
                    problemas.Add(nome + ": o ponto '" + e.ponto + "' " + (p == null ? "não existe" : "não está visível ou disponível"));
                    ForcarEtapaTeste(e);
                    continue;
                }

                Reposicionar((Vector2)p.transform.position + new Vector2(0f, -1.1f));
                yield return null;
                string primeiraFala = "";
                if (e.acao == "confronto")
                    ConcluirEtapaRoteiro(m, e, null, false);
                else if (e.acao != "aproximar")
                {
                    Interagir(p);
                    primeiraFala = falas != null && falas.Length > 0 ? falas[0] : "";
                }

                // A procissão inteira leva perto de 110 s; com folga para máquinas mais lentas.
                float fim = Time.realtimeSinceStartup + (e.acao == "escolta" ? 240f : 15f);
                while (!MTMTrama.Concluida(estado, e) && Time.realtimeSinceStartup < fim)
                {
                    yield return null;
                    if (falas != null)
                        Avancar();
                    else if (painel == "atividade" && atividadeRoteiro != null)
                    {
                        respostaAtividade.Clear();
                        if (atividadeRoteiro.resposta != null)
                            respostaAtividade.AddRange(atividadeRoteiro.resposta);
                        if (!ConferirAtividadeRoteiro(atividadeRoteiro))
                        {
                            primeiraFala = "atividade: " + retornoAtividade;
                            break;
                        }
                    }
                    else if (etapaEscolta == e)
                    {
                        var grupo = PontoTecido(e.regiao, e.ponto);
                        if (grupo != null && Vector2.Distance(corpo.position, grupo.transform.position) > 2.5f)
                            Reposicionar((Vector2)grupo.transform.position + new Vector2(0f, -1.1f));
                    }
                }

                for (int k = 0; k < 30 && falas != null; k++)
                {
                    yield return null;
                    Avancar();
                }

                if (!MTMTrama.Concluida(estado, e))
                {
                    problemas.Add(nome + ": não concluiu" + (primeiraFala.Length > 0 ? " (\"" + primeiraFala + "\")" : ""));
                    LimparAtividadeRoteiro();
                    etapaEscolta = null;
                    etapaAparicao = null;
                    ForcarEtapaTeste(e);
                }

                LimparPainelTeste();
                etapas++;
            }

            int concluidas = 0;
            foreach (var missao in tramaTecida.missoes)
                if (MTMTrama.Concluida(estado, missao))
                    concluidas++;
            anotar(problemas.Count == 0 && concluidas == tramaTecida.missoes.Length, string.Format(CultureInfo.InvariantCulture,
                "história inteira jogada a partir de uma nova jornada: {0} etapas, {1} de {2} missões concluídas, {3} problema(s)",
                etapas, concluidas, tramaTecida.missoes.Length, problemas.Count));
            foreach (var problema in problemas)
                anotar(false, "  " + problema);
            TestarSalvarCarregar(anotar);
        }

        // A próxima etapa que o jogo oferece: missões principais antes das opcionais, na ordem do roteiro.
        private bool ProximaEtapaHistoria(out MTMMissaoTecido missao, out MTMEtapaTecido etapa)
        {
            for (int prioridade = 0; prioridade < 2; prioridade++)
                foreach (var m in tramaTecida.missoes)
                {
                    if (m.opcional != (prioridade == 1) || !DisponivelTecido(m))
                        continue;
                    var e = EtapaAtualTecido(m);
                    if (e != null)
                    {
                        missao = m;
                        etapa = e;
                        return true;
                    }
                }

            missao = null;
            etapa = null;
            return false;
        }

        // Só para o teste seguir depois de uma etapa que travou: marca os eventos e dá os objetos da etapa.
        private void ForcarEtapaTeste(MTMEtapaTecido e)
        {
            if (e.conceder != null)
                foreach (var item in e.conceder)
                    estado.DefinirQuantidade(item.id, MTMTrama.Quantidade(estado, item.id) + item.quantidade);
            foreach (string id in e.eventos)
                if (!estado.Tem(id))
                    estado.marcos.Add(id);
        }

        // Salva o progresso do fim da história num arquivo da pasta do teste, apaga o estado da memória e
        // carrega de volta: tudo tem de voltar igual. O save do jogador não é lido nem escrito.
        private void TestarSalvarCarregar(Action<bool, string> anotar)
        {
            string caminho = Path.Combine(pastaTeste, "save_teste.json");
            bool carregava = carregarProgresso;
            string antes = "", depois = "";
            try
            {
                caminhoSaveTeste = caminho;
                carregarProgresso = true;
                Salvar();
                antes = JsonUtility.ToJson(estado);
                estado = new MTMEstado();
                Carregar();
                depois = JsonUtility.ToJson(estado);
            }
            finally
            {
                carregarProgresso = carregava;
                caminhoSaveTeste = null;
            }

            anotar(File.Exists(caminho) && string.IsNullOrEmpty(erroFatalUI) && antes == depois && estado.marcos.Count > 0, string.Format(CultureInfo.InvariantCulture,
                "salvar e carregar numa pasta de teste devolve o mesmo progresso ({0} marcos, {1} bytes)", estado.marcos.Count,
                File.Exists(caminho) ? new FileInfo(caminho).Length : 0));
        }

        // Música do momento: exploração de dia, noite nas horas escuras, festa na praça decorada; e a vinheta.
        // O relógio e a festa mudam só na memória desta execução e voltam no fim.
        // Tocar com a banda: as regras (tudo no tempo dá 3 estrelas; nada tocado, nenhuma), as notas cabem na
        // música e, na praça em festa, o maestro abre o minigame e a música da banda toca e para.
        private IEnumerator TestarBanda(Action<bool, string> anotar)
        {
            if (!CarregarBanda())
            {
                anotar(false, "banda: as notas do dobrado não carregaram");
                yield break;
            }

            var normal = new MTMSessaoBanda(bandaDados, false);
            var facil = new MTMSessaoBanda(bandaDados, true);
            anotar(facil.Total >= 40 && facil.Total < normal.Total,
                "banda: " + normal.Total + " notas no andamento normal e " + facil.Total + " no fácil");
            foreach (var n in normal.Notas)
            {
                int indice;
                normal.Tocar(n.trilha, n.t, out indice);
            }

            normal.Atualizar(normal.Fim + 1f);
            anotar(normal.Perfeitos == normal.Total && normal.Erros == 0 && normal.Estrelas == 3 && normal.Terminou(normal.Fim + 1f),
                "banda: tocando tudo no tempo, " + normal.Perfeitos + " perfeitos, " + normal.Estrelas + " estrelas, " + normal.Pontos + " pontos");
            facil.Atualizar(facil.Fim + 1f);
            anotar(facil.Erros == facil.Total && facil.Estrelas == 0 && facil.Sequencia == 0,
                "banda: sem tocar nada, " + facil.Erros + " erros e nenhuma estrela");
            var folga = new MTMSessaoBanda(bandaDados, false);
            var primeira = folga.Notas[0];
            int ix;
            var atrasada = folga.Tocar(primeira.trilha, primeira.t + .1f, out ix);
            var longe = folga.Tocar(primeira.trilha, primeira.t + 1.5f, out ix);
            anotar(atrasada == MTMJulgamentoBanda.Bom && longe == MTMJulgamentoBanda.Nenhum && folga.Sequencia == 1,
                "banda: 0,1 s atrasado vale \"bom\"; aperto sem nota perto não conta");
            var clipes = SonsDe(bandaDados.musica);
            anotar(clipes.Length > 0 && clipes[0].length > bandaDados.fim + 2f,
                string.Format(CultureInfo.InvariantCulture, "banda: a música ({0:0.0} s) cobre as notas (até {1:0.0} s)", clipes.Length > 0 ? clipes[0].length : 0f, bandaDados.fim));

            bool festaAntes = estado.Tem(tramaTecida.eventoFesta);
            estado.Concluir(tramaTecida.eventoFesta);
            estado.Concluir("visitou_praca");
            AtualizarVisibilidadeRoteiro();
            if (IrParaPontoSeguro("praca"))
            {
                yield return new WaitForSecondsRealtime(1f);
                LimparPainelTeste();
                var ponto = Array.Find(atual.pontos ?? new MTMPonto[0], x => x != null && x.dados != null && x.dados.id == IdPontoBanda);
                anotar(ponto != null && Disponivel(ponto), "banda: na praça em festa o maestro chama para tocar");
                AbrirBanda();
                yield return null;
                ComecarBanda();
                yield return new WaitForSecondsRealtime(EsperaInicioBanda + 1f);
                float tocou = TempoBanda;
                anotar(painel == "banda" && faseBanda == 1 && bandaSom != null && bandaSom.isPlaying && tocou > .5f,
                    string.Format(CultureInfo.InvariantCulture, "banda: a música da banda toca no minigame ({0:0.0} s)", tocou));
                anotar(musicaSom[musicaAtiva] == null || musicaSom[musicaAtiva].volume < .05f, "banda: a música de fundo some enquanto a banda toca");
                FecharBanda();
                yield return null;
                anotar(painel == "" && (bandaSom == null || !bandaSom.isPlaying), "banda: ao voltar à festa a banda para");
            }
            else
                anotar(false, "banda: não foi possível entrar na praça");

            if (!festaAntes)
                estado.marcos.Remove(tramaTecida.eventoFesta);
            AtualizarVisibilidadeRoteiro();
        }

        private IEnumerator TestarMusicas(Action<bool, string> anotar)
        {
            float relogio = estado.relogio;
            estado.Concluir("visitou_rua");
            if (!IrParaPontoSeguro("rua"))
            {
                anotar(false, "músicas: não foi possível entrar na Rua do Comércio");
                yield break;
            }

            estado.relogio = .45f;
            yield return new WaitForSecondsRealtime(1f);
            LimparPainelTeste();
            anotar(musicaTocando == "musica_cidade", "de dia, na rua, toca a música da cidade: " + musicaTocando);
            estado.relogio = .9f;
            yield return new WaitForSecondsRealtime(1f);
            var noite = SonsDe("musica_noite");
            anotar(musicaTocando == "musica_noite" && noite.Length > 0 && noite[0].length > 30f,
                string.Format(CultureInfo.InvariantCulture, "de noite toca {0} ({1:0.0} s, em loop: {2})", musicaTocando,
                    noite.Length > 0 ? noite[0].length : 0f, musicaSom[musicaAtiva] != null && musicaSom[musicaAtiva].loop));
            estado.relogio = .45f;

            // De dia, cada lugar com a sua música: cidade, sertão, rio; dentro dos prédios, a de exploração.
            foreach (var r in regioes)
            {
                if (r == null || r.dados == null || string.IsNullOrEmpty(r.dados.id))
                    continue;
                string id = r.dados.id;
                if (!IrParaPontoSeguro(id))
                {
                    anotar(false, "músicas: não foi possível entrar em " + id);
                    continue;
                }

                yield return new WaitForSecondsRealtime(.6f);
                LimparPainelTeste();
                string esperada = r.dados.interior ? "musica_exploracao"
                    : id == "rio" || id == "beira" ? "musica_rio"
                    : id == "sitio" || id == "serra" || id == "carnaubal" || id == "vila" || id == "fabrica" ? "musica_sertao"
                    : "musica_cidade";
                bool festa = FestaNaPraca && (musicaTocando == "musica_festa" || musicaTocando == "musica_banda");
                var clipes = SonsDe(musicaTocando);
                anotar((musicaTocando == esperada || festa) && clipes.Length > 0 && clipes[0].length > 30f,
                    string.Format(CultureInfo.InvariantCulture, "{0}: de dia toca {1} ({2:0.0} s)", id, musicaTocando, clipes.Length > 0 ? clipes[0].length : 0f));
            }

            foreach (var nome in new[] { "musica_titulo", "musica_luta" })
            {
                var clipes = SonsDe(nome);
                anotar(clipes.Length > 0 && clipes[0].length > 30f,
                    string.Format(CultureInfo.InvariantCulture, "{0} está no jogo ({1:0.0} s)", nome, clipes.Length > 0 ? clipes[0].length : 0f));
            }

            bool festaAntes = estado.Tem(tramaTecida.eventoFesta);
            estado.Concluir(tramaTecida.eventoFesta);
            estado.Concluir("visitou_praca");
            AtualizarVisibilidadeRoteiro();
            if (IrParaPontoSeguro("praca"))
            {
                yield return new WaitForSecondsRealtime(1.5f);
                LimparPainelTeste();
                var festa = SonsDe(musicaTocando);
                anotar((musicaTocando == "musica_festa" || musicaTocando == "musica_banda") && festa.Length > 0 && festa[0].length > 30f,
                    string.Format(CultureInfo.InvariantCulture, "na praça em festa toca {0} ({1:0.0} s)", musicaTocando, festa.Length > 0 ? festa[0].length : 0f));
                estado.relogio = .9f;
                yield return new WaitForSecondsRealtime(1f);
                anotar(musicaTocando == "musica_festa" || musicaTocando == "musica_banda", "a festa continua à noite na praça: " + musicaTocando);
                anotar(SonsDe("musica_banda").Length > 0, "a banda municipal tem música para a festa");

                // Durante a caminhada da procissão (missão 13) toca a música dela; ao terminar, volta a do lugar.
                var m08 = MissaoTecido("m08");
                var caminhada = m08 != null ? Array.Find(m08.etapas, e => e.acao == "escolta") : null;
                if (caminhada != null)
                {
                    estado.relogio = .45f;
                    missaoEscolta = m08;
                    etapaEscolta = caminhada;
                    yield return new WaitForSecondsRealtime(1f);
                    var procissao = SonsDe(musicaTocando);
                    anotar(musicaTocando.StartsWith("musica_procissao") && procissao.Length > 0 && procissao[0].length > 30f,
                        string.Format(CultureInfo.InvariantCulture, "na procissão em volta da Matriz toca {0} ({1:0.0} s)", musicaTocando, procissao.Length > 0 ? procissao[0].length : 0f));
                    etapaEscolta = null;
                    missaoEscolta = null;
                    yield return new WaitForSecondsRealtime(1f);
                    anotar(!musicaTocando.StartsWith("musica_procissao"), "depois da procissão a praça volta a tocar " + musicaTocando);
                }
                else
                    anotar(false, "músicas: a missão da procissão (13) não tem a caminhada da procissão");
            }
            else
                anotar(false, "músicas: não foi possível entrar na praça");

            if (!festaAntes)
                estado.marcos.Remove(tramaTecida.eventoFesta);
            AtualizarVisibilidadeRoteiro();
            estado.relogio = relogio;
            var vinheta = SonsDe("vinheta_missao");
            TocarSom("vinheta_missao", .8f, 0f);
            anotar(vinheta.Length > 0 && vinheta[0].length > 2f && vinheta[0].length < 8f,
                string.Format(CultureInfo.InvariantCulture, "vinheta de missão concluída carregada ({0:0.0} s)", vinheta.Length > 0 ? vinheta[0].length : 0f));
        }

        // Pessoas que o roteiro cria copiando outro morador, mas que têm desenho próprio: ponto, região e folha.
        private static readonly string[,] ArtesDoRoteiro =
        {
            { "pdf_visitante", "serra", "Expedito" }, { "pdf_moradora", "vila", "Moradora" },
            { "pdf_morador_placa", "rua", "MoradorPlaca" },
            { "pdf_artesao", "fabrica", "Artesao" }, { "pdf_morador_rio", "rio", "MoradorMargem" },
        };

        // Confere se cada uma ficou com o próprio desenho (e não com o do modelo) e a fotografa de perto.
        private IEnumerator TestarArteDoRoteiro(Action<bool, string> anotar)
        {
            for (int i = 0; i < ArtesDoRoteiro.GetLength(0); i++)
            {
                string id = ArtesDoRoteiro[i, 0], regiao = ArtesDoRoteiro[i, 1], arte = ArtesDoRoteiro[i, 2];
                estado.Concluir("visitou_" + regiao);
                if (!IrParaPontoSeguro(regiao))
                {
                    anotar(false, id + ": não foi possível entrar em " + regiao);
                    continue;
                }

                yield return new WaitForSecondsRealtime(1f);
                LimparPainelTeste();
                MTMAtorV22 pessoa = null;
                foreach (var a in atual.GetComponentsInChildren<MTMAtorV22>(true))
                {
                    var p = a.GetComponentInParent<MTMPonto>(true);
                    if (a.tipo == MTMAtorV22.Tipo.Morador && p != null && p.dados != null && p.dados.id == id)
                        pessoa = a;
                }

                var sr = pessoa != null ? pessoa.GetComponent<SpriteRenderer>() : null;
                string sprite = sr != null && sr.sprite != null ? sr.sprite.name : "nenhum";
                anotar(sprite.StartsWith("HD2D_" + arte + "_", StringComparison.Ordinal), id + " usa o desenho próprio (" + sprite + ")");
                if (pessoa == null)
                    continue;
                // Quem só aparece mais tarde na história fica desligado: liga só durante a foto.
                var ligados = new List<GameObject>();
                for (var t = pessoa.transform; t != null && t != atual.transform; t = t.parent)
                    if (!t.gameObject.activeSelf)
                    {
                        t.gameObject.SetActive(true);
                        ligados.Add(t.gameObject);
                    }

                yield return null;
                yield return null;
                FotografarPessoa(pessoa, "arte_" + id);
                for (int k = ligados.Count - 1; k >= 0; k--)
                    ligados[k].SetActive(false);
            }
        }

        private void FotografarPessoa(MTMAtorV22 pessoa, string nome)
        {
            if (cameraDoMapa == null)
                return;
            var go = new GameObject("Teste_Foto_Pessoa");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(cameraDoMapa);
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = 1.6f;
            Vector3 pe = pessoa.transform.position;
            cam.transform.position = new Vector3(pe.x, pe.y + 1f, cameraDoMapa.transform.position.z);
            var rt = new RenderTexture(400, 520, 24) { antiAliasing = 2 };
            cam.targetTexture = rt;
            cam.aspect = 400f / 520f;
            cam.Render();
            var ativo = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(400, 520, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 400, 520), 0, 0);
            tex.Apply();
            RenderTexture.active = ativo;
            File.WriteAllBytes(Path.Combine(pastaTeste, nome + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            Destroy(tex);
            rt.Release();
            Destroy(rt);
            Destroy(go);
        }

        private static Sprite[] PosesProvisorias(MTMAtorV22 ator)
        {
            var s = ator.quadros != null && ator.quadros.Length > 0 ? ator.quadros[0] : null;
            if (s == null)
                return null;
            var poses = new Sprite[4];
            for (int i = 0; i < poses.Length; i++)
            {
                poses[i] = Sprite.Create(s.texture, s.rect, new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                poses[i].name = "teste_lado_" + i;
                poses[i].hideFlags = HideFlags.DontSave;
            }

            return poses;
        }

        // As casas da beira do rio (restaurante e abrigo de madeira) barram o Neto pela frente,
        // em três pontos: esquerda, meio e direita da fachada.
        private IEnumerator TestarCasasDoRio(Action<bool, string> anotar)
        {
            foreach (var id in new[] { "rio", "beira" })
            {
                estado.Concluir("visitou_" + id);
                if (!IrParaPontoSeguro(id))
                {
                    anotar(false, id + ": não foi possível entrar");
                    continue;
                }

                yield return new WaitForSecondsRealtime(1.5f);
                LimparPainelTeste();
                int n = 0;
                foreach (var casa in atual.GetComponentsInChildren<MTMEscalaConstrucaoV221>())
                {
                    if (!casa.name.StartsWith("barraca_azul", StringComparison.Ordinal) && !casa.name.StartsWith("abrigo_rustico", StringComparison.Ordinal))
                        continue;
                    n++;
                    Vector2 baseCasa = casa.transform.position;
                    foreach (float dx in new[] { -2f, 0f, 2f })
                    {
                        Vector2 partida = baseCasa + new Vector2(dx, -1.4f);
                        Reposicionar(partida);
                        yield return new WaitForSecondsRealtime(.25f);
                        MTMEntrada.MovimentoDeTeste = Vector2.up;
                        yield return new WaitForSecondsRealtime(1.4f);
                        MTMEntrada.MovimentoDeTeste = null;
                        float y = corpo.position.y;
                        anotar(y < baseCasa.y + .15f && y > partida.y + .2f, string.Format(CultureInfo.InvariantCulture,
                            "{0}: {1} em ({2:0.0}; {3:0.0}) barra o Neto pela frente (x {4:+0;-0;0}): parou a {5:0.00} da base",
                            id, casa.name, baseCasa.x, baseCasa.y, dx, y - baseCasa.y));
                    }

                    Reposicionar(baseCasa + new Vector2(0f, -1.2f));
                    yield return new WaitForSecondsRealtime(.3f);
                    FotografarTeste(id + "_" + casa.name + "_" + n);
                }

                anotar(n > 0, id + ": " + n + " casa(s) da beira do rio testada(s)");
            }
        }

        // Só para as fotos de teste: marca como feitas todas as etapas da história antes de "parar".
        private void ConcluirAteTeste(MTMMissaoTecido missao, MTMEtapaTecido parar)
        {
            foreach (var m in tramaTecida.missoes)
            {
                foreach (var e in m.etapas)
                {
                    if (e == parar)
                        return;
                    foreach (var ev in e.eventos)
                        estado.Concluir(ev);
                    // Itens recebidos e entregues nessa etapa, para a bolsa e a receita ficarem como no jogo.
                    if (e.consumir != null)
                        foreach (var item in e.consumir)
                            estado.DefinirQuantidade(item.id, Math.Max(0, MTMTrama.Quantidade(estado, item.id) - item.quantidade));
                    if (e.conceder != null)
                        foreach (var item in e.conceder)
                        {
                            int atual = MTMTrama.Quantidade(estado, item.id);
                            estado.DefinirQuantidade(item.id, item.minimo ? Math.Max(atual, item.quantidade) : atual + item.quantidade);
                        }
                }
            }
        }

        private IEnumerator ManterFocoNoTeste()
        {
            // Sem janela o jogo nunca "recebe foco": o teste mantém o foco ligado para tudo andar.
            while (true)
            {
                possuiFoco = true;
                yield return null;
            }
        }

        private void LimparPainelTeste()
        {
            falas = null;
            aoConcluir = null;
            painel = "";
        }

        private void FotografarTeste(string nome)
        {
            if (cameraDoMapa == null)
                return;
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 2 };
            var alvoAnterior = cameraDoMapa.targetTexture;
            cameraDoMapa.targetTexture = rt;
            cameraDoMapa.Render();
            cameraDoMapa.targetTexture = alvoAnterior;
            var ativo = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = ativo;
            File.WriteAllBytes(Path.Combine(pastaTeste, nome + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Destroy(rt);
        }
    }
}
