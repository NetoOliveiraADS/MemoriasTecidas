using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Cortejo da procissão: a cruz vai na frente (no ponto que a escolta move) e o estandarte, o andor de
    // Sant'Ana e os fiéis com velas seguem o rastro dela, fazendo as mesmas curvas em volta da Matriz.
    // Cada figura tem três desenhos (frente, lado e costas) e escolhe o certo pela direção em que anda.
    public sealed class MTMCortejoProcissao : MonoBehaviour
    {
        private const string Pasta = "MemoriasTecidas/Procissao/";

        private sealed class Figura
        {
            public readonly string arte;
            public readonly float altura, atras, lateral, balanco, passo;

            public Figura(string arte, float altura, float atras, float lateral, float balanco, float passo)
            {
                this.arte = arte;
                this.altura = altura;
                this.atras = atras;
                this.lateral = lateral;
                this.balanco = balanco;
                this.passo = passo;
            }
        }

        // Altura do desenho no mundo (pessoas com cerca de 1,6 a 1,8), distância atrás da cruz,
        // deslocamento para o lado, força do balanço e quanto anda por passo (a abertura dos pés no desenho de lado).
        private static readonly Figura[] Figuras =
        {
            new Figura("cruz", 2.05f, 0f, 0f, 1f, .64f),
            new Figura("estandarte", 2.35f, 1.35f, 0f, 1f, .66f),
            new Figura("andor", 2.95f, 3.95f, 0f, .45f, .73f),
            new Figura("vela_mulher", 1.62f, 6.35f, -.5f, 1f, .74f),
            new Figura("vela_senhor", 1.78f, 6.55f, .5f, 1f, .71f),
        };

        private sealed class Membro
        {
            public Figura figura;
            public Transform raiz, corpo;
            public SpriteRenderer desenho;
            public Sprite frente, lado, costas;
            // Folhas de passos de cada vista (oito passos e um parado); null = só o desenho único.
            public Sprite[] passosFrente, passosLado, passosCostas;
            public bool deLado;
            public Vector2 direcao;
        }

        private readonly List<Membro> membros = new List<Membro>();
        private readonly List<Vector2> trilha = new List<Vector2>();
        private Vector2 ultimaLider;
        private const int Passos = 8;
        private float percorrido, fase, ritmo;

        // Monta o cortejo como filho do ponto da escolta. Devolve null se a arte não estiver no projeto.
        public static MTMCortejoProcissao Montar(Transform lider, Material materialDesenho, SpriteRenderer modeloSombra, Vector2 direcaoInicial)
        {
            if (Resources.Load<Texture2D>(Pasta + "cruz_frente") == null)
                return null;
            var cortejo = lider.gameObject.AddComponent<MTMCortejoProcissao>();
            foreach (var f in Figuras)
                cortejo.CriarMembro(f, materialDesenho, modeloSombra);
            cortejo.Reiniciar(direcaoInicial);
            return cortejo;
        }

        private void CriarMembro(Figura f, Material materialDesenho, SpriteRenderer modeloSombra)
        {
            var m = new Membro { figura = f, frente = Carregar(f, "frente"), lado = Carregar(f, "lado"), costas = Carregar(f, "costas") };
            m.passosFrente = CarregarPassos(f, "frente");
            m.passosLado = CarregarPassos(f, "lado");
            m.passosCostas = CarregarPassos(f, "costas");
            // Criado inativo para o MTMVisualV2 guardar a escala e a rotação certas no Awake.
            var raiz = new GameObject("Procissão · " + f.arte);
            raiz.SetActive(false);
            raiz.transform.SetParent(transform, false);
            var corpo = new GameObject("Corpo").transform;
            corpo.SetParent(raiz.transform, false);
            var desenho = new GameObject("Desenho");
            desenho.transform.SetParent(corpo, false);
            m.desenho = desenho.AddComponent<SpriteRenderer>();
            m.desenho.sprite = m.frente;
            m.desenho.spriteSortPoint = SpriteSortPoint.Pivot;
            if (materialDesenho != null)
                m.desenho.sharedMaterial = materialDesenho;
            desenho.AddComponent<MTMOrdemY>();
            var visual = raiz.AddComponent<MTMVisualV2>();
            visual.desenho = m.desenho;
            if (modeloSombra != null)
            {
                var sombra = new GameObject("Sombra");
                sombra.transform.SetParent(raiz.transform, false);
                var sr = sombra.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = modeloSombra.sharedMaterial;
                sr.sortingLayerID = modeloSombra.sortingLayerID;
                visual.sombra = sr;
            }

            m.raiz = raiz.transform;
            m.corpo = corpo;
            raiz.SetActive(true);
            membros.Add(m);
        }

        private static Sprite Carregar(Figura f, string vista)
        {
            var tex = Resources.Load<Texture2D>(Pasta + f.arte + "_" + vista);
            if (tex == null)
                return null;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .01f), tex.height / f.altura, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        // Folha 3 x 3 (oito passos e o parado). Cada quadro é o desenho da vista com uma folga em cima para o corpo
        // subir; a escala vem da altura do desenho, para os pés ficarem no mesmo lugar.
        private static Sprite[] CarregarPassos(Figura f, string vista)
        {
            var folha = Resources.Load<Texture2D>(Pasta + f.arte + "_" + vista + "_passos");
            var original = Resources.Load<Texture2D>(Pasta + f.arte + "_" + vista);
            if (folha == null || original == null)
                return null;
            int w = folha.width / 3, h = folha.height / 3;
            var quadros = new Sprite[Passos + 1];
            for (int i = 0; i < quadros.Length; i++)
            {
                var r = new Rect(i % 3 * w, folha.height - (i / 3 + 1) * h, w, h);
                quadros[i] = Sprite.Create(folha, r, new Vector2(.5f, .01f * original.height / h), original.height / f.altura, 0, SpriteMeshType.FullRect);
                quadros[i].hideFlags = HideFlags.DontSave;
            }

            return quadros;
        }

        // De lado a folha é um passo (os dois pés são iguais e trocam de lugar); de frente e de costas, dois passos.
        private Sprite QuadroDoPasso(Membro m, Sprite[] passos, bool deLado)
        {
            if (ritmo <= .05f)
                return passos[Passos];
            float ciclo = (percorrido + m.figura.atras * .37f + m.figura.lateral * .5f) / m.figura.passo;
            if (!deLado)
                ciclo *= .5f;
            return passos[Mathf.Min(Passos - 1, Mathf.FloorToInt(Mathf.Repeat(ciclo, 1f) * Passos))];
        }

        // Começa uma fila reta atrás da cruz, olhando para a direção inicial do percurso.
        public void Reiniciar(Vector2 direcaoInicial)
        {
            Vector2 d = direcaoInicial.sqrMagnitude > .0001f ? direcaoInicial.normalized : Vector2.left;
            Vector2 lider = transform.position;
            trilha.Clear();
            trilha.Add(lider - d * 20f);
            trilha.Add(lider);
            ultimaLider = lider;
            foreach (var m in membros)
                m.direcao = d;
            Posicionar(0f);
        }

        // Distância do jogador até a pessoa mais próxima do cortejo (para a escolta esperar por ele).
        public float DistanciaAte(Vector2 ponto)
        {
            float menor = Vector2.Distance(ponto, transform.position);
            foreach (var m in membros)
                menor = Mathf.Min(menor, Vector2.Distance(ponto, m.raiz.position));
            return menor;
        }

        private void LateUpdate()
        {
            Vector2 lider = transform.position;
            float andou = Vector2.Distance(lider, ultimaLider);
            if (andou > 3f)
            {
                // A escolta recolocou o grupo no início: refaz a fila.
                Reiniciar(membros.Count > 0 ? membros[0].direcao : Vector2.left);
                return;
            }

            if (Vector2.Distance(lider, trilha[trilha.Count - 1]) > .05f)
                trilha.Add(lider);
            ultimaLider = lider;
            AparaTrilha();
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            ritmo = Mathf.MoveTowards(ritmo, andou / dt > .05f ? 1f : 0f, dt * 3f);
            fase += andou * 4.2f;
            percorrido += andou;
            Posicionar(ritmo);
        }

        private void Posicionar(float movimento)
        {
            bool calmo = MTMConfiguracaoVisual.Atual != null && MTMConfiguracaoVisual.Atual.reduzirMovimento;
            foreach (var m in membros)
            {
                Vector2 aqui = PontoAtras(m.figura.atras);
                Vector2 frente = PontoAtras(m.figura.atras - .35f) - PontoAtras(m.figura.atras + .35f);
                if (frente.sqrMagnitude > .0004f)
                    m.direcao = frente.normalized;
                Vector2 lado = new Vector2(-m.direcao.y, m.direcao.x);
                m.raiz.position = (Vector3)(aqui + lado * m.figura.lateral) + Vector3.forward * transform.position.z;
                var passos = EscolherVista(m);
                if (passos != null)
                {
                    // Os passos já trazem o sobe e desce do corpo; os pés ficam firmes no chão.
                    m.corpo.localPosition = Vector3.zero;
                    m.corpo.localRotation = Quaternion.identity;
                    continue;
                }

                float passo = Mathf.Sin(fase + m.figura.atras * 1.7f);
                float forca = calmo ? 0f : movimento * m.figura.balanco;
                m.corpo.localPosition = new Vector3(0, Mathf.Abs(passo) * .04f * forca, 0);
                m.corpo.localRotation = Quaternion.Euler(0, 0, passo * 1.3f * forca);
            }
        }

        // Devolve a folha de passos usada (null = desenho único, que balança).
        private Sprite[] EscolherVista(Membro m)
        {
            Vector2 d = m.direcao;
            bool deLado = m.deLado;
            // Uma pequena folga evita trocar de vista toda hora nas diagonais.
            bool horizontal = deLado ? Mathf.Abs(d.x) * 1.25f >= Mathf.Abs(d.y) : Mathf.Abs(d.x) >= Mathf.Abs(d.y) * 1.25f;
            if (horizontal && m.lado != null)
            {
                m.deLado = true;
                m.desenho.sprite = m.passosLado != null ? QuadroDoPasso(m, m.passosLado, true) : m.lado;
                m.desenho.flipX = d.x < 0f;
                return m.passosLado;
            }

            m.deLado = false;
            bool deCostas = d.y > 0f && m.costas != null;
            var passos = deCostas ? m.passosCostas : m.passosFrente;
            m.desenho.sprite = passos != null ? QuadroDoPasso(m, passos, false) : deCostas ? m.costas : m.frente;
            m.desenho.flipX = false;
            return passos;
        }

        // Ponto do rastro a uma distância (ao longo do caminho) atrás da cruz.
        private Vector2 PontoAtras(float distancia)
        {
            if (distancia <= 0f)
                return trilha[trilha.Count - 1];
            float falta = distancia;
            for (int i = trilha.Count - 1; i > 0; i--)
            {
                Vector2 a = trilha[i], b = trilha[i - 1];
                float seg = Vector2.Distance(a, b);
                if (seg >= falta)
                    return Vector2.Lerp(a, b, falta / Mathf.Max(seg, .0001f));
                falta -= seg;
            }

            Vector2 ultimo = trilha[0];
            Vector2 dir = trilha.Count > 1 ? (trilha[0] - trilha[1]).normalized : Vector2.right;
            return ultimo + dir * falta;
        }

        private void AparaTrilha()
        {
            // Guarda só o necessário para a última figura, com folga.
            float total = 0f;
            for (int i = trilha.Count - 1; i > 0; i--)
            {
                total += Vector2.Distance(trilha[i], trilha[i - 1]);
                if (total > 14f && i > 1)
                {
                    trilha.RemoveRange(0, i - 1);
                    return;
                }
            }
        }
    }
}
