using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Imagens dos cinco passos de "Construindo a própria rede" (atividades rede_*), usadas pela bancada (RedeBancada).
    // Ficam em Resources/MemoriasTecidas/Interface/Rede; sem uma delas, entra o ícone desenhado do jogo.
    public sealed partial class MTMJogo
    {
        private const string PastaArteRede = "MemoriasTecidas/Interface/Rede/";
        private readonly Dictionary<string, Texture2D> arteRede = new Dictionary<string, Texture2D>();

        private Texture2D ArteRede(string nome)
        {
            Texture2D t;
            if (!arteRede.TryGetValue(nome, out t))
            {
                t = Resources.Load<Texture2D>(PastaArteRede + nome);
                arteRede[nome] = t;
            }

            return t;
        }

        // Imagem do material (ou o ícone do jogo, se a imagem ainda não existir), sem deformar.
        private void DesenharMaterialRede(string opcao, Rect r, float alfa = 1f)
        {
            string arte, icone;
            MaterialDaOpcao(opcao, out arte, out icone);
            var t = arte != null ? ArteRede(arte) : null;
            if (t != null)
            {
                var antes = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alfa);
                GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
                GUI.color = antes;
            }
            else
            {
                float lado = Mathf.Min(r.width, r.height) * .8f;
                IconeTecido(icone, new Rect(r.center.x - lado / 2f, r.center.y - lado / 2f, lado, lado), AlfaTecido(ouro, alfa));
            }
        }

        private static void MaterialDaOpcao(string opcao, out string arte, out string icone)
        {
            string o = (opcao ?? "").ToLowerInvariant();
            if (o.Contains("fio")) { arte = "material_fios"; icone = "novelo"; }
            else if (o.Contains("corpo")) { arte = "rede_etapa_1"; icone = "rede"; }
            else if (o.Contains("corda")) { arte = "material_corda"; icone = "corda"; }
            else if (o.Contains("pano")) { arte = "material_pano"; icone = "pano"; }
            else if (o.Contains("punho")) { arte = "material_punhos"; icone = "punho"; }
            else if (o.Contains("enfeite")) { arte = "material_enfeite"; icone = "palha"; }
            else if (o.Contains("cera")) { arte = "material_cera"; icone = "cera"; }
            else if (o.Contains("fita")) { arte = "material_fita"; icone = "fita"; }
            else { arte = null; icone = "rede"; }
        }

        // A rede em uma das 5 etapas da montagem (1 = só o corpo, 5 = completa). Devolve onde a imagem ficou.
        private Rect DesenharRedeEtapa(int etapa, Rect r)
        {
            var t = etapa >= 1 ? ArteRede("rede_etapa_" + Mathf.Clamp(etapa, 1, 5)) : null;
            if (t == null && etapa >= 5)
                t = Resources.Load<Texture2D>("MemoriasTecidas/Cenario/Roteiro/pdf_rede_propria");
            if (t != null)
            {
                float escala = Mathf.Min(r.width / t.width, r.height / t.height);
                var desenho = new Rect(r.center.x - t.width * escala / 2f, r.center.y - t.height * escala / 2f, t.width * escala, t.height * escala);
                GUI.DrawTexture(desenho, t, ScaleMode.StretchToFill, true);
                return desenho;
            }

            float lado = Mathf.Min(r.width, r.height) * .7f;
            var icone = new Rect(r.center.x - lado / 2f, r.center.y - lado / 2f, lado, lado);
            IconeTecido("rede", icone, AlfaTecido(ouro, etapa > 0 ? 1f : .25f));
            return icone;
        }

        private void FioRede(MTMPuzzleTecido a, int opcao, Rect r, float alfa)
        {
            var t = ArteRede("fio_" + NomeArquivoRede(a.opcoes[opcao]));
            if (t != null)
            {
                GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
                return;
            }

            Fundo(new Rect(r.x, r.center.y - 5, r.width, 10), AlfaTecido(CorDaOpcaoRede(a, opcao), alfa));
            Fundo(new Rect(r.x, r.center.y - 5, r.width, 2), new Color(1f, 1f, 1f, .25f * alfa));
        }

        private Color CorDaOpcaoRede(MTMPuzzleTecido a, int i)
        {
            return a.cores != null && i < a.cores.Length ? CorTecido(a.cores[i], ouro) : ouro;
        }

        private static string NomeArquivoRede(string opcao)
        {
            return (opcao ?? "").ToLowerInvariant().Replace(" ", "_");
        }

        private void CruzamentoRede(Rect r, bool horizontalPorCima)
        {
            Rect horizontal = new Rect(r.x, r.center.y - r.height * .17f, r.width, r.height * .34f);
            Rect vertical = new Rect(r.center.x - r.width * .17f, r.y, r.width * .34f, r.height);
            if (horizontalPorCima)
            {
                FioCruzado(vertical, false);
                FioCruzado(horizontal, true);
            }
            else
            {
                FioCruzado(horizontal, true);
                FioCruzado(vertical, false);
            }
        }

        private void FioCruzado(Rect r, bool horizontal)
        {
            var t = ArteRede(horizontal ? "fio_creme" : "fio_dourado");
            if (t != null)
            {
                if (horizontal)
                    GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
                else
                {
                    // A imagem do fio é horizontal: gira 90° em volta do centro para o fio vertical.
                    var matriz = GUI.matrix;
                    GUIUtility.RotateAroundPivot(90f, r.center);
                    GUI.DrawTexture(new Rect(r.center.x - r.height / 2f, r.center.y - r.width / 2f, r.height, r.width), t, ScaleMode.StretchToFill, true);
                    GUI.matrix = matriz;
                }

                return;
            }

            Fundo(r, horizontal ? CorTecido("#F4E9D5", Color.white) : ouro);
            BordaTecido(r, new Color(0f, 0f, 0f, .35f));
        }

        // Onde cada cuidado do passo 5 aparece na rede pronta (fração da imagem).
        private static readonly Vector2[][] PontosCuidadoRede =
        {
            new[] { new Vector2(.5f, .55f) },                          // trama: o meio do tecido
            new[] { new Vector2(.12f, .17f), new Vector2(.88f, .17f) }, // punhos: as duas pontas
            new[] { new Vector2(.5f, .9f) }                            // acabamento: a varanda embaixo
        };
    }
}
