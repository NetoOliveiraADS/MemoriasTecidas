using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Bicicleta: qualquer bicicleta parada pela cidade (prefab "bicicleta": raiz com colisor e o filho "Desenho")
    // vira um ponto "Andar de bicicleta". Com E o Neto sobe; a bicicleta parada some e ele pedala com as poses
    // da folha NetoBicicleta (8 direções x 4 pedaladas, mesma ordem da caminhada). E de novo, longe de outro
    // ponto, e ele desce: a bicicleta fica estacionada onde ele parou, na região em que ele está.
    // Ele desce sozinho ao entrar num interior (a bicicleta fica do lado de fora), numa luta ou encanto e na
    // procissão. Numa conversa ele desce, a bicicleta espera ao lado, e ele volta a pedalar quando a conversa acaba.
    public sealed partial class MTMJogo
    {
        private const string PosesBicicleta = "MemoriasTecidas/HD2D/PersonagensRevisados/neto_bicicleta";
        private const string TipoBicicleta = "bicicleta";
        // Tamanho das bicicletas do cenário. E o tamanho do Neto montado em relação à folha dele.
        private const float EscalaBicicleta = .68f;
        private const float EscalaNetoMontado = 1.1f;

        [Tooltip("Velocidade de bicicleta, em vezes a do andar (correr é multiplicadorCorrida).")]
        public float multiplicadorBicicleta = 2.3f;

        private bool bicicletasPreparadas, posesBicicletaTentadas, bicicletaPausada;
        private Sprite[] quadrosBicicleta;
        // A bicicleta do cenário em que o Neto está montado (desligada enquanto ele pedala).
        private GameObject bicicletaMontada;
        // Na conversa: a bicicleta encostada ao lado do Neto.
        private GameObject bicicletaAoLado;
        private readonly Dictionary<MTMPonto, GameObject> bicicletasPorPonto = new Dictionary<MTMPonto, GameObject>();

        public bool DeBicicleta
        {
            get { return bicicletaMontada != null; }
        }

        // Pedalando de verdade (não parado numa conversa).
        private bool PedalandoBicicleta
        {
            get { return DeBicicleta && !bicicletaPausada; }
        }

        // Limite de rapidez que a animação do Neto aceita (andar, correr ou pedalar).
        public float LimiteRapidezNeto
        {
            get { return velocidade * Mathf.Max(1.8f, Mathf.Max(multiplicadorCorrida, multiplicadorBicicleta) + .25f); }
        }

        private bool PodeAndarDeBicicleta
        {
            get { return atual != null && atual.dados != null && !atual.dados.interior && !EmConfronto && etapaEscolta == null; }
        }

        private void PrepararBicicletas()
        {
            bicicletasPreparadas = true;
            if (regioes == null)
                return;
            int n = 0;
            foreach (var regiao in regioes)
            {
                if (regiao == null)
                    continue;
                var lista = new List<MTMPonto>(regiao.pontos ?? new MTMPonto[0]);
                foreach (var sr in regiao.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.name != "Desenho" || sr.sprite == null || sr.sprite.name != "bicicleta" || sr.transform.parent == null)
                        continue;
                    var raiz = sr.transform.parent.gameObject;
                    if (raiz.GetComponentInChildren<MTMPonto>(true) != null)
                        continue;
                    raiz.transform.localScale *= EscalaBicicleta;
                    var go = new GameObject("Ponto_bicicleta");
                    go.transform.SetParent(raiz.transform, false);
                    var p = go.AddComponent<MTMPonto>();
                    p.dados = new MTMPontoDados { id = "bicicleta_" + (++n), nome = "Andar de bicicleta", tipo = TipoBicicleta };
                    p.alcance = 1.6f;
                    lista.Add(p);
                    bicicletasPorPonto[p] = raiz;
                }

                regiao.pontos = lista.ToArray();
            }
        }

        private void CarregarPosesBicicleta()
        {
            posesBicicletaTentadas = true;
            var andar = PosesBaseNeto();
            if (andar == null)
                return;
            try
            {
                var arquivo = Resources.Load<TextAsset>(PosesBicicleta);
                if (arquivo == null)
                    return;
                var dados = JsonUtility.FromJson<MTMNetoArmadoDados>(arquivo.text);
                if (dados == null || dados.quadros == null || dados.quadros.Length != andar.Length)
                    throw new System.InvalidOperationException("a folha precisa das mesmas " + andar.Length + " poses da caminhada.");
                var textura = Resources.Load<Texture2D>(dados.textura);
                if (textura == null)
                    throw new System.InvalidOperationException("imagem ausente em Resources: " + dados.textura);
                quadrosBicicleta = new Sprite[andar.Length];
                for (int i = 0; i < andar.Length; i++)
                {
                    // ppu 0 = o da pose de caminhada: a folha já vem na escala do Neto andando.
                    var q = dados.quadros[i];
                    float ppu = q.ppu > 0f ? q.ppu : andar[i] != null ? andar[i].pixelsPerUnit : 100f;
                    quadrosBicicleta[i] = Sprite.Create(textura, new Rect(q.x, q.y, q.largura, q.altura), new Vector2(q.pivotX, q.pivotY), Mathf.Max(1f, ppu / EscalaNetoMontado), 0, SpriteMeshType.FullRect);
                    quadrosBicicleta[i].name = q.id;
                    quadrosBicicleta[i].hideFlags = HideFlags.DontSave;
                }
            }
            catch (System.Exception erro)
            {
                quadrosBicicleta = null;
                Debug.LogWarning("Poses de bicicleta (" + PosesBicicleta + "): " + erro.Message, this);
            }
        }

        // As poses de caminhada sem lanterna (a lanterna pode estar trocando as de "quadros").
        private Sprite[] PosesBaseNeto()
        {
            if (atorNeto == null)
                foreach (var ator in GetComponentsInChildren<MTMAtorV22>(true))
                    if (ator.tipo == MTMAtorV22.Tipo.Jogador)
                    {
                        atorNeto = ator;
                        break;
                    }

            if (atorNeto == null)
                return null;
            return quadrosBaseAndar ?? atorNeto.quadros;
        }

        // Teste automático: sobe na bicicleta parada mais próxima do lugar atual.
        private void MontarBicicletaMaisProxima()
        {
            AtualizarBicicleta();
            MTMPonto maisPerto = null;
            foreach (var p in atual.pontos)
                if (p != null && p.dados != null && p.dados.tipo == TipoBicicleta && p.gameObject.activeInHierarchy &&
                    (maisPerto == null || Vector2.Distance(corpo.position, p.transform.position) < Vector2.Distance(corpo.position, maisPerto.transform.position)))
                    maisPerto = p;
            if (maisPerto != null)
                MontarBicicleta(maisPerto);
        }

        private void MontarBicicleta(MTMPonto ponto)
        {
            GameObject bicicleta;
            if (DeBicicleta || !bicicletasPorPonto.TryGetValue(ponto, out bicicleta) || bicicleta == null)
                return;
            if (!PodeAndarDeBicicleta)
            {
                Avisar("Aqui não dá para andar de bicicleta.");
                return;
            }

            if (!posesBicicletaTentadas)
                CarregarPosesBicicleta();
            if (quadrosBicicleta == null)
            {
                Avisar("A arte do Neto de bicicleta não foi encontrada.");
                return;
            }

            bicicletaMontada = bicicleta;
            bicicletaPausada = false;
            bicicleta.SetActive(false);
            Reposicionar(bicicleta.transform.position);
            AplicarPosesBicicleta(true);
            TocarSom("bicicleta_campainha", .35f, .03f);
            Avisar("De bicicleta! Aperte E longe de outras pessoas e objetos para descer.");
        }

        // Desce e deixa a bicicleta onde o Neto está, na região atual. "avisar": só quando o jogador pediu.
        private void DesmontarBicicleta(bool avisar)
        {
            var bicicleta = bicicletaMontada;
            if (bicicleta == null)
                return;
            bicicletaMontada = null;
            bicicletaPausada = false;
            EsconderBicicletaAoLado();
            AplicarPosesBicicleta(false);
            Vector2 aqui = corpo != null ? corpo.position : (Vector2)transform.position;

            // Estaciona na região em que o Neto está agora (ele pode ter pedalado para outro lugar).
            MTMPonto ponto = null;
            foreach (var par in bicicletasPorPonto)
                if (par.Value == bicicleta)
                    ponto = par.Key;
            if (atual != null && bicicleta.transform.parent != atual.transform && ponto != null)
            {
                foreach (var r in regioes)
                    if (r != null && r.pontos != null && System.Array.IndexOf(r.pontos, ponto) >= 0)
                        r.pontos = System.Array.FindAll(r.pontos, x => x != ponto);
                bicicleta.transform.SetParent(atual.transform, true);
                var lista = new List<MTMPonto>(atual.pontos ?? new MTMPonto[0]) { ponto };
                atual.pontos = lista.ToArray();
            }

            bicicleta.transform.position = new Vector3(aqui.x, aqui.y, bicicleta.transform.position.z);
            bicicleta.SetActive(true);
            // O Neto sai de cima da bicicleta para um lado livre (o colisor dela fica onde ele estava).
            Vector2[] lados = { Vector2.down, Vector2.left, Vector2.right, Vector2.up };
            foreach (var lado in lados)
            {
                Vector2 destino = aqui + lado * .95f;
                if (Physics2D.OverlapCircle(destino, .25f) == null)
                {
                    Reposicionar(destino);
                    break;
                }
            }

            quadroDaAcao = Time.frameCount;
            if (avisar)
                TocarSom("ui_clique", .7f, .05f);
        }

        private void AplicarPosesBicicleta(bool usar)
        {
            if (atorNeto != null)
                atorNeto.quadrosVeiculo = usar ? quadrosBicicleta : null;
        }

        // Chamado em todo quadro, antes das conversas: desce sozinho onde não pode e encosta a bicicleta na conversa.
        private void AtualizarBicicleta()
        {
            if (!bicicletasPreparadas && regioes != null && atual != null)
            {
                PrepararBicicletas();
                PrepararBancos();
            }
            if (!DeBicicleta)
                return;

            if (!PodeAndarDeBicicleta)
            {
                DesmontarBicicleta(false);
                if (etapaEscolta != null)
                    Avisar("Você desceu da bicicleta para acompanhar a procissão a pé.");
                return;
            }

            bool conversa = falas != null;
            if (conversa != bicicletaPausada)
            {
                bicicletaPausada = conversa;
                AplicarPosesBicicleta(!conversa);
                if (conversa)
                    MostrarBicicletaAoLado();
                else
                    EsconderBicicletaAoLado();
            }
        }

        private void MostrarBicicletaAoLado()
        {
            EsconderBicicletaAoLado();
            if (bicicletaMontada == null)
                return;
            // Uma cópia só do desenho e da sombra, ao lado do Neto, sem colisor nem ponto.
            bicicletaAoLado = Instantiate(bicicletaMontada, transform.position + new Vector3(1.05f, .05f, 0f), bicicletaMontada.transform.rotation, atual != null ? atual.transform : null);
            bicicletaAoLado.name = "Bicicleta_ao_lado";
            foreach (var c in bicicletaAoLado.GetComponentsInChildren<Collider2D>(true))
                c.enabled = false;
            foreach (var p in bicicletaAoLado.GetComponentsInChildren<MTMPonto>(true))
                Destroy(p.gameObject);
            bicicletaAoLado.SetActive(true);
        }

        private void EsconderBicicletaAoLado()
        {
            if (bicicletaAoLado != null)
                Destroy(bicicletaAoLado);
            bicicletaAoLado = null;
        }
    }
}
