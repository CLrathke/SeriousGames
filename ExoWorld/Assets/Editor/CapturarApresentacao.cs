#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CapturarApresentacao
{
    [MenuItem("Tools/Apresentacao/Capturar Prefabs")]
    public static void Capturar()
    {
        string pasta = "/Users/christianlang/Desktop/ExoWorld_Apresentacao";
        Directory.CreateDirectory(pasta);

        string[] assets =
        {
            "Assets/Resources/CadeiraC400/Prefabs/CadeiraC400.prefab",
        };

        foreach (var path in assets)
        {
            var obj = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (obj == null) continue;

            EditorUtility.FocusProjectWindow();
            Selection.activeObject = obj;

            Texture2D tex = null;
            for (int i = 0; i < 200 && tex == null; i++)
            {
                tex = AssetPreview.GetAssetPreview(obj);
                if (tex == null) System.Threading.Thread.Sleep(50);
            }

            if (tex == null) tex = AssetPreview.GetMiniThumbnail(obj);
            if (tex == null) continue;

            var bytes = tex.EncodeToPNG();
            string nome = Path.GetFileNameWithoutExtension(path) + ".png";
            File.WriteAllBytes(Path.Combine(pasta, nome), bytes);
            Debug.Log("[APRESENTACAO] salvo: " + nome);
        }

        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Apresentacao/Capturar Jogo")]
    public static void CapturarJogo()
    {
        string pasta = "/Users/christianlang/Desktop/ExoWorld_Apresentacao";
        Directory.CreateDirectory(pasta);
        EditorApplication.isPlaying = true;
        EditorApplication.delayCall += () => AguardarPlay(pasta, 0);
    }

    private static void AguardarPlay(string pasta, int tentativas)
    {
        if (tentativas < 60)
        {
            EditorApplication.delayCall += () => AguardarPlay(pasta, tentativas + 1);
            return;
        }
        string arquivo = Path.Combine(pasta, "02_gameplay.png");
        ScreenCapture.CaptureScreenshot(arquivo);
        Debug.Log("[APRESENTACAO] screenshot: " + arquivo);
        EditorApplication.delayCall += () =>
        {
            System.Threading.Thread.Sleep(1000);
            EditorApplication.isPlaying = false;
        };
    }
}
#endif
