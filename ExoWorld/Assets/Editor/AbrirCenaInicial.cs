#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Abre a fase da pista (SampleScene) quando o projeto é aberto sem cena.
/// Evita que o Unity fique com a tela vazia após a remoção da fase de São Paulo.
/// </summary>
[InitializeOnLoad]
public static class AbrirCenaInicial
{
    static AbrirCenaInicial()
    {
        EditorApplication.delayCall += AbrirSeNecessario;
    }

    private static void AbrirSeNecessario()
    {
        var cena = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(cena.path))
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        }
    }
}
#endif
