using System;
using System.Collections.Generic;

namespace MemoriasTecidas.MundoV2
{
    // Tocar com a Banda Municipal: o Neto toca o trompete. As notas da melodia do dobrado
    // (Resources/MemoriasTecidas/banda_dobrado.json) caem nas trilhas dos três pistões (do som mais grave ao
    // mais agudo) e o jogador aperta o pistão certo quando a nota passa pela linha. As notas foram tiradas da
    // própria gravação (musica_banda): o tempo "t" é o segundo da música.
    // Estas são só as regras, sem tela nem som: a tela está em MTMJogo.BandaUI.cs.
    [Serializable]
    public sealed class MTMNotaBanda
    {
        public float t;
        public int trilha;
        // Colcheia entre duas batidas (fica de fora no modo fácil).
        public bool meio;
        // Número da batida na música; no modo fácil sai uma batida fraca a cada quatro.
        public int batida;
    }

    [Serializable]
    public sealed class MTMBandaDados
    {
        public string musica, instrumento;
        public int trilhas = 3;
        public float fim;
        public MTMNotaBanda[] notas;
    }

    public enum MTMJulgamentoBanda
    {
        Nenhum,
        Perfeito,
        Bom,
        Errou
    }

    public sealed class MTMSessaoBanda
    {
        // Folgas em segundos, para mais e para menos.
        public const float JanelaPerfeito = .075f, JanelaBom = .15f, JanelaPerdida = .19f;
        public const int PontosPerfeito = 100, PontosBom = 50;

        private readonly List<MTMNotaBanda> notas = new List<MTMNotaBanda>();
        private readonly MTMJulgamentoBanda[] resultado;
        private int primeiraPendente;

        public MTMSessaoBanda(MTMBandaDados dados, bool facil)
        {
            Validar(dados);
            Facil = facil;
            Fim = dados.fim;
            Trilhas = dados.trilhas;
            foreach (var n in dados.notas)
                if (!facil || !n.meio && n.batida % 4 != 3)
                    notas.Add(n);
            notas.Sort((a, b) => a.t.CompareTo(b.t));
            resultado = new MTMJulgamentoBanda[notas.Count];
        }

        public bool Facil { get; private set; }
        public int Trilhas { get; private set; }
        public float Fim { get; private set; }
        public int Total { get { return notas.Count; } }
        public int Pontos { get; private set; }
        public int Sequencia { get; private set; }
        public int MaiorSequencia { get; private set; }
        public int Perfeitos { get; private set; }
        public int Bons { get; private set; }
        public int Erros { get; private set; }
        public IList<MTMNotaBanda> Notas { get { return notas; } }

        // A cada 10 acertos seguidos o multiplicador sobe, até x4.
        public int Multiplicador { get { return 1 + Math.Min(3, Sequencia / 10); } }

        public int Julgadas { get { return Perfeitos + Bons + Erros; } }

        // De 0 a 1: perfeito vale inteiro, bom vale metade.
        public float Precisao
        {
            get { return Total == 0 ? 0f : (Perfeitos + Bons * .5f) / Total; }
        }

        public int Estrelas
        {
            get { return Precisao >= .9f ? 3 : Precisao >= .75f ? 2 : Precisao >= .55f ? 1 : 0; }
        }

        public bool Terminou(float tempo)
        {
            return tempo > Fim + JanelaPerdida || Julgadas >= Total && tempo > (Total > 0 ? notas[Total - 1].t : 0f) + .5f;
        }

        public MTMJulgamentoBanda Resultado(int indice)
        {
            return resultado[indice];
        }

        // Aperto numa trilha no segundo "tempo" da música. Vale a nota pendente mais próxima dessa trilha dentro da
        // folga; aperto sem nota perto não tira pontos nem quebra a sequência.
        public MTMJulgamentoBanda Tocar(int trilha, float tempo, out int indice)
        {
            indice = -1;
            float melhor = JanelaBom;
            for (int i = primeiraPendente; i < notas.Count; i++)
            {
                float d = notas[i].t - tempo;
                if (d > JanelaBom)
                    break;
                if (resultado[i] != MTMJulgamentoBanda.Nenhum || notas[i].trilha != trilha)
                    continue;
                if (Math.Abs(d) <= melhor)
                {
                    melhor = Math.Abs(d);
                    indice = i;
                }
            }

            if (indice < 0)
                return MTMJulgamentoBanda.Nenhum;
            var j = melhor <= JanelaPerfeito ? MTMJulgamentoBanda.Perfeito : MTMJulgamentoBanda.Bom;
            resultado[indice] = j;
            Sequencia++;
            MaiorSequencia = Math.Max(MaiorSequencia, Sequencia);
            Pontos += (j == MTMJulgamentoBanda.Perfeito ? PontosPerfeito : PontosBom) * Multiplicador;
            if (j == MTMJulgamentoBanda.Perfeito)
                Perfeitos++;
            else
                Bons++;
            AvancarPendente();
            return j;
        }

        // Notas que passaram da linha sem aperto viram erro. Devolve quantas foram perdidas agora.
        public int Atualizar(float tempo)
        {
            int perdidas = 0;
            for (int i = primeiraPendente; i < notas.Count && notas[i].t < tempo - JanelaPerdida; i++)
            {
                if (resultado[i] != MTMJulgamentoBanda.Nenhum)
                    continue;
                resultado[i] = MTMJulgamentoBanda.Errou;
                Erros++;
                Sequencia = 0;
                perdidas++;
            }

            AvancarPendente();
            return perdidas;
        }

        private void AvancarPendente()
        {
            while (primeiraPendente < notas.Count && resultado[primeiraPendente] != MTMJulgamentoBanda.Nenhum)
                primeiraPendente++;
        }

        public static void Validar(MTMBandaDados dados)
        {
            if (dados == null || dados.notas == null || dados.notas.Length == 0)
                throw new InvalidOperationException("A banda não tem notas.");
            if (dados.trilhas < 1 || dados.trilhas > 4)
                throw new InvalidOperationException("A banda precisa de 1 a 4 trilhas.");
            if (dados.fim <= 0f)
                throw new InvalidOperationException("A banda não tem a duração (fim).");
            foreach (var n in dados.notas)
            {
                if (n == null || n.trilha < 0 || n.trilha >= dados.trilhas)
                    throw new InvalidOperationException("Nota da banda com trilha inválida.");
                if (n.t < 0f || n.t > dados.fim)
                    throw new InvalidOperationException("Nota da banda fora da música: " + n.t);
            }
        }
    }
}
