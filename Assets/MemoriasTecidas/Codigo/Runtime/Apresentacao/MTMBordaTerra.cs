using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // As faixas de terra (chao_areia) são retângulos repetidos por cima da pedra e da vegetação.
    // Sem isto a emenda fica reta e dura, e à noite a luz quente das fogueiras e da lanterna a realça.
    // Aqui cada faixa recebe, no shader Pintado, uma borda irregular que se desfaz no chão de baixo.
    // Lados que entram em outra faixa de terra (cruzamentos) ou chegam à beira do chão ficam inteiros.
    public static class MTMBordaTerra
    {
        private const string NomeTerra = "chao_areia";
        private static readonly int PropRetangulo = Shader.PropertyToID("_MTM_BordaTerra");
        private static readonly int PropLados = Shader.PropertyToID("_MTM_BordaLados");
        private static readonly HashSet<int> preparadas = new HashSet<int>();

        public static void Preparar(MTMRegiao regiao)
        {
            if (regiao == null || !preparadas.Add(regiao.GetInstanceID()))
                return;
            var faixas = new List<SpriteRenderer>();
            // Limite do chão da região: uma faixa que vai até a beira do mapa não se desfaz ali.
            Rect limite = new Rect();
            float maiorArea = 0f;
            foreach (var sr in regiao.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == null || sr.sprite == null)
                    continue;
                if (sr.sprite.name == NomeTerra && sr.drawMode != SpriteDrawMode.Simple)
                    faixas.Add(sr);
                else if (sr.sprite.name.StartsWith("chao_"))
                {
                    Rect c = Retangulo(sr);
                    if (c.width * c.height > maiorArea)
                    {
                        maiorArea = c.width * c.height;
                        limite = c;
                    }
                }
            }

            if (faixas.Count == 0)
                return;

            var retangulos = new Rect[faixas.Count];
            for (int i = 0; i < faixas.Count; i++)
                retangulos[i] = Retangulo(faixas[i]);

            var bloco = new MaterialPropertyBlock();
            for (int i = 0; i < faixas.Count; i++)
            {
                Rect r = retangulos[i];
                // x: esquerda, y: baixo, z: direita, w: cima. 1 = borda irregular; 0 = lado coberto por outra faixa.
                var lados = new Vector4(
                    Livre(retangulos, limite, i, new Vector2(r.xMin, r.center.y), false) ? 1f : 0f,
                    Livre(retangulos, limite, i, new Vector2(r.center.x, r.yMin), true) ? 1f : 0f,
                    Livre(retangulos, limite, i, new Vector2(r.xMax, r.center.y), false) ? 1f : 0f,
                    Livre(retangulos, limite, i, new Vector2(r.center.x, r.yMax), true) ? 1f : 0f);
                faixas[i].GetPropertyBlock(bloco);
                bloco.SetVector(PropRetangulo, new Vector4(r.xMin, r.yMin, r.xMax, r.yMax));
                bloco.SetVector(PropLados, lados);
                faixas[i].SetPropertyBlock(bloco);
                bloco.Clear();
            }
        }

        private static Rect Retangulo(SpriteRenderer sr)
        {
            Bounds b = sr.bounds;
            return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        }

        // Um lado é livre quando o trecho logo além dele não cai dentro de outra faixa de terra.
        // Confere o meio e dois pontos perto das pontas do lado.
        private static bool Livre(Rect[] retangulos, Rect limite, int proprio, Vector2 meio, bool horizontal)
        {
            Rect r = retangulos[proprio];
            Vector2 fora = horizontal
                ? new Vector2(0f, meio.y < r.center.y ? -.3f : .3f)
                : new Vector2(meio.x < r.center.x ? -.3f : .3f, 0f);
            if (limite.width > 0f && !limite.Contains(meio + fora))
                return false;
            float metade = horizontal ? r.width * .5f : r.height * .5f;
            Vector2 eixo = horizontal ? Vector2.right : Vector2.up;
            int cobertos = 0;
            for (int k = -1; k <= 1; k++)
            {
                Vector2 p = meio + fora + eixo * (metade * .8f * k);
                for (int j = 0; j < retangulos.Length; j++)
                    if (j != proprio && retangulos[j].Contains(p))
                    {
                        cobertos++;
                        break;
                    }
            }

            // Ponta que termina dentro de outra faixa (cruzamento em T ou em cruz): mantém inteira.
            return cobertos < 2;
        }
    }
}
