using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // A rede que o Neto teceu (missão 13, estado.rede) armada entre duas estacas em lugares fixos da cidade.
    // Antes da rede ficar pronta os lugares não aparecem. Com E ele deita: some o Neto andando, entra a rede com
    // ele deitado, que balança entre as estacas, e a câmera aproxima. Deitado, E abre a pergunta de descanso
    // (a mesma do banco); andar faz ele levantar. Vazia, a rede balança de leve com o vento.
    // Arte: Resources/MemoriasTecidas/Cenario/Rede (estaca_esquerda, estaca_direita, neto_na_rede);
    // a rede vazia é a última etapa da montagem (Interface/Rede/rede_etapa_5).
    public sealed partial class MTMJogo
    {
        private const string TipoRedeArmada = "rede_armada";
        private const string PastaArteRedeArmada = "MemoriasTecidas/Cenario/Rede/";
        // Medidas no mundo: altura das estacas e distância entre as duas laçadas da rede (de gancho a gancho).
        // Onde ficam as laçadas e os ganchos em cada imagem vem de rede_armada.json (medido na instalação da arte).
        private const float AlturaEstaca = 4f, VaoRedeArmada = 2.8f;

        private struct LugarRedeArmada
        {
            public string regiao;
            public Vector2 posicao;
            public LugarRedeArmada(string regiao, float x, float y)
            {
                this.regiao = regiao;
                posicao = new Vector2(x, y);
            }
        }

        // Os lugares fixos (posição do chão, no meio entre as estacas). Na oficina, a rede fica onde aparecia
        // a rede própria (pdf_rede_propria), que deixa de ser desenhada: é a mesma rede, agora de deitar.
        private static readonly LugarRedeArmada[] LugaresRedeArmada =
        {
            new LugarRedeArmada("oficina", 3f, -4.8f),
            new LugarRedeArmada("rio", -11f, -11f),
            new LugarRedeArmada("serra", 8.8f, -12f),
            new LugarRedeArmada("carnaubal", 10f, -8f),
        };

        private const string IdRedePropriaOficina = "pdf_rede_propria";

        private bool RedeArmadaNaOficina
        {
            get { return redesArmadas.Exists(r => r.raiz != null && r.raiz.name == "Rede_armada_oficina"); }
        }

        private sealed class RedeArmada
        {
            public GameObject raiz;
            public Transform balanco;
            public SpriteRenderer desenho;
            public MTMPonto ponto;
            public float fase;
        }

        private readonly List<RedeArmada> redesArmadas = new List<RedeArmada>();
        // Deitar na rede está fora do jogo por enquanto. Com true, as quatro redes armadas voltam.
        private static readonly bool RedeArmadaLigada = false;
        private bool redesArmadasPreparadas;
        private RedeArmada redeOcupada;
        private Sprite spriteRedeVazia, spriteNetoNaRede;
        private readonly List<Renderer> netoEscondido = new List<Renderer>();

        [System.Serializable]
        private sealed class MTMRedeArmadaArte
        {
            public MTMEstacaArte[] estacas;
            public MTMLacadasArte[] redes;
        }

        [System.Serializable]
        private sealed class MTMEstacaArte
        {
            public string nome;
            public float tronco, ganchoX, ganchoY;
        }

        [System.Serializable]
        private sealed class MTMLacadasArte
        {
            public string nome;
            public float x1, x2, y;
        }

        private static Sprite CriarSpriteRede(Texture2D t, Vector2 pivo, float ppu)
        {
            if (t == null)
                return null;
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivo, Mathf.Max(1f, ppu), 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        // A rede pendurada pelas duas laçadas: o pivô fica no meio entre elas (é em volta dele que ela balança)
        // e o tamanho faz as laçadas caírem nos ganchos.
        private static Sprite SpriteRedePendurada(Texture2D t, MTMLacadasArte l)
        {
            if (t == null)
                return null;
            if (l == null)
                l = new MTMLacadasArte { x1 = .13f, x2 = .88f, y = .97f };
            return CriarSpriteRede(t, new Vector2((l.x1 + l.x2) / 2f, l.y), (l.x2 - l.x1) * t.width / VaoRedeArmada);
        }

        private void PrepararRedesArmadas()
        {
            redesArmadasPreparadas = true;
            PrepararPortaSala();
            AfastarPlacasDoCaminho();
            if (!RedeArmadaLigada)
                return;
            MTMRedeArmadaArte medidas = null;
            var arquivo = Resources.Load<TextAsset>(PastaArteRedeArmada + "rede_armada");
            if (arquivo != null)
                medidas = JsonUtility.FromJson<MTMRedeArmadaArte>(arquivo.text);
            MTMLacadasArte Lacadas(string nome) => medidas != null && medidas.redes != null ? System.Array.Find(medidas.redes, x => x.nome == nome) : null;
            MTMEstacaArte Estaca(string nome) => medidas != null && medidas.estacas != null ? System.Array.Find(medidas.estacas, x => x.nome == nome) : null;

            spriteRedeVazia = SpriteRedePendurada(Resources.Load<Texture2D>("MemoriasTecidas/Interface/Rede/rede_etapa_5"), Lacadas("rede_etapa_5"));
            spriteNetoNaRede = SpriteRedePendurada(Resources.Load<Texture2D>(PastaArteRedeArmada + "neto_na_rede"), Lacadas("neto_na_rede")) ?? spriteRedeVazia;
            if (spriteRedeVazia == null)
                return;

            // Estacas: o pé no chão, o tronco no lugar e o gancho virado para a rede.
            var texturas = new Texture2D[2];
            var estacas = new Sprite[2];
            var ganchos = new Vector2[2];
            for (int i = 0; i < 2; i++)
            {
                string nome = i == 0 ? "estaca_esquerda" : "estaca_direita";
                var t = texturas[i] = Resources.Load<Texture2D>(PastaArteRedeArmada + nome);
                var e = Estaca(nome) ?? new MTMEstacaArte { tronco = .5f, ganchoX = i == 0 ? .85f : .15f, ganchoY = .82f };
                if (t == null)
                    continue;
                float ppu = t.height / AlturaEstaca;
                estacas[i] = CriarSpriteRede(t, new Vector2(e.tronco, .02f), ppu);
                ganchos[i] = new Vector2((e.ganchoX - e.tronco) * t.width / ppu, (e.ganchoY - .02f) * AlturaEstaca);
            }

            // Cada estaca fica a uma distância do centro que põe os dois ganchos no vão da rede.
            float afastamento = (VaoRedeArmada - ganchos[1].x + ganchos[0].x) / 2f;
            float alturaGancho = (ganchos[0].y + ganchos[1].y) / 2f;
            if (alturaGancho <= 0f)
                alturaGancho = AlturaEstaca * .8f;

            int n = 0;
            foreach (var lugar in LugaresRedeArmada)
            {
                var regiao = RegiaoTecido(lugar.regiao);
                if (regiao == null)
                    continue;
                var raiz = new GameObject("Rede_armada_" + lugar.regiao);
                raiz.transform.SetParent(regiao.transform, false);
                raiz.transform.localPosition = lugar.posicao;
                int ordem = Mathf.Clamp(Mathf.RoundToInt(-raiz.transform.position.y * 100f), -28000, 28000);

                for (int i = 0; i < 2; i++)
                {
                    float x = (i == 0 ? -1f : 1f) * afastamento;
                    var estaca = new GameObject(i == 0 ? "Estaca_esquerda" : "Estaca_direita");
                    estaca.transform.SetParent(raiz.transform, false);
                    estaca.transform.localPosition = new Vector3(x, 0f, 0f);
                    var sr = estaca.AddComponent<SpriteRenderer>();
                    sr.sprite = estacas[i];
                    sr.sortingOrder = ordem - 1;
                    var pe = raiz.AddComponent<BoxCollider2D>();
                    pe.offset = new Vector2(x, .1f);
                    pe.size = new Vector2(.35f, .3f);
                }

                var balanco = new GameObject("Balanco");
                balanco.transform.SetParent(raiz.transform, false);
                balanco.transform.localPosition = new Vector3((ganchos[0].x - afastamento + ganchos[1].x + afastamento) / 2f, alturaGancho, 0f);
                var desenho = balanco.AddComponent<SpriteRenderer>();
                desenho.sprite = spriteRedeVazia;
                desenho.sortingOrder = ordem;

                var go = new GameObject("Ponto_rede");
                go.transform.SetParent(raiz.transform, false);
                go.transform.localPosition = new Vector3(0f, .2f, 0f);
                var ponto = go.AddComponent<MTMPonto>();
                ponto.dados = new MTMPontoDados { id = "rede_armada_" + (++n), nome = "Deitar na rede", tipo = TipoRedeArmada };
                ponto.alcance = 2.2f;
                var lista = new List<MTMPonto>(regiao.pontos ?? new MTMPonto[0]) { ponto };
                regiao.pontos = lista.ToArray();

                redesArmadas.Add(new RedeArmada { raiz = raiz, balanco = balanco.transform, desenho = desenho, ponto = ponto, fase = n * 1.7f });
            }
        }

        // Todo quadro: os lugares aparecem só com a rede pronta, e cada rede balança (mais com o Neto deitado).
        private void AtualizarRedesArmadas()
        {
            if (!redesArmadasPreparadas && regioes != null && atual != null)
                PrepararRedesArmadas();
            foreach (var r in redesArmadas)
            {
                if (r.raiz == null)
                    continue;
                if (r.raiz.activeSelf != estado.rede)
                    r.raiz.SetActive(estado.rede);
                // Vista de frente, a rede balança para a frente e para trás: as laçadas ficam presas nos ganchos
                // e o corpo vem para perto (desce e estica um pouco na tela) e volta.
                bool ocupada = r == redeOcupada;
                float amplitude = ocupada ? .07f : .02f, periodo = ocupada ? 3.2f : 4.5f;
                float onda = apresentacao != null && apresentacao.reduzirMovimento ? 0f : Mathf.Sin((Time.time + r.fase) * Mathf.PI * 2f / periodo);
                r.balanco.localRotation = Quaternion.identity;
                r.balanco.localScale = new Vector3(1f - amplitude * .25f * onda, 1f + amplitude * onda, 1f);
            }
        }

        private void DeitarNaRede(MTMPonto ponto)
        {
            var rede = redesArmadas.Find(r => r.ponto == ponto);
            if (rede == null || redeOcupada != null)
                return;
            DesmontarBicicleta(false);
            redeOcupada = rede;
            rede.desenho.sprite = spriteNetoNaRede;
            // O Neto fica no chão, logo à frente da rede (onde ele vai levantar), mas sem aparecer.
            Reposicionar((Vector2)rede.raiz.transform.position + new Vector2(0f, -.6f));
            netoEscondido.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.enabled)
                {
                    r.enabled = false;
                    netoEscondido.Add(r);
                }

            quadroDaAcao = Time.frameCount;
            Avisar("Deitado na rede. E para descansar · ande para levantar.");
        }

        private void LevantarDaRede()
        {
            if (redeOcupada == null)
                return;
            redeOcupada.desenho.sprite = spriteRedeVazia;
            redeOcupada = null;
            foreach (var r in netoEscondido)
                if (r != null)
                    r.enabled = true;
            netoEscondido.Clear();
        }

        // Chamado antes do movimento: deitado, o Neto não anda; E abre o descanso e andar faz levantar.
        // Devolve true enquanto ele continua deitado (o resto do quadro do jogo fica de fora).
        private bool AtualizarDeitadoNaRede()
        {
            if (redeOcupada == null)
                return false;
            if (redeOcupada.raiz == null || !redeOcupada.raiz.activeInHierarchy || atual == null ||
                MTMVinculosRegiao.RegiaoAncestral(redeOcupada.raiz.transform) != atual)
            {
                LevantarDaRede();
                return false;
            }

            if (MTMEntrada.Movimento().sqrMagnitude > .1f)
            {
                LevantarDaRede();
                return false;
            }

            Parar();
            if (MTMEntrada.Apertou('e') && quadroDaAcao != Time.frameCount)
            {
                quadroDaAcao = Time.frameCount;
                AbrirDescanso("Uma pausa na rede");
            }

            return true;
        }
    }
}
