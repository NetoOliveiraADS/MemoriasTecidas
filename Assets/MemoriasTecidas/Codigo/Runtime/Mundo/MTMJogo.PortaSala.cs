using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // A porta da Sala das Memórias, na parede do fundo do Memorial da Carnaúba. A passagem da cena
    // (museu_para_memorias) vem para o pé da porta: entrar no anel é entrar na sala.
    public sealed partial class MTMJogo
    {
        private const float LarguraPortaSala = 4.2f;
        private static readonly Vector2 PePortaSala = new Vector2(0f, 7.45f);
        private const float AfastamentoAnelPorta = 1.1f;

        private void PrepararPortaSala()
        {
            var regiao = RegiaoTecido("museu");
            var arte = Resources.Load<Texture2D>("MemoriasTecidas/Cenario/porta_sala");
            if (regiao == null || arte == null)
                return;
            var porta = new GameObject("Porta_sala_memorias");
            porta.transform.SetParent(regiao.transform, false);
            porta.transform.localPosition = PePortaSala;
            var sr = porta.AddComponent<SpriteRenderer>();
            sr.sprite = CriarSpriteRede(arte, new Vector2(.5f, 0f), arte.width / LarguraPortaSala);
            sr.sortingOrder = Mathf.Clamp(Mathf.RoundToInt(-porta.transform.position.y * 100f), -28000, 28000);
            var ponto = System.Array.Find(regiao.pontos ?? new MTMPonto[0], p => p != null && p.dados != null && p.dados.id == "museu_para_memorias");
            if (ponto != null)
                ponto.transform.position = porta.transform.position + Vector3.down * AfastamentoAnelPorta;
        }
    }
}
