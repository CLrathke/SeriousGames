using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menu simples para escolher o controle do ExoWorld.
/// Tab abre/fecha; 1 = Joystick, 2 = Voz, 3 = EMOTIV.
/// </summary>
public class MenuControleExo : MonoBehaviour
{
    private Canvas canvas;
    private Text titulo;
    private Button[] botoes;
    private Button[] botoesMovimento;
    private bool visivel = true;

    private static readonly ModoControleExo[] Modos =
    {
        ModoControleExo.Joystick,
        ModoControleExo.Voz,
        ModoControleExo.Emotiv
    };

    private void Start()
    {
        CriarUI();
        if (ControleExo.Atual != null)
        {
            ControleExo.Atual.AoMudarModo += Atualizar;
            ControleExo.Atual.AoMudarMovimento += AtualizarMovimento;
            Atualizar(ControleExo.Atual.ModoAtual);
            AtualizarMovimento(ControleExo.Atual.MovimentoAtual);
        }
    }

    private void OnDestroy()
    {
        if (ControleExo.Atual != null)
        {
            ControleExo.Atual.AoMudarModo -= Atualizar;
            ControleExo.Atual.AoMudarMovimento -= AtualizarMovimento;
        }
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.tabKey.wasPressedThisFrame) Alternar();
            if (kb.digit1Key.wasPressedThisFrame) Selecionar(0);
            if (kb.digit2Key.wasPressedThisFrame) Selecionar(1);
            if (kb.digit3Key.wasPressedThisFrame) Selecionar(2);
            if (kb.mKey.wasPressedThisFrame && ControleExo.Atual != null)
                ControleExo.Atual.AlternarMovimento();
        }

        if (visivel && canvas != null && Camera.main != null)
        {
            var cam = Camera.main.transform;
            Vector3 alvo = cam.position + cam.forward * 1.2f + cam.up * -0.1f;
            canvas.transform.position = Vector3.Lerp(canvas.transform.position, alvo, 10f * Time.deltaTime);
            canvas.transform.rotation = Quaternion.LookRotation(canvas.transform.position - cam.position, cam.up);
        }
    }

    public void Alternar()
    {
        visivel = !visivel;
        if (canvas != null) canvas.gameObject.SetActive(visivel);
    }

    private void Selecionar(int indice)
    {
        if (ControleExo.Atual == null || indice < 0 || indice >= Modos.Length) return;
        ControleExo.Atual.DefinirModo(Modos[indice]);
    }

    private void Atualizar(ModoControleExo modo)
    {
        if (titulo != null) titulo.text = "Controle: " + ControleExo.NomeModo(modo);
        if (botoes == null) return;
        for (int i = 0; i < botoes.Length; i++)
        {
            if (botoes[i] == null) continue;
            var img = botoes[i].GetComponent<Image>();
            if (img != null) img.color = Modos[i] == modo ? new Color(0.2f, 0.55f, 0.9f, 0.95f) : new Color(0.15f, 0.15f, 0.18f, 0.9f);
        }
    }

    private void AtualizarMovimento(ModoMovimentoExo modo)
    {
        if (botoesMovimento == null) return;
        for (int i = 0; i < botoesMovimento.Length; i++)
        {
            if (botoesMovimento[i] == null) continue;
            bool selecionado = (i == 0 && modo == ModoMovimentoExo.Marcha)
                            || (i == 1 && modo == ModoMovimentoExo.Cadeira);
            var img = botoesMovimento[i].GetComponent<Image>();
            if (img != null) img.color = selecionado ? new Color(0.2f, 0.55f, 0.9f, 0.95f) : new Color(0.15f, 0.15f, 0.18f, 0.9f);
        }
    }

    private void CriarUI()
    {
        var go = new GameObject("MenuControleExoCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>();
        go.AddComponent<GraphicRaycaster>();

        var rt = canvas.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(420, 520);
        rt.localScale = Vector3.one * 0.002f;

        if (Camera.main != null)
        {
            var cam = Camera.main.transform;
            go.transform.position = cam.position + cam.forward * 1.2f + cam.up * -0.1f;
            go.transform.rotation = Quaternion.LookRotation(go.transform.position - cam.position, cam.up);
        }

        var fundo = new GameObject("Fundo", typeof(Image));
        fundo.transform.SetParent(go.transform, false);
        var fundoImg = fundo.GetComponent<Image>();
        fundoImg.color = new Color(0.02f, 0.02f, 0.03f, 0.85f);
        var fundoRt = fundo.GetComponent<RectTransform>();
        fundoRt.anchorMin = Vector2.zero;
        fundoRt.anchorMax = Vector2.one;
        fundoRt.offsetMin = Vector2.zero;
        fundoRt.offsetMax = Vector2.zero;

        titulo = CriarTexto(go.transform, "Controle", 26, new Vector2(0, 220), new Vector2(400, 50));
        botoes = new Button[Modos.Length];
        for (int i = 0; i < Modos.Length; i++)
        {
            int indice = i;
            botoes[i] = CriarBotao(go.transform, ControleExo.NomeModo(Modos[i]), new Vector2(0, 150 - i * 70));
            botoes[i].onClick.AddListener(() => Selecionar(indice));
        }

        CriarTexto(go.transform, "Movimento (tecla M)", 22, new Vector2(0, -70), new Vector2(400, 40));
        botoesMovimento = new Button[2];
        botoesMovimento[0] = CriarBotao(go.transform, "Marcha", new Vector2(0, -130));
        botoesMovimento[0].onClick.AddListener(() => ControleExo.Atual?.DefinirMovimento(ModoMovimentoExo.Marcha));
        botoesMovimento[1] = CriarBotao(go.transform, "Cadeira", new Vector2(0, -200));
        botoesMovimento[1].onClick.AddListener(() => ControleExo.Atual?.DefinirMovimento(ModoMovimentoExo.Cadeira));
    }

    private static Text CriarTexto(Transform pai, string texto, int tamanho, Vector2 pos, Vector2 tam)
    {
        var go = new GameObject("Texto", typeof(Text));
        go.transform.SetParent(pai, false);
        var t = go.GetComponent<Text>();
        t.text = texto;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = tamanho;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = tam;
        return t;
    }

    private static Button CriarBotao(Transform pai, string texto, Vector2 pos)
    {
        var go = new GameObject("Botao_" + texto, typeof(Image), typeof(Button));
        go.transform.SetParent(pai, false);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.15f, 0.15f, 0.18f, 0.9f);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(360, 55);
        CriarTexto(go.transform, texto, 22, Vector2.zero, new Vector2(350, 50));
        return go.GetComponent<Button>();
    }
}
