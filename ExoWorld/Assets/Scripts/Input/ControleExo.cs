using System;
using System.Collections.Generic;
using SeriusGames.Entrada;
using UnityEngine;

public enum ModoControleExo
{
    Joystick,
    Voz,
    Emotiv
}

public enum ModoMovimentoExo
{
    Marcha,
    Cadeira
}

/// <summary>
/// Centraliza a escolha do controle no ExoWorld (Joystick, Voz ou EMOTIV).
/// Cria automaticamente o roteador e o adaptador de voz em tempo de execução,
/// então não é preciso configurar nada na cena.
/// </summary>
[DefaultExecutionOrder(-50)]
public class ControleExo : MonoBehaviour
{
    public static ControleExo Atual { get; private set; }

    public ModoControleExo ModoAtual { get; private set; } = ModoControleExo.Joystick;
    public event Action<ModoControleExo> AoMudarModo;

    public ModoMovimentoExo MovimentoAtual { get; private set; } = ModoMovimentoExo.Marcha;
    public event Action<ModoMovimentoExo> AoMudarMovimento;

    private DirectLocomotion locomotion;
    private RoteadorEntrada roteador;
    private AdaptadorVozUdp voz;
    private EegUdpReceiver eeg;
    private AdaptadorImuUdp imu;
    private VRCross.CadeiraC400Controller cadeira;
    private CameraHeightFix cameraFix;
    public VRCross.Controle.CalibradorImuRemoto Calibrador { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Inicializar()
    {
        if (Atual != null) return;
        if (FindAnyObjectByType<ControleExo>() != null) return;
        var go = new GameObject("ControleExo");
        go.AddComponent<ControleExo>();
    }

    private void Awake()
    {
        Atual = this;
        cameraFix = FindAnyObjectByType<CameraHeightFix>();
        locomotion = FindAnyObjectByType<DirectLocomotion>();
        if (locomotion == null)
        {
            Debug.LogWarning("[CONTROLE] DirectLocomotion não encontrado na cena.");
            enabled = false;
            return;
        }

        roteador = GetComponent<RoteadorEntrada>();
        if (roteador == null) roteador = gameObject.AddComponent<RoteadorEntrada>();
        roteador.perfil = CriarPerfilVoz();
        roteador.ativo = false;

        voz = GetComponent<AdaptadorVozUdp>();
        if (voz == null) voz = gameObject.AddComponent<AdaptadorVozUdp>();
        voz.id = "Voz";
        voz.ativo = false;

        imu = GetComponent<AdaptadorImuUdp>();
        if (imu == null) imu = gameObject.AddComponent<AdaptadorImuUdp>();
        imu.id = "IMU";
        imu.ativo = false;

        Calibrador = GetComponent<VRCross.Controle.CalibradorImuRemoto>();
        if (Calibrador == null) Calibrador = gameObject.AddComponent<VRCross.Controle.CalibradorImuRemoto>();

        roteador.dispositivos = new List<MonoBehaviour> { voz, imu };
    }

    private void Start()
    {
        DefinirModo(ModoControleExo.Joystick);
        DefinirMovimento(ModoMovimentoExo.Marcha);
        if (GetComponent<MenuControleExo>() == null)
            gameObject.AddComponent<MenuControleExo>();
    }

    public void ProximoModo()
    {
        int proximo = ((int)ModoAtual + 1) % Enum.GetValues(typeof(ModoControleExo)).Length;
        DefinirModo((ModoControleExo)proximo);
    }

    public void DefinirModo(ModoControleExo modo)
    {
        ModoAtual = modo;
        if (locomotion == null) return;

        bool usarVoz = modo == ModoControleExo.Voz;
        bool usarImu = modo == ModoControleExo.Emotiv;

        if (voz != null) voz.ativo = usarVoz;
        if (imu != null) imu.ativo = usarImu;
        if (roteador != null) roteador.ativo = usarVoz || usarImu;

        locomotion.entradaModular = (usarVoz || usarImu) ? roteador : null;
        locomotion.usarEeg = false;

        if (usarImu)
        {
            roteador.perfil = CriarPerfilImu();
        }
        else if (usarVoz)
        {
            roteador.perfil = CriarPerfilVoz();
        }

        AtualizarCadeira();
        Debug.Log("[CONTROLE] Modo: " + NomeModo(modo));
        AoMudarModo?.Invoke(modo);
    }

    public void AlternarMovimento()
    {
        DefinirMovimento(MovimentoAtual == ModoMovimentoExo.Marcha
            ? ModoMovimentoExo.Cadeira
            : ModoMovimentoExo.Marcha);
    }

    public void DefinirMovimento(ModoMovimentoExo modo)
    {
        if (locomotion == null) return;

        if (modo == ModoMovimentoExo.Cadeira && cadeira == null)
        {
            var prefab = Resources.Load<GameObject>("CadeiraC400/Prefabs/CadeiraC400");
            if (prefab == null)
            {
                Debug.LogError("[CADEIRA] Prefab não encontrado em Resources/CadeiraC400/Prefabs/CadeiraC400.");
                return;
            }

            var rig = locomotion.rig != null ? locomotion.rig : locomotion.transform;
            var instancia = Instantiate(prefab, rig);
            instancia.name = "CadeiraC400";
            instancia.transform.localPosition = Vector3.zero;
            instancia.transform.localRotation = Quaternion.identity;

            cadeira = instancia.GetComponent<VRCross.CadeiraC400Controller>();
            if (cadeira == null)
                cadeira = instancia.GetComponentInChildren<VRCross.CadeiraC400Controller>(true);
            if (cadeira == null)
            {
                Debug.LogError("[CADEIRA] CadeiraC400Controller não encontrado no prefab.");
                return;
            }

            cadeira.rig = rig;
            cadeira.head = locomotion.head;
            cadeira.locomotion = locomotion;
            // Mesmos valores usados na cena do VR_Cros.
            cadeira.girarParado = true;
            cadeira.velocidadeGiro = 16f;
            cadeira.zonaMortaGiro = 8f;
            cadeira.volumeMaximo = 0.16f;
            cadeira.velocidadeParaVolumeMaximo = 1.2f;

            // Desativa o Animator do NPC (pose sentada fixa, sem tremor).
            foreach (var anim in instancia.GetComponentsInChildren<Animator>(true))
                anim.enabled = false;

            var audio = instancia.GetComponent<AudioSource>();
            if (audio == null) audio = instancia.AddComponent<AudioSource>();
            audio.clip = Resources.Load<AudioClip>("CadeiraC400/Audio/Cadeira_Motorizada_Roda_Piso");
            audio.loop = true;
            audio.playOnAwake = true;
            audio.spatialBlend = 0f;
            audio.volume = 0f;
            if (cadeira != null) cadeira.somCadeira = audio;

            // Teste de áudio: toca o clipe uma vez ao instanciar.
            audio.volume = 0.16f;
            audio.Play();
            Debug.Log("[CADEIRA] teste audio: isPlaying=" + audio.isPlaying +
                      " volume=" + audio.volume + " clip=" + (audio.clip != null ? audio.clip.name : "null"));

            Debug.Log("[CADEIRA] instancia=" + instancia.name +
                      " controller=" + (cadeira != null) +
                      " audioClip=" + (audio.clip != null ? audio.clip.name : "null") +
                      " somCadeira=" + (cadeira != null && cadeira.somCadeira != null));
        }

        if (cadeira != null)
            cadeira.gameObject.SetActive(modo == ModoMovimentoExo.Cadeira);

        bool usarCadeira = modo == ModoMovimentoExo.Cadeira;
        var rigTransform = locomotion.rig != null ? locomotion.rig : locomotion.transform;
        locomotion.bodyRadius = usarCadeira ? 0.70f : 0.3f;
        // Giro ~70% mais lento na cadeira (também para voz/EMOTIV via ApplyTurn).
        locomotion.eegTurnSpeed = 16f;
        var controller = rigTransform.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.radius = locomotion.bodyRadius;
            // Na cadeira não deve "subir" em cones/obstáculos baixos.
            locomotion.stepHeight = usarCadeira ? 0f : 0.2f;
            controller.stepOffset = locomotion.stepHeight;
        }
        if (cameraFix == null)
            cameraFix = FindAnyObjectByType<CameraHeightFix>();
        if (cameraFix != null)
        {
            cameraFix.DefinirCadeira(usarCadeira && cadeira != null ? cadeira.transform : null);
            Debug.Log("[CADEIRA] cameraFix=" + cameraFix.name +
                      " modoCadeira=" + cameraFix.modoCadeira +
                      " olhos=" + (cameraFix.olhos != null ? cameraFix.olhos.name : "null"));
        }
        else
        {
            Debug.LogError("[CADEIRA] CameraHeightFix não encontrado na cena.");
        }

        // Desliga sons de marcha na cadeira e reativa-os na marcha.
        var audioCadeira = (usarCadeira && cadeira != null) ? cadeira.somCadeira : null;
        foreach (var a in rigTransform.GetComponentsInChildren<AudioSource>(true))
        {
            if (a == null) continue;
            if (usarCadeira)
                a.enabled = (audioCadeira != null && a == audioCadeira);
            else
                a.enabled = true;
        }

        // Desliga componentes de marcha que não devem atuar na cadeira.
        var rampa = rigTransform.GetComponent<RampGroundFollow>();
        if (rampa == null) rampa = FindAnyObjectByType<RampGroundFollow>();
        if (rampa != null) rampa.enabled = !usarCadeira;

        var passos = rigTransform.GetComponent<FootstepController>();
        if (passos == null) passos = FindAnyObjectByType<FootstepController>();
        if (passos != null) passos.enabled = !usarCadeira;

        MovimentoAtual = modo;
        AtualizarCadeira();
        Debug.Log("[MOVIMENTO] Modo: " + modo);
        AoMudarMovimento?.Invoke(modo);
    }

