using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Um músico da banda municipal desenhado por uma malha que se dobra: os pés marcam o passo (a perna dobra
    // a partir do joelho) e as partes das mãos (batuta, baquetas, maceta, vara do trombone) giram ou deslizam.
    // O SpriteRenderer continua sendo a referência (ordem na tela, sombra e luz); só a malha aparece.
    [DefaultExecutionOrder(240), DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class MTMMusicoBanda : MonoBehaviour
    {
        // Uma parte que se mexe, medida em pixels da arte (origem no canto de cima, à esquerda).
        // Gira em torno do "pivo" ou desliza na "direcao". "borda" é a faixa em que o efeito some aos poucos.
        public struct Parte
        {
            public Rect area;
            public float borda;
            public bool gira;
            public Vector2 pivo, direcao;
        }

        private const int Colunas = 24, Linhas = 64;
        private const float AlturaPerna = 170f;

        public Parte[] partes = new Parte[0];
        // Quanto cada parte está mexida agora: graus (gira) ou pixels (desliza).
        public float[] valores = new float[0];
        // Pés: divisão entre as pernas (pixels) e quanto cada pé está levantado (pixels).
        public float divisaoPernas;
        public float peEsquerdo, peDireito;

        private SpriteRenderer fonte;
        private Mesh malha;
        private MeshRenderer pintura;
        private MaterialPropertyBlock bloco;
        private Vector2[] basePixel;
        private Vector3[] vertices;
        private Color[] cores;
        private Sprite construido;

        private void OnDisable()
        {
            if (fonte != null)
                fonte.forceRenderingOff = false;
            if (pintura != null)
                pintura.enabled = false;
        }

        private void Construir()
        {
            var s = fonte.sprite;
            construido = s;
            if (malha == null)
            {
                malha = new Mesh { name = "Musico_Banda" };
                malha.MarkDynamic();
                var go = new GameObject("Malha do músico") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = malha;
                pintura = go.AddComponent<MeshRenderer>();
                bloco = new MaterialPropertyBlock();
            }

            malha.Clear();
            int n = (Colunas + 1) * (Linhas + 1);
            basePixel = new Vector2[n];
            vertices = new Vector3[n];
            cores = new Color[n];
            var uvs = new Vector2[n];
            Rect r = s.textureRect;
            float w = s.rect.width, h = s.rect.height;
            for (int y = 0; y <= Linhas; y++)
                for (int x = 0; x <= Colunas; x++)
                {
                    int i = y * (Colunas + 1) + x;
                    float px = w * x / Colunas, pyCima = h * (1f - (float)y / Linhas);
                    basePixel[i] = new Vector2(px, pyCima);
                    uvs[i] = new Vector2((r.x + px) / s.texture.width, (r.y + h - pyCima) / s.texture.height);
                }

            var tri = new int[Colunas * Linhas * 6];
            int k = 0;
            for (int y = 0; y < Linhas; y++)
                for (int x = 0; x < Colunas; x++)
                {
                    int a = y * (Colunas + 1) + x, b = a + 1, c = a + Colunas + 1, d = c + 1;
                    tri[k++] = a; tri[k++] = c; tri[k++] = b;
                    tri[k++] = b; tri[k++] = c; tri[k++] = d;
                }

            Atualizar();
            malha.uv = uvs;
            malha.triangles = tri;
        }

        private static float Peso(Parte p, Vector2 px)
        {
            float b = Mathf.Max(1f, p.borda);
            float fx = Mathf.Min(Mathf.Clamp01((px.x - p.area.xMin + b) / b), Mathf.Clamp01((p.area.xMax + b - px.x) / b));
            float fy = Mathf.Min(Mathf.Clamp01((px.y - p.area.yMin + b) / b), Mathf.Clamp01((p.area.yMax + b - px.y) / b));
            return Mathf.SmoothStep(0f, 1f, fx) * Mathf.SmoothStep(0f, 1f, fy);
        }

        private void Atualizar()
        {
            var s = construido;
            float h = s.rect.height, ppu = s.pixelsPerUnit;
            Vector2 piv = s.pivot;
            for (int i = 0; i < basePixel.Length; i++)
            {
                Vector2 p = basePixel[i];
                Vector2 q = p;
                for (int j = 0; j < partes.Length && j < valores.Length; j++)
                {
                    float v = valores[j];
                    if (Mathf.Abs(v) < .0001f)
                        continue;
                    var parte = partes[j];
                    float peso = Peso(parte, p);
                    if (peso <= 0f)
                        continue;
                    if (parte.gira)
                    {
                        float ang = v * peso * Mathf.Deg2Rad, c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                        Vector2 d = q - parte.pivo;
                        q = parte.pivo + new Vector2(d.x * c - d.y * sn, d.x * sn + d.y * c);
                    }
                    else
                        q += parte.direcao * (v * peso);
                }

                // Pé levantado: a perna dobra a partir do joelho; o pé sobe inteiro.
                float subida = h - p.y;
                if (subida < AlturaPerna)
                {
                    float pe = p.x < divisaoPernas ? peEsquerdo : peDireito;
                    float lado = Mathf.Clamp01(Mathf.Abs(p.x - divisaoPernas) / 14f);
                    q.y -= pe * lado * Mathf.SmoothStep(0f, 1f, 1f - subida / AlturaPerna);
                }

                vertices[i] = new Vector3((q.x - piv.x) / ppu, (h - q.y - piv.y) / ppu, 0f);
            }

            malha.vertices = vertices;
            malha.RecalculateBounds();
        }

        private void LateUpdate()
        {
            if (fonte == null)
                fonte = GetComponent<SpriteRenderer>();
            if (fonte.sprite == null)
                return;
            if (construido != fonte.sprite)
                Construir();
            else
                Atualizar();
            fonte.forceRenderingOff = true;
            pintura.enabled = fonte.enabled;
            pintura.sharedMaterial = fonte.sharedMaterial;
            pintura.sortingLayerID = fonte.sortingLayerID;
            pintura.sortingOrder = fonte.sortingOrder;
            // Leva junto a luz que o jogo põe no desenho (cor e propriedades do material).
            fonte.GetPropertyBlock(bloco);
            bloco.SetTexture("_MainTex", fonte.sprite.texture);
            pintura.SetPropertyBlock(bloco);
            var cor = fonte.color;
            for (int i = 0; i < cores.Length; i++)
                cores[i] = cor;
            malha.colors = cores;
        }
    }
}
