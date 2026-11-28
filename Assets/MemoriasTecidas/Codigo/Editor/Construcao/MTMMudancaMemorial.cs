using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Leva a Casa das Memórias para dentro do Memorial da Carnaúba: a porta sai da Praça Matriz e passa para o
    // fundo do salão do Memorial, a sala volta para o Memorial, e os nomes do Memorial e da sala são atualizados.
    // Pode rodar de novo: se a porta já estiver no Memorial, só confere nomes e posições.
    // Linha de comando (Unity fechado):
    //   unity run <projeto> -- -executeMethod MemoriasTecidas.MundoV2.MTMMudancaMemorial.Mudar
    public static class MTMMudancaMemorial
    {
        private const string Cena = "Assets/MemoriasTecidas/Cenas/Jaguaruana.unity";
        private const string NomeMemorial = "Memorial da Carnaúba";
        private const string NomeSala = "Sala das Memórias";
        // Porta no fundo do salão, no painel liso da parede entre as duas bancas.
        private static readonly Vector2 PortaNoMemorial = new Vector2(0f, 4.6f);
        // Quem volta da sala aparece logo abaixo da porta, fora do anel.
        private static readonly Vector2 ChegadaNoMemorial = new Vector2(0f, 2.6f);

        [MenuItem("Memorias Tecidas/Levar a Casa das Memórias para o Memorial")]
        public static void Mudar()
        {
            try
            {
                var cena = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
                var regioes = UnityEngine.Object.FindObjectsByType<MTMRegiao>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                MTMRegiao Regiao(string id) => regioes.FirstOrDefault(r => r.dados != null && r.dados.id == id)
                    ?? throw new InvalidOperationException("região \"" + id + "\" não encontrada.");
                var praca = Regiao("praca");
                var museu = Regiao("museu");
                var memorias = Regiao("memorias");

                var pontos = UnityEngine.Object.FindObjectsByType<MTMPonto>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                MTMPonto Ponto(params string[] ids) => pontos.FirstOrDefault(p => p.dados != null && ids.Contains(p.dados.id));

                var porta = Ponto("praca_para_memorias", "museu_para_memorias")
                    ?? throw new InvalidOperationException("porta da Casa das Memórias não encontrada.");
                var saidaMuseu = Ponto("museu_para_carnaubal")
                    ?? throw new InvalidOperationException("saída do Memorial para o Carnaubal não encontrada.");
                var volta = Ponto("memorias_para_praca", "memorias_para_museu")
                    ?? throw new InvalidOperationException("saída da Casa das Memórias não encontrada.");
                var entradaMuseu = Ponto("carnaubal_para_museu");

                // A porta passa da praça para o Memorial, ao lado da outra saída do salão.
                Undo.SetTransformParent(porta.transform, saidaMuseu.transform.parent, "Porta da sala");
                porta.transform.localPosition = new Vector3(PortaNoMemorial.x, PortaNoMemorial.y, 0f);
                porta.gameObject.name = "Interacao_museu_para_memorias";
                porta.dados.id = "museu_para_memorias";
                porta.dados.nome = NomeSala;
                porta.dados.x = PortaNoMemorial.x;
                porta.dados.y = PortaNoMemorial.y;

                // A saída da sala volta para o Memorial, não mais para a praça.
                volta.gameObject.name = "Interacao_memorias_para_museu";
                volta.dados.id = "memorias_para_museu";
                volta.dados.nome = NomeMemorial;
                volta.dados.destino = "museu";
                volta.dados.chegadaX = ChegadaNoMemorial.x;
                volta.dados.chegadaY = ChegadaNoMemorial.y;

                if (entradaMuseu != null)
                    entradaMuseu.dados.nome = NomeMemorial;

                museu.dados.nome = NomeMemorial;
                memorias.dados.nome = NomeSala;

                // As listas guardadas na cena acompanham a mudança (o jogo também refaz isso ao começar).
                var idsPorta = new[] { "praca_para_memorias", "museu_para_memorias" };
                var idsVolta = new[] { "memorias_para_praca", "memorias_para_museu" };
                praca.pontos = (praca.pontos ?? new MTMPonto[0]).Where(p => p != porta).ToArray();
                praca.dados.pontos = (praca.dados.pontos ?? new MTMPontoDados[0]).Where(d => d == null || !idsPorta.Contains(d.id)).ToArray();
                museu.pontos = (museu.pontos ?? new MTMPonto[0]).Where(p => p != porta).Append(porta).ToArray();
                museu.dados.pontos = (museu.dados.pontos ?? new MTMPontoDados[0]).Where(d => d == null || !idsPorta.Contains(d.id)).Append(porta.dados).ToArray();
                foreach (var d in museu.dados.pontos)
                    if (d != null && d.id == "carnaubal_para_museu")
                        d.nome = NomeMemorial;
                memorias.dados.pontos = (memorias.dados.pontos ?? new MTMPontoDados[0])
                    .Select(d => d != null && idsVolta.Contains(d.id) ? volta.dados : d).ToArray();
                var carnaubal = regioes.FirstOrDefault(r => r.dados != null && r.dados.id == "carnaubal");
                if (carnaubal != null && carnaubal.dados.pontos != null)
                {
                    foreach (var d in carnaubal.dados.pontos)
                        if (d != null && d.id == "carnaubal_para_museu")
                            d.nome = NomeMemorial;
                    EditorUtility.SetDirty(carnaubal);
                }

                foreach (var r in new[] { praca, museu, memorias })
                    EditorUtility.SetDirty(r);

                foreach (var p in new[] { porta, volta, entradaMuseu })
                    if (p != null)
                        EditorUtility.SetDirty(p);

                EditorSceneManager.MarkSceneDirty(cena);
                if (!EditorSceneManager.SaveScene(cena))
                    throw new InvalidOperationException("não foi possível salvar a cena.");
                Debug.Log("Memorial: a Sala das Memórias agora abre pelo fundo do Memorial da Carnaúba.");
            }
            catch (Exception erro)
            {
                Debug.LogError("Memorial: " + erro.Message + "\n" + erro.StackTrace);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }
    }
}
