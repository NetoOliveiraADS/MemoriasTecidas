using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Som do jogo: música (exploração, noite, festa e tensão), ambiente de vento, passos e efeitos.
    // Os arquivos ficam em Resources/MemoriasTecidas/Sons; variações terminam em _1, _2...
    // Música e ambiente trocam com fade cruzado; os efeitos variam levemente o tom a cada toque.
    public sealed partial class MTMJogo
    {
        private const string PastaSons = "MemoriasTecidas/Sons/";
        private const string ChaveSom = "MemoriasTecidas.Som.";

        private readonly Dictionary<string, AudioClip[]> sons = new Dictionary<string, AudioClip[]>();
        private AudioSource efeitosSom, galopeSom, escutaSom, bicicletaSom, aguaSom;
        private MTMRegiao regiaoAgua;
        private readonly List<MTMSuperficieV23> aguasDoLugar = new List<MTMSuperficieV23>();
        private float bicicletaAndando;
        private readonly AudioSource[] musicaSom = new AudioSource[2], ambienteSom = new AudioSource[2], lugarSom = new AudioSource[2];
        private int musicaAtiva, ambienteAtivo, lugarAtivo;
        private string musicaTocando, ambienteTocando, lugarTocando, painelAnteriorSom = "";
        private float volumeMusica = .7f, volumeEfeitos = 1f;
        private float passoAcumulado, proximoAssobio;
        private int ultimoPasso = -1;
        private readonly MTMDetectorSolo soloDoPasso = new MTMDetectorSolo();
        private MTMEstadoInimigo estadoAnteriorSom;
        private bool somPronto;

        private void PrepararSom()
        {
            volumeMusica = Mathf.Clamp01(PlayerPrefs.GetFloat(ChaveSom + "Musica", .7f));
            volumeEfeitos = Mathf.Clamp01(PlayerPrefs.GetFloat(ChaveSom + "Efeitos", 1f));
            var raiz = new GameObject("Som") { hideFlags = HideFlags.DontSave };
            raiz.transform.SetParent(transform, false);
            efeitosSom = NovaFonteSom(raiz, false);
            // PlayOneShot multiplica pelo volume da fonte: ela fica cheia e cada toque leva o seu volume.
            efeitosSom.volume = 1f;
            galopeSom = NovaFonteSom(raiz, true);
            escutaSom = NovaFonteSom(raiz, true);
            bicicletaSom = NovaFonteSom(raiz, true);
            aguaSom = NovaFonteSom(raiz, true);
            for (int i = 0; i < 2; i++)
            {
                musicaSom[i] = NovaFonteSom(raiz, true);
                ambienteSom[i] = NovaFonteSom(raiz, true);
                lugarSom[i] = NovaFonteSom(raiz, true);
            }

            somPronto = true;
        }

        private static AudioSource NovaFonteSom(GameObject raiz, bool repetir)
        {
            var fonte = raiz.AddComponent<AudioSource>();
            fonte.playOnAwake = false;
            fonte.loop = repetir;
            fonte.spatialBlend = 0f;
            fonte.volume = 0f;
            return fonte;
        }

        private AudioClip[] SonsDe(string nome)
        {
            AudioClip[] lista;
            if (sons.TryGetValue(nome, out lista))
                return lista;
            var achados = new List<AudioClip>();
            var unico = Resources.Load<AudioClip>(PastaSons + nome);
            if (unico != null)
                achados.Add(unico);
            for (int i = 1; i <= 12; i++)
            {
                var variacao = Resources.Load<AudioClip>(PastaSons + nome + "_" + i);
                if (variacao == null)
                    break;
                achados.Add(variacao);
            }

            if (achados.Count == 0)
                Debug.Log("Som: '" + nome + "' não está em Resources/" + PastaSons, this);
            lista = achados.ToArray();
            sons[nome] = lista;
            return lista;
        }

        // Efeito de interface ou de jogo; "variacao" muda o tom em até ± esse valor.
        private void TocarSom(string nome, float volume = 1f, float variacao = .05f)
        {
            if (!somPronto || volumeEfeitos <= 0f)
                return;
            var lista = SonsDe(nome);
            if (lista.Length == 0)
                return;
            int i = Random.Range(0, lista.Length);
            // Na tela inicial os efeitos ficam baixos, para a música de abertura aparecer.
            if (inicioAbertoUI)
                volume *= .45f;
            if (lista.Length > 1 && i == ultimoPasso && nome.StartsWith("passo"))
                i = (i + 1) % lista.Length;
            if (nome.StartsWith("passo"))
                ultimoPasso = i;
            efeitosSom.pitch = 1f + Random.Range(-variacao, variacao);
            efeitosSom.PlayOneShot(lista[i], volume * volumeEfeitos);
        }

        private void AtualizarSom()
        {
            if (!somPronto)
                return;
            float dt = Time.unscaledDeltaTime;
            bool menu = inicioAbertoUI || !string.IsNullOrEmpty(painel);
            // No aviso de fim da luta a música já volta para a exploração.
            bool lutando = EmConfronto && confrontoAtual != null && !encerrandoConfronto;

            // Música: na tela inicial em meio volume; no jogo desce devagar até ficar abaixo dos efeitos.
            // Tensão nas lutas; festa na praça decorada; noite nas horas escuras; exploração no resto.
            // Na abertura de cinema a música sobe e o vento acompanha a bandeira.
            bool abertura = painel == "prologo";
            string musica = lutando ? Ou("musica_luta", "musica_tensao") : abertura || inicioAbertoUI ? Ou("musica_titulo", "musica_exploracao") : MusicaDoLugar();
            // Cada faixa tem o seu ajuste (GanhoMusica) para todas soarem com a mesma força; por cima do
            // vento e do lugar, sem cobrir os passos e os toques.
            // Tocando com a banda, a música da banda vem da fonte do minigame (MTMJogo.BandaUI): o fundo some.
            float alvoMusica = painel == "banda" ? 0f : volumeMusica * GanhoMusica(musica) * (abertura ? .55f : inicioAbertoUI ? .7f : lutando ? .45f : menu || falas != null ? .36f : .3f);
            TrocarLoop(musicaSom, ref musicaAtiva, ref musicaTocando, musica, alvoMusica, abertura || inicioAbertoUI || lutando || painel == "banda" ? 1.5f : 6f, dt);
            // Na festa e na procissão duas músicas se revezam: perto do fim de uma, entra a outra.
            var fonteMusica = musicaSom[musicaAtiva];
            if (MusicaRevezada(musicaTocando) && fonteMusica != null && fonteMusica.clip != null && fonteMusica.isPlaying
                && fonteMusica.time > fonteMusica.clip.length - 5f)
                revezarMusica = !revezarMusica;

            // Ambiente em camadas. O vento fica em todo lugar (quase nada na tela inicial e dentro dos
            // prédios); por cima dele, o som do lugar: pássaros no mato de dia e grilos à noite. A água do
            // rio é uma camada à parte, que depende da distância até a margem. Na abertura, nos interiores
            // e nas lutas só o vento.
            string lugar = abertura || inicioAbertoUI || lutando ? "" : AmbienteDoLugar();
            bool dentro = atual != null && atual.dados != null && atual.dados.interior;
            float vento = abertura ? .4f : inicioAbertoUI ? .12f : dentro ? .15f : lugar.Length > 0 ? .25f : .35f;
            TrocarLoop(ambienteSom, ref ambienteAtivo, ref ambienteTocando, "amb_vento", volumeEfeitos * vento * (menu && !abertura && !inicioAbertoUI ? .5f : 1f), 3f, dt);
            // Sem som do lugar, a camada só desce até sumir (fica com o último som, em silêncio).
            // Os pássaros ficam ao longe: mais baixos que os grilos da noite.
            float alvoLugar = lugar.Length == 0 ? 0f : volumeEfeitos * (menu ? .25f : .5f) * (lugar == "amb_dia" ? .55f : lugar == "amb_noite" ? .7f : 1f);
            TrocarLoop(lugarSom, ref lugarAtivo, ref lugarTocando, lugar.Length > 0 ? lugar : lugarTocando, alvoLugar, 4f, dt);
            AtualizarAguaSom(abertura || inicioAbertoUI || lutando, menu, dt);

            // Painéis: um toque ao abrir.
            if (painel != painelAnteriorSom)
            {
                if (!string.IsNullOrEmpty(painel) && string.IsNullOrEmpty(painelAnteriorSom))
                    TocarSom("ui_abrir", .7f, .03f);
                painelAnteriorSom = painel ?? "";
            }

            AtualizarPassosSom(menu, dt);
            AtualizarBicicletaSom(menu, dt);
            AtualizarTearSom();
            AtualizarConfrontoSom(lutando, dt);
        }

        // Som do lugar por cima do vento. Vazio = só o vento (interiores).
        private string AmbienteDoLugar()
        {
            if (atual == null || atual.dados == null || atual.dados.interior)
                return "";
            string id = atual.dados.id ?? "";
            if (Escuridao > .5f)
                return "amb_noite";
            // A cidade do jogo não tem gente nem carros andando: de dia ela fica só com o vento.
            bool mato = id == "sitio" || id == "serra" || id == "carnaubal" || id == "vila" || id == "fabrica" || id == "rio" || id == "beira";
            return mato ? "amb_dia" : "";
        }

        // Água do rio: some de longe e cresce conforme o Neto chega perto da margem. Cheia até 1,5 unidade
        // da água, sumindo de vez a 16 unidades. Só onde há água desenhada (rio e beira).
        private void AtualizarAguaSom(bool desligar, bool menu, float dt)
        {
            if (aguaSom == null)
                return;
            if (regiaoAgua != atual)
            {
                regiaoAgua = atual;
                aguasDoLugar.Clear();
                if (atual != null && (atual.dados == null || !atual.dados.interior))
                    foreach (var s in atual.GetComponentsInChildren<MTMSuperficieV23>(true))
                        if (s.agua)
                            aguasDoLugar.Add(s);
            }

            float alvo = 0f;
            if (!desligar && aguasDoLugar.Count > 0 && corpo != null)
            {
                float d = DistanciaAgua(corpo.position);
                float perto = 1f - Mathf.InverseLerp(1.5f, 16f, d);
                alvo = volumeEfeitos * (menu ? .3f : .62f) * perto * perto;
            }

            if (alvo > 0f && !aguaSom.isPlaying)
            {
                var lista = SonsDe("amb_rio");
                if (lista.Length > 0)
                {
                    aguaSom.clip = lista[0];
                    aguaSom.Play();
                }
            }

            aguaSom.volume = Mathf.MoveTowards(aguaSom.volume, alvo, dt * .6f);
            if (aguaSom.isPlaying && aguaSom.volume <= .001f && alvo <= 0f)
                aguaSom.Stop();
        }

        // Menor distância (no mundo) do ponto até a água do lugar; zero dentro dela.
        private float DistanciaAgua(Vector2 mundo)
        {
            float menor = float.PositiveInfinity;
            foreach (var s in aguasDoLugar)
            {
                if (s == null || !s.isActiveAndEnabled)
                    continue;
                Vector2[] pontos = s.Pontos();
                Vector2 local = s.transform.InverseTransformPoint(mundo);
                if (MTMCalculosMovimento.DentroPoligono(local, pontos))
                    return 0f;
                for (int i = 0, j = pontos.Length - 1; i < pontos.Length; j = i++)
                {
                    Vector2 a = s.transform.TransformPoint(pontos[j]), b = s.transform.TransformPoint(pontos[i]);
                    Vector2 ab = b - a;
                    float u = Mathf.Clamp01(Vector2.Dot(mundo - a, ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
                    menor = Mathf.Min(menor, Vector2.Distance(mundo, a + ab * u));
                }
            }

            return menor;
        }

        // Música do momento fora das lutas. Na procissão e na festa a banda municipal se reveza com a
        // música de sempre; à noite, a da noite; de dia, cada parte da cidade tem a sua: a cidade (praça,
        // ruas, mercado), o sertão (sítio, serra, carnaubal, vila, fábrica) e o rio. Dentro dos prédios,
        // a de exploração. Sem um arquivo, fica a de exploração.
        private string MusicaDoLugar()
        {
            if (ProcissaoAndando && SonsDe("musica_procissao").Length > 0)
                return Revezar("musica_procissao", "musica_procissao_banda");
            if (FestaNaPraca && SonsDe("musica_festa").Length > 0)
                return Revezar("musica_festa", "musica_banda");
            if (Noite && SonsDe("musica_noite").Length > 0)
                return "musica_noite";
            if (atual == null || atual.dados == null || atual.dados.interior)
                return "musica_exploracao";
            string id = atual.dados.id ?? "";
            if (id == "rio" || id == "beira")
                return Ou("musica_rio", "musica_exploracao");
            if (id == "sitio" || id == "serra" || id == "carnaubal" || id == "vila" || id == "fabrica")
                return Ou("musica_sertao", "musica_exploracao");
            return Ou("musica_cidade", "musica_exploracao");
        }

        private bool revezarMusica;

        // Força de cada música medida com ponderação A (o quanto o ouvido percebe), levada a um nível comum.
        private static float GanhoMusica(string nome)
        {
            switch (nome)
            {
                case "musica_cidade": return .91f;
                case "musica_sertao": return 1.33f;
                case "musica_rio": return 1.4f;
                case "musica_exploracao": return .79f;
                case "musica_noite": return 1.29f;
                case "musica_festa": return .67f;
                case "musica_banda": return 1.04f;
                case "musica_procissao": return .87f;
                case "musica_procissao_banda": return 1.05f;
                case "musica_luta": return 1.04f;
                case "musica_tensao": return 1.36f;
                case "musica_titulo": return .85f;
                default: return 1f;
            }
        }

        private string Revezar(string a, string b)
        {
            return revezarMusica && SonsDe(b).Length > 0 ? b : a;
        }

        private static bool MusicaRevezada(string nome)
        {
            return nome == "musica_festa" || nome == "musica_banda" || nome == "musica_procissao" || nome == "musica_procissao_banda";
        }

        private string Ou(string nome, string reserva)
        {
            return SonsDe(nome).Length > 0 ? nome : reserva;
        }

        // A procissão da missão 8 em volta da Matriz, com Neto na praça acompanhando o cortejo.
        private bool ProcissaoAndando
        {
            get { return etapaEscolta != null && atual != null && atual.dados.id == etapaEscolta.regiao && etapaEscolta.ponto == "pdf_proc_praca"; }
        }

        // A decoração da celebração (missão 14) fica dentro da praça: só está ativa com o Neto lá.
        private bool FestaNaPraca
        {
            get { return festaRoteiro != null && festaRoteiro.activeInHierarchy; }
        }

        // Tear: batida de madeira ao trocar o pedal, pano ao trocar o fio.
        // Compara com o quadro anterior, então vale para mouse, teclado e controle.
        private MTMSessaoTear sessaoTearSom;
        private int nivelTearSom = -1, pedalTearSom = -1, corTearSom = -1;

        private void AtualizarTearSom()
        {
            var s = sessaoTear;
            if (s == null)
            {
                sessaoTearSom = null;
                return;
            }

            // Sessão nova, nível novo ou passagem em andamento: só acompanha, sem tocar.
            bool tocar = s == sessaoTearSom && s.Nivel == nivelTearSom && !passandoTear;
            if (tocar && s.Pedal != pedalTearSom && s.Pedal >= 0 && !s.PedalAutomatico)
                TocarSom("tear_pedal", .8f, .06f);
            if (tocar && s.Cor != corTearSom && s.Cor >= 0)
                TocarSom("tear_fio", .75f, .08f);
            sessaoTearSom = s;
            nivelTearSom = s.Nivel;
            pedalTearSom = s.Pedal;
            corTearSom = s.Cor;
        }

        private void TrocarLoop(AudioSource[] par, ref int ativa, ref string tocando, string nome, float alvo, float fade, float dt)
        {
            if (nome != tocando)
            {
                var lista = SonsDe(nome);
                if (lista.Length > 0)
                {
                    ativa = 1 - ativa;
                    par[ativa].clip = lista[0];
                    par[ativa].volume = 0f;
                    par[ativa].Play();
                }

                tocando = nome;
            }

            float passo = dt / Mathf.Max(.05f, fade);
            for (int i = 0; i < 2; i++)
            {
                var f = par[i];
                if (f == null)
                    continue;
                float meta = i == ativa ? alvo : 0f;
                f.volume = Mathf.MoveTowards(f.volume, meta, passo * Mathf.Max(.2f, Mathf.Max(alvo, f.volume)));
                if (i != ativa && f.isPlaying && f.volume <= .001f)
                    f.Stop();
            }
        }

        private void AtualizarPassosSom(bool menu, float dt)
        {
            // De bicicleta não há passos.
            float rapidez = corpo != null && !menu && falas == null && !NetoAtordoado && !PedalandoBicicleta ? corpo.linearVelocity.magnitude : 0f;
            if (rapidez < .4f)
            {
                passoAcumulado = .45f; // o primeiro passo soa logo que começa a andar
                return;
            }

            passoAcumulado += rapidez * dt;
            float passada = rapidez > 4.2f ? .95f : .72f;
            if (passoAcumulado < passada)
                return;
            passoAcumulado -= passada;
            float volume = rapidez > 4.2f ? .75f : .6f;
            string som = SomDoPasso(corpo != null ? (Vector3)corpo.position : Vector3.zero, out float ajuste);
            TocarSom(som, volume * ajuste, .08f);
        }

        // De bicicleta: o chiado dos pneus e a corrente acompanham a rapidez (mais alto e um pouco mais agudo
        // quanto mais rápido). Ao parar depois de pedalar um pouco, a catraca roda sozinha até parar.
        private void AtualizarBicicletaSom(bool menu, float dt)
        {
            if (bicicletaSom == null)
                return;
            bool pedalando = PedalandoBicicleta && !menu && falas == null && corpo != null;
            float maxima = Mathf.Max(.1f, velocidade * multiplicadorBicicleta);
            float rapidez = pedalando ? Mathf.Clamp01(corpo.linearVelocity.magnitude / maxima) : 0f;
            if (rapidez > .15f)
            {
                if (!bicicletaSom.isPlaying)
                {
                    var lista = SonsDe("bicicleta_rodar");
                    if (lista.Length > 0)
                    {
                        bicicletaSom.clip = lista[0];
                        bicicletaSom.time = Random.Range(0f, lista[0].length * .9f);
                        bicicletaSom.Play();
                    }
                }

                bicicletaAndando += dt;
            }
            else
            {
                if (bicicletaAndando > .6f && pedalando)
                    TocarSom("bicicleta_catraca", .7f, .04f);
                bicicletaAndando = 0f;
            }

            float alvo = volumeEfeitos * (inicioAbertoUI ? 0f : .55f) * rapidez;
            // Sobe rápido ao arrancar e desce rápido ao parar, sem estalo.
            bicicletaSom.volume = Mathf.MoveTowards(bicicletaSom.volume, alvo, dt * 3f);
            bicicletaSom.pitch = .88f + .24f * rapidez;
            if (bicicletaSom.isPlaying && bicicletaSom.volume <= .001f && alvo <= 0f)
                bicicletaSom.Stop();
        }

        // O passo segue o chão sob os pés: terra e grama, cascalho na Serra, madeira nas pontes e
        // pedra na cidade e nos interiores. O ajuste iguala o volume dos pacotes ao passo da cidade.
        private string SomDoPasso(Vector3 pe, out float ajuste)
        {
            string nome = soloDoPasso.Nome(atual, pe);
            if (nome.Contains("ponte") || nome.Contains("madeira") || nome.Contains("deque"))
            {
                ajuste = 1f;
                return "passo_madeira";
            }

            if (nome.Contains("serra"))
            {
                ajuste = .55f;
                return "passo_cascalho";
            }

            if (nome.Contains("areia") || nome.Contains("terra") || nome.Contains("grama") || nome.Contains("vegetacao") || nome.Contains("rural") || nome.Contains("margem"))
            {
                ajuste = .7f;
                return "passo_terra";
            }

            ajuste = 1f;
            return "passo_pedra";
        }

        private void AtualizarConfrontoSom(bool lutando, float dt)
        {
            var s = sessaoConfronto;
            AtualizarEscutaSom(lutando && s != null && !s.Encerrado && s.Fase == MTMFaseConfronto.Escuta && MTMEntrada.Escutando(), s, dt);
            // Na contagem antes da luta ela está parada: sem galope.
            if (!lutando || s == null || s.Encerrado || contandoConfronto)
            {
                if (galopeSom.isPlaying)
                {
                    galopeSom.volume = Mathf.MoveTowards(galopeSom.volume, 0f, dt * 1.5f);
                    if (galopeSom.volume <= .001f)
                        galopeSom.Stop();
                }

                return;
            }

            bool luta = confrontoAtual.tipo == "luta";
            if (s.Estado != estadoAnteriorSom)
            {
                if (s.Estado == MTMEstadoInimigo.Preparando)
                    TocarSom(luta ? "empina" : "assobio", luta ? .55f : .4f, .03f);
                estadoAnteriorSom = s.Estado;
            }

            if (luta)
            {
                // Galope enquanto ela se move: mais alto e rápido na investida, perto do jogador.
                var lista = SonsDe("galope");
                if (lista.Length > 0 && galopeSom.clip != lista[0])
                    galopeSom.clip = lista[0];
                bool correndo = s.Estado == MTMEstadoInimigo.Rondando || s.Estado == MTMEstadoInimigo.Investindo;
                float distancia = inimigoConfronto != null ? Vector2.Distance(inimigoConfronto.transform.position, transform.position) : 6f;
                float perto = Mathf.Lerp(1f, .35f, Mathf.InverseLerp(1.5f, 9f, distancia));
                float alvo = correndo ? volumeEfeitos * perto * (s.Estado == MTMEstadoInimigo.Investindo ? .9f : .45f) : 0f;
                galopeSom.pitch = Mathf.MoveTowards(galopeSom.pitch, s.Estado == MTMEstadoInimigo.Investindo ? 1.45f : 1f, dt * 3f);
                if (alvo > 0f && !galopeSom.isPlaying && galopeSom.clip != null)
                    galopeSom.Play();
                galopeSom.volume = Mathf.MoveTowards(galopeSom.volume, alvo, dt * 3f);
            }
            else if (s.Estado == MTMEstadoInimigo.Rondando && Time.unscaledTime >= proximoAssobio)
            {
                // O Curupira assobia de vez em quando enquanto corre em volta.
                if (proximoAssobio > 0f)
                    TocarSom("assobio", .35f, .1f);
                proximoAssobio = Time.unscaledTime + Random.Range(4f, 7.5f);
            }
        }

        // Escuta do Curupira (segurar L dentro do anel de fogueiras): o assobio dele em laço, baixinho no começo
        // e mais alto conforme a escuta avança; some devagar quando o jogador solta o L.
        private void AtualizarEscutaSom(bool escutando, MTMSessaoConfronto s, float dt)
        {
            if (escutaSom == null)
                return;
            float alvo = 0f;
            if (escutando)
            {
                var lista = SonsDe("assobio");
                if (lista.Length > 0 && escutaSom.clip != lista[0])
                    escutaSom.clip = lista[0];
                float progresso = Mathf.Clamp01(s.EscutaAcumulada / Mathf.Max(.1f, confrontoAtual.escuta));
                alvo = volumeEfeitos * Mathf.Lerp(.3f, .75f, progresso);
                if (!escutaSom.isPlaying && escutaSom.clip != null)
                {
                    escutaSom.pitch = .96f;
                    escutaSom.Play();
                }
            }

            escutaSom.volume = Mathf.MoveTowards(escutaSom.volume, alvo, dt * (escutando ? 1.2f : 1.8f));
            if (!escutando && escutaSom.isPlaying && escutaSom.volume <= .001f)
                escutaSom.Stop();
        }

        private void SalvarPreferenciasSom()
        {
            if (execucaoDeTeste)
                return;
            PlayerPrefs.SetFloat(ChaveSom + "Musica", volumeMusica);
            PlayerPrefs.SetFloat(ChaveSom + "Efeitos", volumeEfeitos);
        }

        private static float ProximoVolume(float atual)
        {
            // 0 → 25 → 50 → 75 → 100 → 0
            float proximo = Mathf.Round(atual * 4f + 1f) / 4f;
            return proximo > 1.001f ? 0f : proximo;
        }

        private static string RotuloVolume(float valor)
        {
            return valor <= 0f ? "desligada" : Mathf.RoundToInt(valor * 100f) + "%";
        }
    }
}
