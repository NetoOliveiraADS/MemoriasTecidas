using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Enfeites da festa na praça: cordões de bandeirinhas amarrados nos postes amarelos,
    // atravessando a praça de um lado ao outro, retos e cruzando em X, com lanternas de papel penduradas.
    public sealed partial class MTMJogo
    {
        // Postes amarelos da praça (Dados/Locais/locais.json): um de cada lado, nestas alturas do mapa.
        private static readonly float[] LinhasPostesFesta = { -17f, -5f, 10.14f };
        // A corda amarra no mastro, no centro da arte do poste, logo abaixo dos braços das luminárias.
        private const float LadoPosteFesta = 11.2f;
        private const float AlturaNoPosteFesta = 4.5f;
        // Caimento no meio de um cordão de 22 unidades; os mais compridos caem um pouco mais.
        private const float QuedaCordaoFesta = 1.1f;
        // Altura do recorte do cordão no mundo e onde fica o meio da corda nele (fração a partir do topo).
        private const float AlturaFaixaFesta = .7f;
        private const float MeioCordaFesta = 24f / 165f;
        // Cada cordão é cortado em pedaços para a ordem de desenho acompanhar a diagonal.
        private const float PedacoCordaoFesta = 2f;
        private static readonly float[] LanternasNoReto = { .2f, .4f, .6f, .8f };
        // Nas diagonais, longe do meio, onde os dois cordões do X se cruzam.
        private static readonly float[] LanternasNaDiagonal = { .28f, .72f };
        private static readonly string[] CoresLanterna = { "amarela", "vermelha", "verde" };

        private struct CordaoFesta
        {
            public Vector2 a, b;
            public float chaoA, chaoB, queda;

            public Vector2 Ponto(float t)
            {
                return Vector2.Lerp(a, b, t) + Vector2.down * (queda * 4f * t * (1f - t));
            }

            public float Chao(float t)
            {
                return Mathf.Lerp(chaoA, chaoB, t);
            }
        }

        private void CriarEnfeitesFesta(Transform pai)
        {
            var faixa = Resources.Load<Texture2D>(PastaArteRoteiro + "festa_cordao_bandeirinhas");
            if (faixa == null)
                return;
            faixa.wrapModeU = TextureWrapMode.Repeat;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;
            var material = new Material(shader) { mainTexture = faixa, name = "Cordao da festa" };
            recursosRoteiro.Add(material);
            var lanternas = new Sprite[CoresLanterna.Length];
            for (int i = 0; i < lanternas.Length; i++)
                lanternas[i] = Resources.Load<Sprite>(PastaArteRoteiro + "festa_lanterna_" + CoresLanterna[i]);

            int cor = 0;
            for (int i = 0; i < LinhasPostesFesta.Length; i++)
            {
                float y = LinhasPostesFesta[i];
                cor = CriarCordaoComLanternas(pai, Cordao(y, y), LanternasNoReto, material, faixa, lanternas, cor);
                if (i + 1 >= LinhasPostesFesta.Length)
                    continue;
                // Entre duas fileiras de postes, dois cordões em X.
                float y2 = LinhasPostesFesta[i + 1];
                cor = CriarCordaoComLanternas(pai, Cordao(y, y2), LanternasNaDiagonal, material, faixa, lanternas, cor);
                cor = CriarCordaoComLanternas(pai, Cordao(y2, y), LanternasNaDiagonal, material, faixa, lanternas, cor);
            }
        }

        // Do poste da esquerda na altura "yEsquerda" ao poste da direita na altura "yDireita".
        private static CordaoFesta Cordao(float yEsquerda, float yDireita)
        {
            var c = new CordaoFesta
            {
                a = new Vector2(-LadoPosteFesta, yEsquerda + AlturaNoPosteFesta),
                b = new Vector2(LadoPosteFesta, yDireita + AlturaNoPosteFesta),
                chaoA = yEsquerda,
                chaoB = yDireita
            };
            c.queda = QuedaCordaoFesta * Vector2.Distance(c.a, c.b) / (2f * LadoPosteFesta);
            return c;
        }

        // Quem passa atrás do cordão (mais ao norte que o chão embaixo dele) fica por baixo.
        private static int OrdemFesta(Transform pai, float chao)
        {
            return Mathf.Clamp(Mathf.RoundToInt(-(pai.position.y + chao) * 100f), -28000, 28000);
        }

        private int CriarCordaoComLanternas(Transform pai, CordaoFesta c, float[] posicoes, Material material, Texture2D faixa, Sprite[] lanternas, int cor)
        {
            // O cordão que passaria na frente da banda municipal não é pendurado (nem as lanternas dele).
            if (CordaoCruzaBanda(pai, c))
                return cor + posicoes.Length;
            CriarCordaoFesta(pai, c, material, faixa);
            foreach (float t in posicoes)
            {
                var arte = lanternas[cor++ % lanternas.Length];
                if (arte == null)
                    continue;
                var go = new GameObject("Lanterna da festa");
                go.transform.SetParent(pai, false);
                go.transform.localPosition = c.Ponto(t);
                go.transform.localScale = Vector3.one * .82f;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = arte;
                sr.sortingOrder = OrdemFesta(pai, c.Chao(t)) + 1;
            }
            return cor;
        }

        // Faixas de malha que seguem a curva da corda: as colunas ficam em pé,
        // então as bandeirinhas continuam penduradas retas mesmo onde a corda sobe.
        private void CriarCordaoFesta(Transform pai, CordaoFesta c, Material material, Texture2D faixa)
        {
            float largura = Mathf.Abs(c.b.x - c.a.x);
            float larguraRecorte = AlturaFaixaFesta * faixa.width / faixa.height;
            int pedacos = Mathf.Max(1, Mathf.CeilToInt(largura / PedacoCordaoFesta));
            const int colunas = 8;
            for (int p = 0; p < pedacos; p++)
            {
                var vertices = new Vector3[(colunas + 1) * 2];
                var uvs = new Vector2[vertices.Length];
                var triangulos = new int[colunas * 6];
                for (int i = 0; i <= colunas; i++)
                {
                    float t = (p + i / (float)colunas) / pedacos;
                    Vector2 topo = c.Ponto(t) + Vector2.up * (AlturaFaixaFesta * MeioCordaFesta);
                    vertices[i * 2] = topo;
                    vertices[i * 2 + 1] = topo + Vector2.down * AlturaFaixaFesta;
                    float u = t * largura / larguraRecorte;
                    uvs[i * 2] = new Vector2(u, 1f);
                    uvs[i * 2 + 1] = new Vector2(u, 0f);
                    if (i == colunas)
                        break;
                    int v = i * 2, k = i * 6;
                    triangulos[k] = v;
                    triangulos[k + 1] = v + 2;
                    triangulos[k + 2] = v + 1;
                    triangulos[k + 3] = v + 1;
                    triangulos[k + 4] = v + 2;
                    triangulos[k + 5] = v + 3;
                }

                var malha = new Mesh { name = "Cordao da festa", vertices = vertices, uv = uvs, triangles = triangulos };
                malha.RecalculateBounds();
                recursosRoteiro.Add(malha);
                var go = new GameObject("Cordao de bandeirinhas");
                go.transform.SetParent(pai, false);
                go.AddComponent<MeshFilter>().sharedMesh = malha;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.sortingOrder = OrdemFesta(pai, c.Chao((p + .5f) / pedacos));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }
    }
}
