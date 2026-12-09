using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Tocar com a Banda Municipal, na praça em festa: o maestro deixa o Neto tocar trompete com a banda. As notas
    // da melodia descem pelas trilhas dos três pistões e o jogador aperta quando cada uma chega à linha.
    // A tela fica do lado direito; à esquerda continua a praça, com o Neto ao lado da banda.
    // Regras em MTMBanda.cs; notas em Resources/MemoriasTecidas/banda_dobrado.json (tiradas da gravação
    // musica_banda). A música toca numa fonte própria, agendada pelo relógio do áudio, e o tempo das notas é
    // o da música: assim elas não saem do compasso mesmo se o jogo engasgar.
    public sealed partial class MTMJogo
    {
        private const string TipoBanda = "banda";
        private const string IdPontoBanda = "banda_municipal";
        private const float AntecedenciaBanda = 1.9f, EsperaInicioBanda = 2.4f;
        // Pista à direita da tela virtual de 1280 x 720: linha onde as notas devem ser tocadas e topo.
        // Painel do convite e do resultado, também à direita.
        private static readonly Rect PainelBanda = new Rect(760, 40, 490, 640);
        // A banda fica no meio da praça, acima da estátua; o Neto toca à direita da tuba.
        private static readonly Vector2 LugarBandaPraca = new Vector2(6.6f, 11.9f);
        private static readonly Vector2 LugarNetoBanda = new Vector2(1.6f, -.15f);
        // Andamento do dobrado (musica_banda), para a banda balançar no compasso.
        private const float BatidasPorMinutoBanda = 112.5f;
        private const int MaxTrilhasBanda = 4;

        private static readonly string[] NomesTrilhaBanda = { "1º pistão", "2º pistão", "3º pistão", "4º" };
        private static readonly string[] TeclasTrilhaBanda = { "J", "K", "L", "" };
        private static readonly string[] BotoesTrilhaBanda = { "LB", "RB", "RT", "" };
        // Cores dos pistões: terracota, dourado e o azul acinzentado do uniforme da banda.
        private static readonly Color[] CoresTrilhaBanda =
        {
            new Color(.78f, .38f, .25f),
            new Color(.90f, .70f, .28f),
            new Color(.45f, .62f, .74f),
            new Color(.90f, .86f, .78f)
        };

        private MTMBandaDados bandaDados;
        private bool bandaCarregada;
        private MTMSessaoBanda sessaoBanda;
        private AudioSource bandaSom;
        private MTMPonto pontoBanda;
        // Os cinco músicos (maestro, bombo, caixa, trombone e tuba), cada um com corpo e sombra próprios.
        private Transform[] corposBanda;
        private MTMMusicoBanda[] musicosBanda;
        // Formação (unidades, a partir do centro da banda): o maestro na frente e duas filas, uma atrás da outra.
        // 0 maestro, 1 bombo e 4 tuba atrás, 2 caixa e 3 trombone na fila da frente.
        private static readonly Vector2[] FormacaoBanda =
        {
            new Vector2(0f, -.55f), new Vector2(-.78f, .45f), new Vector2(-.42f, 0f), new Vector2(.42f, 0f), new Vector2(.78f, .45f)
        };
        // Divisão entre as pernas de cada músico, em pixels da arte.
        private static readonly float[] PernasMusicoBanda = { 170f, 205f, 160f, 140f, 205f };

        // As partes que se mexem em cada músico, medidas na arte (pixels, de cima para baixo).
        private static MTMMusicoBanda.Parte[] PartesMusicoBanda(int i)
        {
            switch (i)
            {
                case 0: // maestro: braço da batuta e a mão esquerda
                    return new[]
                    {
                        new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(0, 0, 115, 235), borda = 25, gira = true, pivo = new Vector2(35, 225) },
                        new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(240, 270, 333, 350), borda = 20, gira = true, pivo = new Vector2(245, 300) }
                    };
                case 1: // bombo: a maceta vai e volta no couro
                    return new[] { new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(60, 355, 215, 440), borda = 22, direcao = new Vector2(-1f, -.15f).normalized } };
                case 2: // caixa: duas baquetas, uma de cada vez
                    return new[]
                    {
                        new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(70, 345, 200, 445), borda = 15, gira = true, pivo = new Vector2(85, 385) },
                        new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(205, 340, 314, 440), borda = 15, gira = true, pivo = new Vector2(300, 375) }
                    };
                case 3: // trombone: a vara desliza
                    return new[] { new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(175, 300, 309, 480), borda = 25, direcao = new Vector2(.4f, .92f).normalized } };
                default: // tuba: os dedos apertam os pistões
                    return new[] { new MTMMusicoBanda.Parte { area = Rect.MinMaxRect(95, 315, 290, 385), borda = 15, direcao = Vector2.up } };
            }
        }
        // O Neto com o trompete (folha festa_neto_trompete_0 a 3): fica no lugar do desenho de sempre enquanto a
        // banda está aberta. Quadros 0 e 1 alternam no compasso; 2 e 3 aparecem num instante a cada acerto.
        private Sprite[] quadrosTrompete;
        private bool quadrosTrompeteTentados;
        private SpriteRenderer netoTrompete, quadroNetoBanda;
        private MTMNetoVisual visualNetoBanda;
        private int acertosBanda;
        private double inicioBandaDsp;
        // O que se ouve sai da caixa um pouco depois do relógio do áudio (os buffers de saída).
        private float latenciaBanda;
        // 0: convite do maestro; 1: tocando; 2: resultado.
        private int faseBanda;
        private bool bandaFacil = true, recordeNovoBanda;
        private readonly float[] acertoTrilhaBanda = new float[MaxTrilhasBanda];
        private readonly float[] apertoTrilhaBanda = new float[MaxTrilhasBanda];
        private string julgamentoBanda = "";
        private Color corJulgamentoBanda;
        private float julgamentoBandaDesde = -10f, errouBandaAte;
        private int trilhaJulgamentoBanda = -1;
        // Ajuste fino da sincronia, em milissegundos (positivo: as notas chegam mais tarde). Fica nas preferências.
        private const string ChaveSincroniaBanda = "MemoriasTecidas.Banda.Sincronia";
        private int ajusteSincroniaBanda;
        private bool sincroniaBandaLida;

        private bool CarregarBanda()
        {
            if (bandaCarregada)
                return bandaDados != null;
            bandaCarregada = true;
            try
            {
                var arquivo = Resources.Load<TextAsset>("MemoriasTecidas/banda_dobrado");
                if (arquivo == null)
                    throw new InvalidOperationException("Resources/MemoriasTecidas/banda_dobrado.json não encontrado.");
                var dados = JsonUtility.FromJson<MTMBandaDados>(arquivo.text);
                MTMSessaoBanda.Validar(dados);
                bandaDados = dados;
            }
            catch (Exception erro)
            {
                bandaDados = null;
                Debug.LogWarning("As notas da banda não foram carregadas: " + erro.Message, this);
            }

            return bandaDados != null;
        }

        private int TrilhasBanda
        {
            get { return bandaDados != null ? Mathf.Clamp(bandaDados.trilhas, 1, MaxTrilhasBanda) : 3; }
        }

        // Na praça em festa: a banda (arte festa_banda_municipal) com o ponto "Tocar com a banda" (some junto com a festa).
        private void CriarBandaFesta(Transform festa)
        {
            var praca = RegiaoTecido("praca");
            if (praca == null)
                return;
            var go = new GameObject("Banda_municipal");
            go.transform.SetParent(festa, false);
            go.transform.localPosition = LugarBandaPraca;
            var musicos = new Sprite[FormacaoBanda.Length];
            bool completa = true;
            for (int i = 0; i < musicos.Length; i++)
                completa &= (musicos[i] = Resources.Load<Sprite>(PastaArteRoteiro + "festa_banda_musico_" + i)) != null;
            if (completa)
            {
                // Mesmo material e mesma sombra dos moradores: a banda recebe a luz do dia e da noite como as pessoas.
                SpriteRenderer modeloSombra = null;
                foreach (var v in praca.GetComponentsInChildren<MTMVisualV2>(true))
                    if (v.sombra != null && !v.jogador)
                    {
                        modeloSombra = v.sombra;
                        break;
                    }

                var pessoa = ModeloAtorRoteiro("rua", "npc_zeca");
                var material = pessoa != null && pessoa.GetComponent<SpriteRenderer>() != null ? pessoa.GetComponent<SpriteRenderer>().sharedMaterial : null;
                corposBanda = new Transform[musicos.Length];
                musicosBanda = new MTMMusicoBanda[musicos.Length];
                for (int i = 0; i < musicos.Length; i++)
                {
                    // Criado inativo para o MTMVisualV2 guardar a escala certa no Awake.
                    var raiz = new GameObject("Músico da banda " + i);
                    raiz.SetActive(false);
                    raiz.transform.SetParent(go.transform, false);
                    raiz.transform.localPosition = FormacaoBanda[i];
                    var corpo = new GameObject("Corpo").transform;
                    corpo.SetParent(raiz.transform, false);
                    var desenho = new GameObject("Desenho");
                    desenho.transform.SetParent(corpo, false);
                    var sr = desenho.AddComponent<SpriteRenderer>();
                    sr.sprite = musicos[i];
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    if (material != null)
                        sr.sharedMaterial = material;
                    desenho.AddComponent<MTMOrdemY>();
                    var musico = desenho.AddComponent<MTMMusicoBanda>();
                    musico.partes = PartesMusicoBanda(i);
                    musico.valores = new float[musico.partes.Length];
                    musico.divisaoPernas = PernasMusicoBanda[i];
                    musicosBanda[i] = musico;
                    var visual = raiz.AddComponent<MTMVisualV2>();
                    visual.desenho = sr;
                    if (modeloSombra != null)
                    {
                        var sombra = new GameObject("Sombra");
                        sombra.transform.SetParent(raiz.transform, false);
                        var ss = sombra.AddComponent<SpriteRenderer>();
                        ss.sharedMaterial = modeloSombra.sharedMaterial;
                        ss.sortingLayerID = modeloSombra.sortingLayerID;
                        visual.sombra = ss;
                    }

                    raiz.SetActive(true);
                    corposBanda[i] = corpo;
                }
            }
            else
                CopiarPessoaRoteiro(go.transform, ModeloAtorRoteiro("rua", "npc_zeca"), "Maestro da banda", Vector2.zero);
            pontoBanda = go.AddComponent<MTMPonto>();
            pontoBanda.dados = new MTMPontoDados { id = IdPontoBanda, nome = "Banda Municipal", tipo = TipoBanda, falas = new string[0] };
            pontoBanda.alcance = 2.6f;
            var lista = new List<MTMPonto>(praca.pontos ?? new MTMPonto[0]) { pontoBanda };
            praca.pontos = lista.ToArray();
        }

        // As lanternas penduradas que cairiam bem na frente dos músicos ficam de fora (o cordão continua).
        private void AfastarLanternasDaBanda(Transform festa)
        {
            if (pontoBanda == null)
                return;
            Vector3 c = pontoBanda.transform.position;
            var area = new Bounds(c + new Vector3(0f, 1f, 0f), new Vector3(3.2f, 3.6f, 100f));
            foreach (var t in festa.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Lanterna da festa")
                    continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.Intersects(area))
                    {
                        t.gameObject.SetActive(false);
                        break;
                    }
            }
        }

        // Área da banda no mundo (músicos e o Neto ao lado), com folga para as bandeirinhas penduradas.
        private bool CordaoCruzaBanda(Transform pai, CordaoFesta c)
        {
            if (pontoBanda == null)
                return false;
            Vector3 centro = pontoBanda.transform.position;
            var area = new Bounds(centro + new Vector3(.35f, 1.1f, 0f), new Vector3(4.2f, 3.8f, 100f));
            for (int i = 0; i <= 60; i++)
            {
                Vector3 p = pai.TransformPoint(c.Ponto(i / 60f));
                if (area.Contains(new Vector3(p.x, p.y, 0f)) || area.Contains(new Vector3(p.x, p.y - .5f, 0f)))
                    return true;
            }

            return false;
        }

        private bool TocandoBanda
        {
            get { return painel == "banda" && faseBanda == 1; }
        }

        // Segundo da música que se está ouvindo (negativo na contagem antes de começar).
        private float TempoBanda
        {
            get { return (float)(AudioSettings.dspTime - inicioBandaDsp) - latenciaBanda - ajusteSincroniaBanda / 1000f; }
        }

        private void MudarSincroniaBanda(int passo)
        {
            ajusteSincroniaBanda = Mathf.Clamp(ajusteSincroniaBanda + passo, -150, 150);
            if (!execucaoDeTeste)
            {
                PlayerPrefs.SetInt(ChaveSincroniaBanda, ajusteSincroniaBanda);
                PlayerPrefs.Save();
            }
        }

        private void AbrirBanda()
        {
            if (!sincroniaBandaLida)
            {
                sincroniaBandaLida = true;
                ajusteSincroniaBanda = execucaoDeTeste ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(ChaveSincroniaBanda, 0), -150, 150);
            }

            PararSomBanda();
            faseBanda = 0;
            painel = "banda";
            quadroDaAcao = Time.frameCount;
            // O Neto vai para o lado da banda; a câmera o acompanha e a banda fica à vista, à esquerda da tela.
            if (pontoBanda != null && pontoBanda.gameObject.activeInHierarchy)
                Reposicionar((Vector2)pontoBanda.transform.position + LugarNetoBanda);
            Parar();
        }

        private void ComecarBanda()
        {
            if (!CarregarBanda())
                return;
            var clipes = SonsDe(bandaDados.musica);
            if (clipes.Length == 0)
                return;
            sessaoBanda = new MTMSessaoBanda(bandaDados, bandaFacil);
            medidorBanda = medidorBandaVisto = .5f;
            marcoBanda = "";
            if (bandaSom == null)
            {
                bandaSom = gameObject.AddComponent<AudioSource>();
                bandaSom.playOnAwake = false;
                bandaSom.loop = false;
                bandaSom.spatialBlend = 0f;
            }

            bandaSom.clip = clipes[0];
            bandaSom.volume = BaseVolumeBanda;
            inicioBandaDsp = AudioSettings.dspTime + EsperaInicioBanda;
            int tamanhoBuffer, buffers;
            AudioSettings.GetDSPBufferSize(out tamanhoBuffer, out buffers);
            latenciaBanda = Mathf.Clamp(tamanhoBuffer * Mathf.Min(2, buffers) / (float)Mathf.Max(1, AudioSettings.outputSampleRate), 0f, .08f);
            bandaSom.PlayScheduled(inicioBandaDsp);
            for (int i = 0; i < MaxTrilhasBanda; i++)
                acertoTrilhaBanda[i] = apertoTrilhaBanda[i] = -10f;
            julgamentoBanda = "";
            errouBandaAte = 0f;
            recordeNovoBanda = false;
            faseBanda = 1;
            quadroDaAcao = Time.frameCount;
        }

        private float BaseVolumeBanda
        {
            get { return Mathf.Clamp01(volumeMusica * GanhoMusica(bandaDados != null ? bandaDados.musica : "musica_banda") * .75f); }
        }

        private void PararSomBanda()
        {
            if (bandaSom != null && bandaSom.isPlaying)
                bandaSom.Stop();
        }

        private void FecharBanda()
        {
            PararSomBanda();
            sessaoBanda = null;
            faseBanda = 0;
            painel = "";
            quadroDaAcao = Time.frameCount;
        }

        private void TerminarBanda()
        {
            faseBanda = 2;
            quadroDaAcao = Time.frameCount;
            var s = sessaoBanda;
            if (s.Pontos > estado.bandaRecorde)
            {
                recordeNovoBanda = estado.bandaRecorde > 0 || s.Pontos > 0;
                estado.bandaRecorde = s.Pontos;
            }

            estado.bandaEstrelas = Mathf.Max(estado.bandaEstrelas, s.Estrelas);
            Salvar();
            TocarSom(s.Estrelas >= 2 ? "vitoria" : "objetivo", .5f, 0f);
        }

        // Cada músico marca o passo no compasso do dobrado, do seu jeito: o maestro rege e pende para os lados,
        // o bombo pesa nos tempos fortes, a caixa é miúda e rápida, o trombone vai e volta com a vara e a tuba
        // balança devagar com o peso do instrumento. Pequenos atrasos entre eles tiram o ar de "grudados".
        private static readonly float[] AtrasoMusicoBanda = { 0f, .05f, .02f, .08f, .11f };
        private static readonly float[] PuloMusicoBanda = { .01f, .016f, .012f, .013f, .018f };
        private static readonly float[] GiroMusicoBanda = { 1.2f, .6f, .5f, 1.1f, .9f };

        private void AnimarBandaFesta()
        {
            if (corposBanda == null || corposBanda[0] == null || !corposBanda[0].gameObject.activeInHierarchy)
                return;
            bool movimento = !(apresentacao != null && apresentacao.reduzirMovimento);
            float batida, pulo, lado;
            BalancoBanda(out batida, out pulo, out lado);
            for (int i = 0; i < corposBanda.Length; i++)
            {
                var corpo = corposBanda[i];
                var musico = musicosBanda[i];
                if (!movimento)
                {
                    corpo.localScale = Vector3.one;
                    corpo.localRotation = Quaternion.identity;
                    corpo.localPosition = Vector3.zero;
                    if (musico != null)
                    {
                        musico.peEsquerdo = musico.peDireito = 0f;
                        for (int k = 0; k < musico.valores.Length; k++)
                            musico.valores[k] = 0f;
                    }

                    continue;
                }

                float b = batida - AtrasoMusicoBanda[i];
                int passo = Mathf.FloorToInt(b);
                float fr = b - passo;
                float arco = Mathf.Sin(fr * Mathf.PI);
                // Marcando passo: a cada batida um pé sobe e desce; o corpo sobe junto e assenta na pisada.
                bool esquerdo = (passo & 1) == 0;
                float sobe = arco * .6f - Mathf.Pow(1f - fr, 4f) * .4f;
                float y = sobe * PuloMusicoBanda[i];
                corpo.localScale = new Vector3(1f - y * .4f, 1f + y, 1f);
                // O peso vai para o pé que ficou no chão.
                float peso = (esquerdo ? 1f : -1f) * arco;
                corpo.localRotation = Quaternion.Euler(0f, 0f, peso * GiroMusicoBanda[i]);
                corpo.localPosition = new Vector3(peso * -.008f, 0f, 0f);
                if (musico == null)
                    continue;
                float levanta = 16f * Mathf.Pow(arco, .8f);
                musico.peEsquerdo = esquerdo ? levanta : 0f;
                musico.peDireito = esquerdo ? 0f : levanta;
                var v = musico.valores;
                switch (i)
                {
                    case 0:
                        // A batuta marca o compasso em dois: desce na batida e sobe no contratempo.
                        v[0] = Mathf.Cos(b * Mathf.PI) * 9f + Mathf.Pow(1f - fr, 6f) * 4f;
                        v[1] = Mathf.Sin(b * Mathf.PI + 1.2f) * 5f;
                        break;
                    case 1:
                        // Bombo: a maceta bate no começo da batida e volta; o tempo forte é mais largo.
                        v[0] = Mathf.Pow(arco, .7f) * ((passo & 1) == 0 ? 18f : 10f);
                        break;
                    case 2:
                        // Caixa: colcheias, uma baqueta de cada vez.
                        float e = b * 2f;
                        int toque = Mathf.FloorToInt(e);
                        float fe = Mathf.Sin((e - toque) * Mathf.PI);
                        v[0] = (toque & 1) == 0 ? -16f * fe : 0f;
                        v[1] = (toque & 1) == 1 ? 16f * fe : 0f;
                        break;
                    case 3:
                        // A vara do trombone muda de posição a cada duas batidas.
                        v[0] = Mathf.Sin(b * Mathf.PI * .5f) * 13f;
                        break;
                    default:
                        // Tuba: os dedos apertam os pistões em cada batida.
                        v[0] = Mathf.Pow(1f - fr, 3f) * 5f;
                        break;
                }
            }
        }

        // Fase do compasso: "pulo" vale 1 na batida e cai até a próxima; "lado" vai de -1 a 1 a cada duas batidas.
        private void BalancoBanda(out float batida, out float pulo, out float lado)
        {
            batida = (TocandoBanda ? Mathf.Max(0f, TempoBanda) : Time.unscaledTime) * BatidasPorMinutoBanda / 60f;
            float fracao = batida - Mathf.Floor(batida);
            pulo = Mathf.Pow(1f - fracao, 3f);
            lado = Mathf.Sin(batida * Mathf.PI);
        }

        private void AtualizarNetoTrompete()
        {
            bool ativo = painel == "banda";
            if (!ativo)
            {
                if (netoTrompete != null && netoTrompete.enabled)
                {
                    netoTrompete.enabled = false;
                    if (quadroNetoBanda != null)
                        quadroNetoBanda.enabled = true;
                }

                return;
            }

            if (!quadrosTrompeteTentados)
            {
                quadrosTrompeteTentados = true;
                var lista = new List<Sprite>();
                for (int i = 0; i < 4; i++)
                {
                    var q = Resources.Load<Sprite>(PastaArteRoteiro + "festa_neto_trompete_" + i);
                    if (q != null)
                        lista.Add(q);
                }

                quadrosTrompete = lista.Count == 4 ? lista.ToArray() : null;
            }

            if (quadrosTrompete == null)
                return;
            if (quadroNetoBanda == null)
            {
                foreach (var ator in GetComponentsInChildren<MTMAtorV22>(true))
                    if (ator.tipo == MTMAtorV22.Tipo.Jogador)
                    {
                        quadroNetoBanda = ator.GetComponent<SpriteRenderer>();
                        visualNetoBanda = ator.GetComponent<MTMNetoVisual>();
                        break;
                    }

                if (quadroNetoBanda == null || quadroNetoBanda.sprite == null)
                    return;
            }

            if (netoTrompete == null)
            {
                var go = new GameObject("Neto tocando trompete");
                go.transform.SetParent(quadroNetoBanda.transform, false);
                netoTrompete = go.AddComponent<SpriteRenderer>();
                netoTrompete.spriteSortPoint = SpriteSortPoint.Pivot;
            }

            // Mesma altura do desenho de sempre (o quadro atual, com a escala do desenho pintado).
            var atual = quadroNetoBanda.sprite;
            if (atual != null && quadroNetoBanda.enabled)
            {
                float alturaNeto = atual.rect.height / atual.pixelsPerUnit * (visualNetoBanda != null ? visualNetoBanda.escalaVisual : 1f);
                float alturaTrompete = quadrosTrompete[0].rect.height / quadrosTrompete[0].pixelsPerUnit;
                float escala = alturaNeto / Mathf.Max(.01f, alturaTrompete) * 1.04f;
                netoTrompete.transform.localScale = new Vector3(Mathf.Sign(quadroNetoBanda.transform.localScale.x) * escala, escala, 1f);
            }

            quadroNetoBanda.enabled = false;
            netoTrompete.enabled = true;
            netoTrompete.sortingLayerID = quadroNetoBanda.sortingLayerID;
            netoTrompete.sortingOrder = quadroNetoBanda.sortingOrder;
            int quadro = 0;
            if (TocandoBanda && TempoBanda >= 0f)
            {
                float ultimoAcerto = -10f;
                for (int i = 0; i < MaxTrilhasBanda; i++)
                    ultimoAcerto = Mathf.Max(ultimoAcerto, acertoTrilhaBanda[i]);
                if (Time.unscaledTime - ultimoAcerto < .16f)
                    quadro = 2 + acertosBanda % 2;
                else
                    quadro = Mathf.FloorToInt(TempoBanda * BatidasPorMinutoBanda / 60f) % 2;
            }

            netoTrompete.sprite = quadrosTrompete[quadro];
            // O Neto também balança no compasso (só enquanto toca).
            float bat, pul, lad;
            BalancoBanda(out bat, out pul, out lad);
            bool mexe = TocandoBanda && !(apresentacao != null && apresentacao.reduzirMovimento);
            netoTrompete.transform.position = quadroNetoBanda.transform.position + Vector3.up * (mexe ? pul * .035f : 0f);
            netoTrompete.transform.localRotation = Quaternion.Euler(0f, 0f, mexe ? -lad * 1.8f : 0f);
        }

        private void AtualizarBanda()
        {
            if (painel != "banda" || faseBanda != 1 || sessaoBanda == null)
                return;
            float t = TempoBanda;
            // Errou: a banda abafa um instante. No fim, a música desce até sumir.
            if (bandaSom != null)
            {
                float alvo = BaseVolumeBanda * (Time.unscaledTime < errouBandaAte ? .55f : 1f);
                float fim = sessaoBanda.Fim;
                if (t > fim)
                    alvo *= Mathf.Clamp01(1f - (t - fim) / 1.5f);
                bandaSom.volume = Mathf.MoveTowards(bandaSom.volume, alvo, Time.unscaledDeltaTime * 3f);
            }

            if (sessaoBanda.Atualizar(t) > 0)
                MostrarJulgamentoBanda(MTMJulgamentoBanda.Errou);
            if (sessaoBanda.Terminou(t) && t > sessaoBanda.Fim + 1.5f)
            {
                PararSomBanda();
                TerminarBanda();
            }
        }

        private void MostrarJulgamentoBanda(MTMJulgamentoBanda j, int trilha = -1)
        {
            julgamentoBandaDesde = Time.unscaledTime;
            trilhaJulgamentoBanda = trilha;
            medidorBanda = Mathf.Clamp01(medidorBanda + (j == MTMJulgamentoBanda.Perfeito ? .05f : j == MTMJulgamentoBanda.Bom ? .025f : -.08f));
            if (sessaoBanda != null && j != MTMJulgamentoBanda.Errou)
            {
                int seq = sessaoBanda.Sequencia;
                if (seq == 10 || seq == 25 || seq == 50 || (seq >= 100 && seq % 50 == 0))
                {
                    marcoBanda = seq + " seguidas!";
                    marcoBandaDesde = Time.unscaledTime;
                }
            }
            switch (j)
            {
                case MTMJulgamentoBanda.Perfeito:
                    julgamentoBanda = "Perfeito!";
                    corJulgamentoBanda = OuroHUD;
                    break;
                case MTMJulgamentoBanda.Bom:
                    julgamentoBanda = "Bom";
                    corJulgamentoBanda = CremeHUD;
                    break;
                default:
                    julgamentoBanda = "Errou";
                    corJulgamentoBanda = PerigoHUD;
                    errouBandaAte = Time.unscaledTime + .3f;
                    break;
            }
        }

        private void TeclasBanda()
        {
            Parar();
            if (quadroDaAcao == Time.frameCount)
                return;
            if (faseBanda == 1)
            {
                if (sessaoBanda == null)
                    return;
                float t = TempoBanda;
                for (int i = 0; i < sessaoBanda.Trilhas; i++)
                {
                    if (!MTMEntrada.TocouTrilha(i))
                        continue;
                    apertoTrilhaBanda[i] = Time.unscaledTime;
                    int indice;
                    var j = sessaoBanda.Tocar(i, t, out indice);
                    if (j == MTMJulgamentoBanda.Nenhum)
                        continue;
                    acertoTrilhaBanda[i] = Time.unscaledTime;
                    acertosBanda++;
                    MostrarJulgamentoBanda(j, i);
                    SoltarFestaBanda(i, j);
                }

                if (MTMEntrada.Apertou('x'))
                {
                    PararSomBanda();
                    faseBanda = 0;
                }

                return;
            }

            if (faseBanda == 0)
            {
                if (MTMEntrada.Apertou('h') || MTMEntrada.Apertou('q'))
                    bandaFacil = !bandaFacil;
                if (MTMEntrada.Apertou('e'))
                    ComecarBanda();
                else if (MTMEntrada.Apertou('x'))
                    FecharBanda();
                return;
            }

            if (MTMEntrada.Apertou('r') || MTMEntrada.Apertou('h'))
                ComecarBanda();
            else if (MTMEntrada.Apertou('e') || MTMEntrada.Apertou('x'))
                FecharBanda();
        }

        // ---------- tela ----------

        private void BandaUI()
        {
            if (!CarregarBanda())
            {
                Rect r = new Rect(PainelBanda.x, 260, PainelBanda.width, 200);
                PainelHUD(r);
                TextoTecido(new Rect(r.x + 30, r.y + 30, r.width - 60, 90), "As notas da banda não abriram (o Console explica o motivo).", 17, CremeHUD, false, TextAnchor.MiddleCenter);
                if (BotaoTecido(new Rect(r.x + 125, r.yMax - 64, 240, 42), "Voltar", true))
                    FecharBanda();
                return;
            }

            if (faseBanda == 1 && sessaoBanda != null)
                PistaBandaUI();
            else if (faseBanda == 2 && sessaoBanda != null)
                ResultadoBandaUI();
            else
                ConviteBandaUI();
        }

        private string TeclaTrilhaBanda(int i)
        {
            return MTMEntrada.UsandoControle ? BotoesTrilhaBanda[i] : TeclasTrilhaBanda[i];
        }

        // Fundo do painel da direita: escurece só esse lado, a praça continua à vista.
        private void FundoPainelBanda(Rect r)
        {
            ArredondadoHUD(new Rect(r.x, r.y + 4, r.width, r.height), new Color(0, 0, 0, .4f));
            ArredondadoHUD(r, FundoTear);
            TramaHUD(new Rect(r.x + 1, r.y + 14, 5, r.height - 28));
        }

        private void ConviteBandaUI()
        {
            Rect r = PainelBanda;
            FundoPainelBanda(r);
            float x = r.x + 30, w = r.width - 60;
            TextoTecido(new Rect(x, r.y + 24, w, 20), "FESTA NA PRAÇA · BANDA MUNICIPAL", 12, OuroHUD, true);
            TextoTecido(new Rect(x, r.y + 44, w, 36), "Tocar com a banda", 28, CremeHUD, true);
            TextoTecido(new Rect(x, r.y + 84, w, 80),
                "A Banda de Música Maestro Raimundo Correia anima a festa com um dobrado. O maestro empresta um trompete ao Neto: " +
                "o trompete leva a melodia, a parte que mais se ouve da banda.", 15, CremeFracoHUD);
            TextoTecido(new Rect(x, r.y + 164, w, 44),
                "O trompete tem três pistões. Cada nota desce na trilha do pistão certo: toque quando ela chegar à linha.", 15, CremeHUD);

            int n = TrilhasBanda;
            float largura = w / n;
            for (int i = 0; i < n; i++)
            {
                float cx = x + (i + .5f) * largura;
                NotaBandaUI(cx, r.y + 244, 44f, CoresTrilhaBanda[i], 1f);
                TextoTecido(new Rect(cx - largura * .5f, r.y + 270, largura, 22), NomesTrilhaBanda[i], 14, CremeHUD, true, TextAnchor.MiddleCenter);
                string tecla = TeclaTrilhaBanda(i);
                float lt = Mathf.Max(28f, EstiloTecido(14, true, TextAnchor.MiddleCenter).CalcSize(new GUIContent(tecla)).x + 14f);
                TeclaHUD(cx - lt * .5f, r.y + 296, tecla, 1f, 14, 28f);
            }

            TextoTecido(new Rect(x, r.y + 334, w, 20),
                MTMEntrada.UsandoControle ? "Também vale o direcional: ← ↑ →." : "Também valem 1 2 3 ou as setas ← ↓ →.", 13, CremeFracoHUD, false, TextAnchor.MiddleCenter);

            float yModo = r.y + 370;
            TextoTecido(new Rect(x, yModo + 9, 120, 24), "Andamento", 15, CremeHUD, true);
            if (BotaoTecido(new Rect(x + 120, yModo, 150, 40), "Fácil", bandaFacil))
                bandaFacil = true;
            if (BotaoTecido(new Rect(x + 280, yModo, 150, 40), "Normal", !bandaFacil))
                bandaFacil = false;
            TextoTecido(new Rect(x, yModo + 48, w, 20),
                bandaFacil ? "Menos notas, só as principais da melodia." : "Todas as notas da melodia.", 13, CremeFracoHUD);
            // Sincronia: para cada computador acertar o atraso do som.
            float ySinc = yModo + 84;
            TextoTecido(new Rect(x, ySinc + 7, 120, 24), "Sincronia", 15, CremeHUD, true);
            if (BotaoTecido(new Rect(x + 120, ySinc, 44, 36), "-"))
                MudarSincroniaBanda(-10);
            TextoTecido(new Rect(x + 168, ySinc + 7, 92, 24), (ajusteSincroniaBanda > 0 ? "+" : "") + ajusteSincroniaBanda + " ms", 15, CremeHUD, true, TextAnchor.UpperCenter);
            if (BotaoTecido(new Rect(x + 264, ySinc, 44, 36), "+"))
                MudarSincroniaBanda(10);
            if (ajusteSincroniaBanda != 0 && BotaoTecido(new Rect(x + 320, ySinc, 110, 36), "Zerar"))
                MudarSincroniaBanda(-ajusteSincroniaBanda);
            TextoTecido(new Rect(x, ySinc + 42, w, 36), "Se as notas chegam antes do som, aumente; se chegam depois, diminua.", 12, CremeFracoHUD);
            if (estado.bandaRecorde > 0)
                TextoTecido(new Rect(x, ySinc + 80, w, 22), "Seu recorde: " + estado.bandaRecorde + " pontos · " + EstrelasTexto(estado.bandaEstrelas), 13, AlfaTecido(OuroHUD, .9f));

            if (BotaoTecido(new Rect(x, r.yMax - 66, 250, 44), TextoParaControle("Começar  [E]"), true))
                ComecarBanda();
            if (BotaoTecido(new Rect(r.xMax - 30 - 170, r.yMax - 66, 170, 44), TextoParaControle("Voltar  [Esc]")))
                FecharBanda();
        }

        private static string EstrelasTexto(int estrelas)
        {
            return estrelas <= 0 ? "sem estrelas ainda" : estrelas == 1 ? "1 estrela" : estrelas + " estrelas";
        }

        // Cores das bandeirolas da festa (as mesmas do enfeite da praça).
        private static readonly Color[] CoresBandeirolaBanda =
        {
            new Color(.80f, .24f, .18f), new Color(.93f, .76f, .22f), new Color(.24f, .45f, .74f), new Color(.30f, .62f, .30f), new Color(.94f, .91f, .84f)
        };

        // Confete e notinhas que saem do pistão num acerto.
        private struct FestaBanda
        {
            public Vector2 origem, velocidade;
            public Color cor;
            public float nasce, gira;
            public bool nota;
        }

        private readonly List<FestaBanda> festaBanda = new List<FestaBanda>();
        private Texture2D texBandeirolaBanda;
        private float batidaRetaA, batidaRetaB = 60f / 112.5f;
        private MTMSessaoBanda sessaoRetaBanda;

        private void SoltarFestaBanda(int trilha, MTMJulgamentoBanda j)
        {
            if (apresentacao != null && apresentacao.reduzirMovimento)
                return;
            float agora = Time.unscaledTime;
            float cx = CentroTrilhaBanda(trilha);
            festaBanda.RemoveAll(f => agora - f.nasce > 1.2f);
            // Uma notinha sempre; confete só no "perfeito".
            festaBanda.Add(new FestaBanda
            {
                origem = new Vector2(cx, LinhaEstradaY - 30), velocidade = new Vector2(UnityEngine.Random.Range(-30f, 30f), -120f),
                cor = Color.Lerp(CoresTrilhaBanda[trilha], Color.white, .35f), nasce = agora, nota = true, gira = UnityEngine.Random.Range(-1f, 1f)
            });
            if (j != MTMJulgamentoBanda.Perfeito)
                return;
            for (int k = 0; k < 9; k++)
            {
                float ang = UnityEngine.Random.Range(-160f, -20f) * Mathf.Deg2Rad;
                float vel = UnityEngine.Random.Range(140f, 260f);
                festaBanda.Add(new FestaBanda
                {
                    origem = new Vector2(cx, LinhaEstradaY), velocidade = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * vel,
                    cor = CoresBandeirolaBanda[UnityEngine.Random.Range(0, CoresBandeirolaBanda.Length)], nasce = agora, gira = UnityEngine.Random.Range(-1f, 1f)
                });
            }
        }

        // Tempo (segundos da música) de uma batida, pela reta que passa pelas notas da partitura.
        private float TempoDaBatidaBanda(float batida)
        {
            if (sessaoRetaBanda != sessaoBanda)
            {
                sessaoRetaBanda = sessaoBanda;
                var ns = sessaoBanda.Notas;
                double sx = 0, sy = 0, sxx = 0, sxy = 0;
                for (int i = 0; i < ns.Count; i++)
                {
                    sx += ns[i].batida; sy += ns[i].t; sxx += ns[i].batida * (double)ns[i].batida; sxy += ns[i].batida * (double)ns[i].t;
                }

                double d = ns.Count * sxx - sx * sx;
                if (ns.Count > 1 && System.Math.Abs(d) > 1e-6)
                {
                    batidaRetaB = (float)((ns.Count * sxy - sx * sy) / d);
                    batidaRetaA = (float)((sy - batidaRetaB * sx) / ns.Count);
                }
            }

            return batidaRetaA + batidaRetaB * batida;
        }

        private void BandeirolaBanda(Rect r, Color cor)
        {
            if (texBandeirolaBanda == null)
            {
                const int n = 32;
                texBandeirolaBanda = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Bandeirola", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear };
                var px = new Color[n * n];
                // Triângulo com a ponta para baixo (y da textura cresce para cima).
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float meia = (y + .5f) / n * (n * .5f);
                        float a = Mathf.Clamp01(meia - Mathf.Abs(x + .5f - n * .5f) + .5f);
                        px[y * n + x] = new Color(1, 1, 1, a);
                    }

                texBandeirolaBanda.SetPixels(px);
                texBandeirolaBanda.Apply(false, true);
            }

            Color antiga = GUI.color;
            GUI.color = cor;
            GUI.DrawTexture(r, texBandeirolaBanda);
            GUI.color = antiga;
        }

        // Estrada de notas em perspectiva (como nos jogos de guitarra): a pista foge para o fundo, as notas
        // nascem na névoa, crescem e chegam aos botões dos pistões na linha de toque.
        private const float CentroEstradaX = 1036f, LinhaEstradaY = 584f, HorizonteEstradaY = 104f;
        private const float MeiaBaseEstrada = 178f, MeiaTopoEstrada = 58f, CurvaEstrada = 2.2f;
        private Material materialEstrada;
        private float medidorBanda = .5f, medidorBandaVisto = .5f;
        private string marcoBanda = "";
        private float marcoBandaDesde = -10f;

        private static float ProfundidadeEstrada(float z)
        {
            return (1f + CurvaEstrada) * z / (1f + CurvaEstrada * Mathf.Max(-.2f, z));
        }

        // u vai de -0,5 (borda esquerda) a 0,5 (borda direita); z de 0 (linha de toque) a 1 (horizonte).
        private static Vector2 PontoEstrada(float u, float z)
        {
            float f = ProfundidadeEstrada(z);
            float meia = Mathf.LerpUnclamped(MeiaBaseEstrada, MeiaTopoEstrada, f);
            return new Vector2(CentroEstradaX + u * 2f * meia, Mathf.LerpUnclamped(LinhaEstradaY, HorizonteEstradaY, f));
        }

        private static float EscalaEstrada(float z)
        {
            return Mathf.LerpUnclamped(MeiaBaseEstrada, MeiaTopoEstrada, ProfundidadeEstrada(z)) / MeiaBaseEstrada;
        }

        private static float MeioTrilhaEstrada(int trilha, int trilhas)
        {
            return -.5f + (trilha + .5f) / Mathf.Max(1, trilhas);
        }

        private float CentroTrilhaBanda(int trilha)
        {
            return PontoEstrada(MeioTrilhaEstrada(trilha, TrilhasBanda), 0f).x;
        }

        private bool ComecarEstrada()
        {
            if (Event.current.type != EventType.Repaint)
                return false;
            if (materialEstrada == null)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null)
                    return false;
                materialEstrada = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                materialEstrada.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                materialEstrada.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                materialEstrada.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                materialEstrada.SetInt("_ZWrite", 0);
                materialEstrada.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            materialEstrada.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            return true;
        }

        private static void TerminarEstrada()
        {
            GL.End();
            GL.PopMatrix();
        }

        private static void VerticeEstrada(Vector2 p, Color c)
        {
            Vector3 s = GUI.matrix.MultiplyPoint3x4(new Vector3(p.x, p.y, 0f));
            GL.Color(c);
            GL.Vertex3(s.x, Screen.height - s.y, 0f);
        }

        // Quadrilátero na estrada entre as colunas u0..u1 e as profundidades z0 (perto) .. z1 (longe).
        private static void FaixaEstrada(float u0, float u1, float z0, float z1, Color perto, Color longe)
        {
            VerticeEstrada(PontoEstrada(u0, z0), perto);
            VerticeEstrada(PontoEstrada(u1, z0), perto);
            VerticeEstrada(PontoEstrada(u1, z1), longe);
            VerticeEstrada(PontoEstrada(u0, z1), longe);
        }

        private static void QuadEstrada(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color cor)
        {
            VerticeEstrada(a, cor);
            VerticeEstrada(b, cor);
            VerticeEstrada(c, cor);
            VerticeEstrada(d, cor);
        }

        // Linha reta de espessura fixa (em pixels da tela de 1280x720).
        private static void TracoEstrada(Vector2 a, Vector2 b, float espessura, Color cor)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(-d.y, d.x) * espessura * .5f;
            QuadEstrada(a + n, b + n, b - n, a - n, cor);
        }

        private static float Neblina(float z)
        {
            return Mathf.Clamp01((1f - z) / .22f);
        }

        private void PistaBandaUI()
        {
            var s = sessaoBanda;
            float t = TempoBanda;
            float agora = Time.unscaledTime;
            bool movimento = !(apresentacao != null && apresentacao.reduzirMovimento);
            int trilhas = s.Trilhas;
            TempoDaBatidaBanda(0f);
            float batidaAgora = (t - batidaRetaA) / Mathf.Max(.1f, batidaRetaB);
            float pulsoBatida = movimento ? Mathf.Pow(1f - Mathf.Repeat(batidaAgora, 1f), 3f) : 0f;
            medidorBandaVisto = Mathf.MoveTowards(medidorBandaVisto, medidorBanda, Time.unscaledDeltaTime * .8f);
            const float Perto = -.035f, Longe = 1.02f;

            // ---------- Estrada (desenho em perspectiva) ----------
            if (ComecarEstrada())
            {
                const int fatias = 20;
                var couro = new Color(.13f, .085f, .06f, .94f);
                // Sombra larga atrás da estrada.
                FaixaEstrada(-.56f, .56f, Perto - .03f, Longe, new Color(0, 0, 0, .45f), new Color(0, 0, 0, 0f));
                for (int k = 0; k < fatias; k++)
                {
                    float z0 = Mathf.Lerp(Perto, Longe, k / (float)fatias), z1 = Mathf.Lerp(Perto, Longe, (k + 1f) / fatias);
                    FaixaEstrada(-.5f, .5f, z0, z1, AlfaTecido(couro, couro.a * Neblina(z0)), AlfaTecido(couro, couro.a * Neblina(z1)));
                    for (int i = 0; i < trilhas; i++)
                    {
                        float aperto = Mathf.Clamp01(1f - (agora - apertoTrilhaBanda[i]) / .2f);
                        float u0 = -.5f + i / (float)trilhas, u1 = u0 + 1f / trilhas;
                        // Cada trilha com um tom da cor do pistão, que acende quando o botão é apertado.
                        float forca = .13f + aperto * .22f * Mathf.Clamp01(1f - z0 * 1.4f);
                        float forca1 = .13f + aperto * .22f * Mathf.Clamp01(1f - z1 * 1.4f);
                        FaixaEstrada(u0 + .006f, u1 - .006f, z0, z1, AlfaTecido(CoresTrilhaBanda[i], forca * Neblina(z0)), AlfaTecido(CoresTrilhaBanda[i], forca1 * Neblina(z1)));
                    }
                }

                // Linhas do compasso descendo com a música.
                int primeira = Mathf.FloorToInt(batidaAgora);
                for (int bt = primeira; bt < primeira + 10; bt++)
                {
                    float z = (TempoDaBatidaBanda(bt) - t) / AntecedenciaBanda;
                    if (z < Perto || z > 1f)
                        continue;
                    bool compasso = ((bt % 4) + 4) % 4 == 0;
                    float esp = (compasso ? 4f : 2f) * EscalaEstrada(z);
                    float a = (compasso ? .38f : .16f) * Neblina(z);
                    TracoEstrada(PontoEstrada(-.5f, z), PontoEstrada(.5f, z), esp, AlfaTecido(CremeHUD, a));
                }

                // Divisões das trilhas e os trilhos dourados das bordas.
                for (int i = 1; i < trilhas; i++)
                {
                    float u = -.5f + i / (float)trilhas;
                    for (int k = 0; k < 10; k++)
                    {
                        float z0 = Mathf.Lerp(Perto, Longe, k / 10f), z1 = Mathf.Lerp(Perto, Longe, (k + 1) / 10f);
                        TracoEstrada(PontoEstrada(u, z0), PontoEstrada(u, z1), 1.5f, AlfaTecido(OuroHUD, .3f * Neblina(z1)));
                    }
                }

                for (int lado = -1; lado <= 1; lado += 2)
                    for (int k = 0; k < 10; k++)
                    {
                        float z0 = Mathf.Lerp(Perto, Longe, k / 10f), z1 = Mathf.Lerp(Perto, Longe, (k + 1) / 10f);
                        TracoEstrada(PontoEstrada(lado * .5f, z0), PontoEstrada(lado * .5f, z1), 5f * EscalaEstrada(z0), AlfaTecido(Color.Lerp(OuroHUD, CremeHUD, pulsoBatida * .5f), .9f * Neblina(z1)));
                    }

                // Linha de toque: faixa de metal (avermelha num erro).
                bool errou = agora < errouBandaAte;
                Color corLinha = errou ? PerigoHUD : Color.Lerp(OuroHUD, CremeHUD, .35f + pulsoBatida * .4f);
                TracoEstrada(PontoEstrada(-.52f, 0f), PontoEstrada(.52f, 0f), 12f, new Color(0, 0, 0, .45f));
                TracoEstrada(PontoEstrada(-.52f, 0f), PontoEstrada(.52f, 0f), 5f, corLinha);
                TerminarEstrada();
            }

            // ---------- Botões dos pistões na linha de toque ----------
            for (int i = 0; i < trilhas; i++)
            {
                Vector2 c = PontoEstrada(MeioTrilhaEstrada(i, trilhas), 0f);
                float aperto = Mathf.Clamp01(1f - (agora - apertoTrilhaBanda[i]) / .12f);
                float acerto = Mathf.Clamp01(1f - (agora - acertoTrilhaBanda[i]) / .25f);
                float w = 92f, h = 52f;
                DiscoHUD(new Rect(c.x - w * .5f, c.y - h * .5f + 5, w, h), new Color(0, 0, 0, .5f));
                DiscoHUD(new Rect(c.x - w * .5f, c.y - h * .5f, w, h), Color.Lerp(new Color(.55f, .4f, .16f), OuroHUD, .25f + acerto * .75f));
                DiscoHUD(new Rect(c.x - w * .5f + 6, c.y - h * .5f + 4, w - 12, h - 8), Color.Lerp(Color.Lerp(CoresTrilhaBanda[i], Color.black, .35f), CoresTrilhaBanda[i], .4f + aperto * .6f));
                // Tampa de madrepérola: afunda e se apaga quando o botão está apertado.
                float afunda = movimento ? aperto * 4f : 0f;
                float tw = 46f - aperto * 8f, th = 24f - aperto * 4f;
                DiscoHUD(new Rect(c.x - tw * .5f, c.y - th * .5f - 3 + afunda, tw, th), Color.Lerp(new Color(.95f, .92f, .84f), CoresTrilhaBanda[i], .2f + aperto * .45f));
                DiscoHUD(new Rect(c.x - tw * .3f, c.y - th * .42f - 3 + afunda, tw * .32f, th * .3f), new Color(1, 1, 1, .6f));
                TextoTecido(new Rect(c.x - 60, c.y + 34, 120, 18), NomesTrilhaBanda[i], 12, AlfaTecido(CremeHUD, .9f), true, TextAnchor.MiddleCenter);
                string tecla = TeclaTrilhaBanda(i);
                float lt = Mathf.Max(24f, EstiloTecido(13, true, TextAnchor.MiddleCenter).CalcSize(new GUIContent(tecla)).x + 14f);
                TeclaHUD(c.x - lt * .5f, c.y + 56, tecla);
            }

            // ---------- Notas ----------
            var notas = s.Notas;
            int ultima = -1;
            for (int k = 0; k < notas.Count; k++)
            {
                if (notas[k].t - t > AntecedenciaBanda * Longe)
                    break;
                ultima = k;
            }

            // Desenha do fundo para a frente: as notas de perto ficam por cima.
            for (int k = ultima; k >= 0; k--)
            {
                var n = notas[k];
                float falta = n.t - t;
                if (falta < -.25f)
                    break;
                var r = s.Resultado(k);
                if (r == MTMJulgamentoBanda.Perfeito || r == MTMJulgamentoBanda.Bom)
                    continue;
                float z = falta / AntecedenciaBanda;
                Vector2 p = PontoEstrada(MeioTrilhaEstrada(n.trilha, trilhas), z);
                float e = EscalaEstrada(z) * (n.meio ? .82f : 1f);
                float alfa = (r == MTMJulgamentoBanda.Errou ? .3f : 1f) * Mathf.Clamp01((1f - z) / .18f);
                float w = 74f * e, h = 40f * e;
                Color cor = CoresTrilhaBanda[n.trilha];
                DiscoHUD(new Rect(p.x - w * .5f, p.y - h * .5f + 5 * e, w, h), new Color(0, 0, 0, .4f * alfa));
                DiscoHUD(new Rect(p.x - w * .5f, p.y - h * .5f, w, h), AlfaTecido(Color.Lerp(cor, Color.black, .45f), alfa));
                DiscoHUD(new Rect(p.x - w * .42f, p.y - h * .5f + 2 * e, w * .84f, h * .78f), AlfaTecido(cor, alfa));
                DiscoHUD(new Rect(p.x - w * .2f, p.y - h * .38f, w * .4f, h * .3f), AlfaTecido(Color.Lerp(cor, Color.white, .7f), alfa * .85f));
                if (e > .55f)
                    TextoTecido(new Rect(p.x - 20, p.y - h * .5f, 40, h * .9f), (n.trilha + 1).ToString(), Mathf.RoundToInt(15 * e), AlfaTecido(new Color(.18f, .1f, .06f), alfa * .85f), true, TextAnchor.MiddleCenter);
            }

            // ---------- Chamas dos acertos ----------
            for (int i = 0; i < trilhas; i++)
            {
                float d = agora - acertoTrilhaBanda[i];
                if (!movimento || d > .26f)
                    continue;
                Vector2 c = PontoEstrada(MeioTrilhaEstrada(i, trilhas), 0f);
                float v = d / .26f;
                for (int f = 0; f < 5; f++)
                {
                    float sobe = 18f + f * 16f + v * 30f;
                    float lw = (46f - f * 7f) * (1f - v * .5f), lh = (34f - f * 4f) * (1f - v * .4f);
                    // Fogo: miolo claro, depois amarelo, laranja e vermelho; a base leva a cor do pistão.
                    Color cf = f == 0 ? Color.Lerp(Color.white, CoresTrilhaBanda[i], .35f) : f == 1 ? new Color(1f, .86f, .4f) : f == 2 ? new Color(1f, .62f, .2f) : f == 3 ? new Color(.92f, .36f, .14f) : new Color(.7f, .2f, .1f);
                    DiscoHUD(new Rect(c.x - lw * .5f, c.y - sobe - lh * .5f, lw, lh), AlfaTecido(cf, (1f - v) * (.75f - f * .1f)));
                }
            }

            // Confete e notinhas dos acertos.
            for (int k = 0; k < festaBanda.Count; k++)
            {
                var f = festaBanda[k];
                float d = agora - f.nasce;
                float vida = f.nota ? 1f : .7f;
                if (d > vida)
                    continue;
                float a = 1f - d / vida;
                Vector2 pos = f.origem + f.velocidade * d + (f.nota ? Vector2.zero : new Vector2(0f, 420f * d * d));
                if (f.nota)
                    TextoTecido(new Rect(pos.x - 20 + Mathf.Sin(d * 8f + f.gira * 3f) * 6f, pos.y - 14, 40, 28), f.gira > 0 ? "♪" : "♫", 20, AlfaTecido(f.cor, a), true, TextAnchor.MiddleCenter);
                else
                {
                    float tam = 7f + f.gira * 2f;
                    LosangoCompacta(new Rect(pos.x - tam * .5f, pos.y - tam * .5f, tam, tam * (1f + Mathf.Sin(d * 14f + f.gira * 5f) * .4f)), AlfaTecido(f.cor, a));
                }
            }

            // ---------- Painel à esquerda da estrada: pontos, multiplicador e medidor de ritmo ----------
            var cultura = new System.Globalization.CultureInfo("pt-BR");
            float px = 742f;
            ArredondadoHUD(new Rect(px - 6, 360, 140, 330), new Color(.1f, .065f, .045f, .82f));
            TramaHUD(new Rect(px - 5, 372, 4, 306), .6f);
            TextoTecido(new Rect(px + 6, 370, 120, 16), "PONTOS", 11, OuroHUD, true);
            TextoTecido(new Rect(px + 6, 386, 124, 30), s.Pontos.ToString("N0", cultura), 24, CremeHUD, true);

            // Multiplicador: anel com 10 marcas que acendem a cada acerto seguido.
            Vector2 cm = new Vector2(px + 64, 470);
            int mult = s.Multiplicador;
            int marcas = mult >= 4 ? 10 : s.Sequencia % 10;
            Color corMult = mult >= 4 ? new Color(.95f, .55f, .2f) : mult == 3 ? CoresTrilhaBanda[2] : mult == 2 ? OuroHUD : CremeHUD;
            DiscoHUD(new Rect(cm.x - 40, cm.y - 40, 80, 80), new Color(0, 0, 0, .5f));
            for (int k = 0; k < 10; k++)
            {
                float ang = (-90f + k * 36f) * Mathf.Deg2Rad;
                Vector2 q = cm + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 32f;
                LosangoCompacta(new Rect(q.x - 6, q.y - 6, 12, 12), k < marcas ? corMult : new Color(1, 1, 1, .14f));
            }

            float cresce = mult > 1 ? pulsoBatida * 3f : 0f;
            TextoTecido(new Rect(cm.x - 30, cm.y - 16 - cresce * .5f, 60, 32), "x" + mult, 24 + (int)cresce, corMult, true, TextAnchor.MiddleCenter);
            TextoTecido(new Rect(px, 514, 128, 16), s.Sequencia + (s.Sequencia == 1 ? " seguida" : " seguidas"), 12, CremeFracoHUD, true, TextAnchor.MiddleCenter);

            // Medidor de ritmo: meia-lua vermelha, amarela e verde, com o ponteiro.
            Vector2 cr = new Vector2(px + 64, 624);
            if (ComecarEstrada())
            {
                var cores = new[] { PerigoHUD, OuroHUD, new Color(.42f, .72f, .38f) };
                for (int k = 0; k < 18; k++)
                {
                    float a0 = Mathf.PI - k / 18f * Mathf.PI, a1 = Mathf.PI - (k + 1) / 18f * Mathf.PI;
                    Color cor = cores[Mathf.Min(2, k / 6)];
                    Vector2 o0 = new Vector2(Mathf.Cos(a0), -Mathf.Sin(a0)), o1 = new Vector2(Mathf.Cos(a1), -Mathf.Sin(a1));
                    QuadEstrada(cr + o0 * 50f, cr + o1 * 50f, cr + o1 * 36f, cr + o0 * 36f, AlfaTecido(cor, .85f));
                }

                float an = Mathf.PI - Mathf.Clamp01(medidorBandaVisto) * Mathf.PI;
                Vector2 ponta = cr + new Vector2(Mathf.Cos(an), -Mathf.Sin(an)) * 52f;
                TracoEstrada(cr, ponta, 3f, CremeHUD);
                TerminarEstrada();
            }

            DiscoHUD(new Rect(cr.x - 7, cr.y - 7, 14, 14), CremeHUD);
            TextoTecido(new Rect(px, 632, 128, 16), "RITMO", 11, OuroHUD, true, TextAnchor.MiddleCenter);
            TextoTecido(new Rect(px, 652, 128, 16), s.Facil ? "andamento fácil" : "andamento normal", 11, CremeFracoHUD, false, TextAnchor.MiddleCenter);

            // Quanto falta do dobrado: barra fina ao lado do trilho direito.
            float feito = Mathf.Clamp01(t / s.Fim);
            Rect barra = new Rect(CentroEstradaX + MeiaBaseEstrada + 18, HorizonteEstradaY + 40, 5, LinhaEstradaY - HorizonteEstradaY - 40);
            ArredondadoHUD(barra, new Color(0, 0, 0, .45f));
            ArredondadoHUD(new Rect(barra.x, barra.yMax - barra.height * feito, barra.width, barra.height * feito), OuroHUD);

            // Marcos da sequência, no meio da estrada.
            float desdeMarco = agora - marcoBandaDesde;
            if (desdeMarco < 1.3f && marcoBanda.Length > 0)
            {
                float a = Mathf.Clamp01((1.3f - desdeMarco) / .4f);
                float sobe = movimento ? desdeMarco * 12f : 0f;
                TextoTecido(new Rect(CentroEstradaX - 180, 250 - sobe, 360, 44), marcoBanda, 30, AlfaTecido(OuroHUD, a), true, TextAnchor.MiddleCenter);
            }

            // Contagem antes do começo.
            if (t < 0f)
            {
                int conta = Mathf.CeilToInt(-t);
                string texto = conta > 2 ? "Prepare-se..." : conta.ToString();
                TextoTecido(new Rect(CentroEstradaX - 150, 260, 300, 80), texto, conta > 2 ? 26 : 64, OuroHUD, true, TextAnchor.MiddleCenter);
            }

            // Julgamento, em cima do pistão tocado (o erro fica no meio da estrada).
            float desde = agora - julgamentoBandaDesde;
            if (desde < .6f && julgamentoBanda.Length > 0)
            {
                float subida = movimento ? desde * 30f : 0f;
                float jx = trilhaJulgamentoBanda >= 0 ? PontoEstrada(MeioTrilhaEstrada(trilhaJulgamentoBanda, trilhas), 0f).x : CentroEstradaX;
                Rect onde = new Rect(jx - 80, LinhaEstradaY - (trilhaJulgamentoBanda >= 0 ? 118 : 160) - subida, 160, 34);
                TextoTecido(onde, julgamentoBanda, trilhaJulgamentoBanda >= 0 ? 20 : 24, AlfaTecido(corJulgamentoBanda, 1f - desde / .6f), true, TextAnchor.MiddleCenter);
            }

            TextoTecido(new Rect(CentroEstradaX - 150, 694, 300, 18), TextoParaControle("Esc: parar"), 12, CremeFracoHUD, false, TextAnchor.MiddleCenter);
        }

        // Uma nota com cara de pistão de trompete: aro mais escuro, tampa colorida, centro de metal e brilho.
        private void NotaBandaUI(float cx, float cy, float tam, Color cor, float alfa)
        {
            DiscoHUD(new Rect(cx - tam * .5f - 2, cy - tam * .5f + 3, tam + 4, tam + 4), new Color(0, 0, 0, .35f * alfa));
            DiscoHUD(new Rect(cx - tam * .5f, cy - tam * .5f, tam, tam), AlfaTecido(Color.Lerp(cor, Color.black, .35f), alfa));
            float face = tam * .8f;
            DiscoHUD(new Rect(cx - face * .5f, cy - face * .5f, face, face), AlfaTecido(cor, alfa));
            float meio = tam * .3f;
            DiscoHUD(new Rect(cx - meio * .5f, cy - meio * .5f, meio, meio), AlfaTecido(Color.Lerp(cor, new Color(1f, .95f, .8f), .6f), alfa));
            DiscoHUD(new Rect(cx - tam * .24f, cy - tam * .3f, tam * .26f, tam * .16f), new Color(1, 1, 1, .32f * alfa));
        }

        private void ResultadoBandaUI()
        {
            var s = sessaoBanda;
            Rect r = PainelBanda;
            FundoPainelBanda(r);
            float x = r.x + 30, w = r.width - 60;
            string titulo = s.Estrelas == 3 ? "Que dobrado!" : s.Estrelas == 2 ? "A banda gostou!" : s.Estrelas == 1 ? "Bom ensaio!" : "Vamos ensaiar de novo?";
            TextoTecido(new Rect(r.x, r.y + 34, r.width, 40), titulo, 30, OuroHUD, true, TextAnchor.MiddleCenter);

            // Estrelas (losangos, como nas amostras do tear).
            for (int i = 0; i < 3; i++)
            {
                Rect l = new Rect(r.center.x - 108 + i * 78, r.y + 92, 60, 60);
                bool tem = i < s.Estrelas;
                LosangoCompacta(l, tem ? OuroHUD : AlfaTecido(OuroHUD, .25f));
                if (!tem)
                    LosangoCompacta(new Rect(l.x + 8, l.y + 8, l.width - 16, l.height - 16), FundoTear);
            }

            var cultura = new System.Globalization.CultureInfo("pt-BR");
            TextoTecido(new Rect(r.x, r.y + 172, r.width, 40), s.Pontos.ToString("N0", cultura) + " pontos", 26, CremeHUD, true, TextAnchor.MiddleCenter);
            if (recordeNovoBanda)
                TextoTecido(new Rect(r.x, r.y + 210, r.width, 22), "Novo recorde!", 15, OuroHUD, true, TextAnchor.MiddleCenter);
            TextoTecido(new Rect(x, r.y + 246, w, 24),
                "Precisão " + Mathf.RoundToInt(s.Precisao * 100f) + "%  ·  Maior sequência " + s.MaiorSequencia, 16, CremeHUD, false, TextAnchor.MiddleCenter);
            TextoTecido(new Rect(x, r.y + 274, w, 24),
                "Perfeitos " + s.Perfeitos + "  ·  Bons " + s.Bons + "  ·  Erros " + s.Erros, 14, CremeFracoHUD, false, TextAnchor.MiddleCenter);
            TextoTecido(new Rect(x, r.y + 298, w, 22), s.Facil ? "andamento fácil" : "andamento normal", 13, CremeFracoHUD, false, TextAnchor.MiddleCenter);

            string fala = s.Estrelas == 3
                ? "Maestro: \"Tocou como gente da banda! Nas festas da padroeira, a banda abre a procissão e anima a praça.\""
                : s.Estrelas >= 1
                    ? "Maestro: \"Muito bem! Escute a melodia e deixe o pistão acompanhar o som.\""
                    : "Maestro: \"Calma, ninguém entra na banda sabendo. Comece pelo andamento fácil e siga a melodia.\"";
            TextoTecido(new Rect(x, r.y + 340, w, 90), fala, 15, CremeFracoHUD, false, TextAnchor.MiddleCenter);
            if (s.Facil && s.Estrelas >= 2)
                TextoTecido(new Rect(x, r.y + 436, w, 22), "Pronto para o andamento normal?", 14, AlfaTecido(OuroHUD, .9f), true, TextAnchor.MiddleCenter);

            if (BotaoTecido(new Rect(x, r.yMax - 122, w, 44), TextoParaControle("Tocar de novo  [R]")))
                ComecarBanda();
            if (BotaoTecido(new Rect(x, r.yMax - 66, w, 44), TextoParaControle("Voltar à festa  [E]"), true))
                FecharBanda();
        }
    }
}
