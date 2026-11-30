using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Missão da procissão: a placa do Sol e a placa da Folha ficam escondidas na Praça Matriz, atrás de objetos
    // do cenário (a do Sol atrás de uma árvore podada; a da Folha atrás dos sacos de algodão). A placa da Folha
    // sai do Mercado Municipal. A do Sino continua com o Juninho, na Rua do Comércio.
    // Pode rodar de novo: só confere pais e posições.
    // Linha de comando (Unity fechado):
    //   unity run <projeto> -- -executeMethod MemoriasTecidas.MundoV2.MTMPlacasNaPraca.Esconder
    public static class MTMPlacasNaPraca
    {
        private const string Cena = "Assets/MemoriasTecidas/Cenas/Jaguaruana.unity";
        // Logo acima (atrás) do objeto: o cenário é ordenado pela altura, então quem está mais acima fica atrás.
        private static readonly Vector2 PlacaSol = new Vector2(8.7f, -10.15f);
        private static readonly Vector2 PlacaFolha = new Vector2(24.1f, -12.5f);

        [MenuItem("Memorias Tecidas/Esconder as placas da procissão na Praça Matriz")]
        public static void Esconder()
        {
            try
            {
                var cena = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
                var marcos = UnityEngine.Object.FindObjectsByType<MTMMarcoRoteiro>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                MTMMarcoRoteiro Marco(string id) => marcos.FirstOrDefault(m => m.idPonto == id)
                    ?? throw new InvalidOperationException("marco \"" + id + "\" não encontrado.");
                var sol = Marco("pdf_placa_praca");
                var folha = Marco("pdf_placa_mercado");

                // A placa da Folha passa para a pasta de marcos da praça, ao lado da placa do Sol.
                if (folha.transform.parent != sol.transform.parent)
                    Undo.SetTransformParent(folha.transform, sol.transform.parent, "Placa da Folha na praça");
                sol.transform.localPosition = new Vector3(PlacaSol.x, PlacaSol.y, 0f);
                folha.transform.localPosition = new Vector3(PlacaFolha.x, PlacaFolha.y, 0f);
                EditorUtility.SetDirty(sol.transform);
                EditorUtility.SetDirty(folha.transform);

                EditorSceneManager.MarkSceneDirty(cena);
                if (!EditorSceneManager.SaveScene(cena))
                    throw new InvalidOperationException("não foi possível salvar a cena.");
                Debug.Log("Placas: Sol e Folha escondidas na Praça Matriz.");
            }
            catch (Exception erro)
            {
                Debug.LogError("Placas: " + erro.Message + "\n" + erro.StackTrace);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }
    }
}