    private void AtualizarCadeira()
    {
        if (cadeira == null) return;
        cadeira.girarComOlhar = ModoAtual == ModoControleExo.Joystick;
        if (ModoAtual != ModoControleExo.Joystick) cadeira.AlinharComRig();
    }

    public static string NomeModo(ModoControleExo modo)
    {
        switch (modo)
        {
            case ModoControleExo.Voz: return "Voz (UDP 5006)";
            case ModoControleExo.Emotiv: return "EMOTIV (só IMU)";
            default: return "Joystick / Teclado";
        }
    }

    private static PerfilEntrada CriarPerfilVoz()
    {
        var perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
        perfil.name = "PerfilVozExoWorld";
        perfil.mapeamentos = new List<PerfilEntrada.Mapeamento>
        {
            new PerfilEntrada.Mapeamento { origem = "Voz", sinal = "forward", acao = AcaoEntrada.MovimentoY, escala = 1f, zonaMorta = 0f },
            new PerfilEntrada.Mapeamento { origem = "Voz", sinal = "backward", acao = AcaoEntrada.MovimentoY, escala = -1f, zonaMorta = 0f },
            new PerfilEntrada.Mapeamento { origem = "Voz", sinal = "turn", acao = AcaoEntrada.Giro, escala = 1f, zonaMorta = 0f }
        };
        return perfil;
    }

    private static PerfilEntrada CriarPerfilImu()
    {
        var perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
        perfil.name = "PerfilImuExoWorld";
        perfil.mapeamentos = new List<PerfilEntrada.Mapeamento>
        {
            new PerfilEntrada.Mapeamento { origem = "IMU", sinal = "pitch", acao = AcaoEntrada.MovimentoY, escala = 1f, zonaMorta = 0.15f },
            new PerfilEntrada.Mapeamento { origem = "IMU", sinal = "yaw", acao = AcaoEntrada.Giro, escala = 1f, zonaMorta = 0.15f },
            new PerfilEntrada.Mapeamento { origem = "IMU", sinal = "turn", acao = AcaoEntrada.Giro, escala = 1f, zonaMorta = 0.15f }
        };
        return perfil;
    }
}
