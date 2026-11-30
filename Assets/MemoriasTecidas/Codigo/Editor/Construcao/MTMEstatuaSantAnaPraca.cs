using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Põe a estátua de Sant'Ana (a mesma da Entrada da cidade: Sant'Ana ensinando a Virgem Maria menina) no começo
    // da Praça Matriz, no medalhão de baixo do mosaico, entre os dois bancos e no eixo da igreja. A cópia mantém o prefab e todas as
    // mudanças feitas na estátua da Entrada (desenho, sombra, ordem), só muda o lugar.
    // Pode rodar de novo: se a estátua já estiver na praça, só confere a posição.
    // Linha de comando (Unity fechado):
    //   unity run <projeto> -- -executeMethod MemoriasTecidas.MundoV2.MTMEstatuaSantAnaPraca.Colocar
    public static class MTMEstatuaSantAnaPraca
    {
        private const string Cena = "Assets/MemoriasTecidas/Cenas/Jaguaruana.unity";
        private const string Nome = "Estatua_SantAna_Praca";
        private static readonly Vector2 Lugar = new Vector2(0f, -15.9f);

        [MenuItem("Memorias Tecidas/Pôr a estátua de Sant'Ana na Praça Matriz")]
        public static void Colocar()
        {
            try
            {
                var cena = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
                var regioes = UnityEngine.Object.FindObjectsByType<MTMRegiao>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                MTMRegiao Regiao(string id) => regioes.FirstOrDefault(r => r.dados != null && r.dados.id == id)
                    ?? throw new InvalidOperationException("região \"" + id + "\" não encontrada.");
                var entrada = Regiao("entrada");
                var praca = Regiao("praca");

                // A estátua da Entrada: a escultura com o desenho do monumento de Sant'Ana.
                var original = entrada.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(sr => sr.sprite != null && sr.sprite.name == "urb_monumento_entrada_duas_figuras")
                    .Select(sr => PrefabUtility.GetOutermostPrefabInstanceRoot(sr.gameObject))
                    .FirstOrDefault(go => go != null)
                    ?? throw new InvalidOperationException("estátua de Sant'Ana não encontrada na Entrada.");

                var mobiliario = praca.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Mobiliario")
                    ?? throw new InvalidOperationException("pasta Mobiliario da praça não encontrada.");

                var copia = mobiliario.Cast<Transform>().FirstOrDefault(t => t.name == Nome)?.gameObject;
                if (copia == null)
                {
                    var prefab = PrefabUtility.GetCorrespondingObjectFromSource(original);
                    copia = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cena);
                    PrefabUtility.SetPropertyModifications(copia, PrefabUtility.GetPropertyModifications(original));
                    copia.transform.SetParent(mobiliario, false);
                    copia.name = Nome;
                    Undo.RegisterCreatedObjectUndo(copia, "Estátua de Sant'Ana na praça");
                }

                copia.transform.localPosition = new Vector3(Lugar.x, Lugar.y, 0f);
                copia.transform.localRotation = original.transform.localRotation;
                copia.transform.localScale = original.transform.localScale;
                EditorUtility.SetDirty(copia);

                EditorSceneManager.MarkSceneDirty(cena);
                if (!EditorSceneManager.SaveScene(cena))
                    throw new InvalidOperationException("não foi possível salvar a cena.");
                Debug.Log("Estátua: Sant'Ana no começo da Praça Matriz.");
            }
            catch (Exception erro)
            {
                Debug.LogError("Estátua: " + erro.Message + "\n" + erro.StackTrace);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }
    }
}
