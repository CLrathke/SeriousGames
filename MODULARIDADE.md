# Modularidade de entrada — arquitetura, contratos e comunicação

> Documento técnico da camada de entrada modular compartilhada entre `VR_Cros` e
> `ExoWorld`. Descreve a organização dos módulos, os contratos entre eles e a
> estrutura de comunicação (Unity ↔ pontes Python ↔ hardware), sem histórico de
> implementação.

---

## 1. Objetivo e escopo

A camada de entrada isola o jogo do hardware. O jogo não conhece dispositivos
físicos; consome apenas `EstadoControle` produzido por um roteador. Qualquer
fonte capaz de publicar `SinalEntrada` (IMU, voz, joystick, gamepad, joystick
serial via ponte) torna-se um controle válido sem alteração do código do jogo.

Escopo deste documento:

- pacote Unity `Shared/com.seriusgames.entrada`;
- adaptadores Unity (IMU UDP, voz UDP, joystick/XR);
- integração com `DirectLocomotion`;
- orquestração de modos (`GerenciadorModoControle`, `ControleExo`);
- comunicação UDP/JSON com pontes Python;
- ponte EMOTIV (Cortex) e seus streams;
- calibração remota e fail-safe.

Fora do escopo: lógica de jogo (corrida, cronômetro, cone), renderização e
física.

---

## 2. Modelo em camadas

```mermaid
flowchart TB
    subgraph HW["Hardware"]
        H1[EMOTIV Insight]
        H2[Microfone]
        H3[Joystick / Gamepad / XR]
        H4[Arduino / ESP32 serial]
    end
    subgraph BR["Ponte Python (Mac/PC)"]
        P1[Cortex WS client]
        P2[Filtro / calibração]
        P3[UdpBridge]
        P4[Listener de comandos UDP]
    end
    subgraph TR["Transporte"]
        T1[UDP/JSON porta 5005..5008]
    end
    subgraph U["Unity"]
        A[Adaptadores IDispositivoEntrada]
        R[RoteadorEntrada + PerfilEntrada]
        E[EstadoControle]
        G[DirectLocomotion / jogo]
    end
    H1 --> P1 --> P2 --> P3 --> T1 --> A
    H2 --> P4
    H4 --> P4
    H3 --> A
    A --> R --> E --> G
```

Regra central: **hardware e pontes publicam sinais; o roteador converte sinais
em ações via perfil; o jogo consome apenas estado**.

---

## 3. Módulo Unity: `com.seriusgames.entrada`

Pacote em `Shared/com.seriusgames.entrada` (referenciado em `manifest.json`
como `file:../../Shared/com.seriusgames.entrada`). Assembly `SeriusGames.Entrada`.

### 3.1 Contrato de dispositivo

`Runtime/IDispositivoEntrada.cs`

```csharp
public interface IDispositivoEntrada
{
    string Id { get; }
    bool Ativo { get; }
    void Iniciar();
    void Parar();
    IEnumerable<SinalEntrada> Coletar();
}
```

- `Id` deve coincidir com o campo `origem` do `PerfilEntrada`.
- `Ativo == false` faz o roteador ignorar o dispositivo.
- `Coletar()` retorna sinais do frame atual; vazio = sem comando.

### 3.2 Tipos de dados

`Runtime/SinalEntrada.cs`

```csharp
public struct SinalEntrada
{
    public string Origem;
    public string Nome;
    public float Valor;
    public Vector3 Vetor;
    public bool Fresco;
}
```

`Runtime/AcaoEntrada.cs`

```csharp
public enum AcaoEntrada
{
    MovimentoY, Giro, Iniciar, Parar, Confirmar
}
```

`Runtime/EstadoControle.cs`

```csharp
public class EstadoControle
{
    public Vector2 Movimento;
    public float Giro;
    public bool Iniciar, Parar, Confirmar;
    public void Limpar();
}
```

### 3.3 Perfil de entrada

`Runtime/PerfilEntrada.cs` — `ScriptableObject` editável no Inspector.

```csharp
public class PerfilEntrada : ScriptableObject
{
    [Serializable]
    public class Mapeamento
    {
        public string origem;      // id do dispositivo
        public string sinal;       // nome do sinal
        public AcaoEntrada acao;   // ação do jogo
        public float escala;       // multiplicador
        public bool inverter;      // inverte sinal
        public float zonaMorta;    // limiar absoluto
    }
    public List<Mapeamento> mapeamentos;
}
```

Cada linha é uma regra `origem + sinal -> acao`, com escala, inversão e zona
morta. Trocar de hardware é trocar/editar este asset, não código.

### 3.4 Roteador

`Runtime/RoteadorEntrada.cs` — um por cena.

Campos públicos:

- `PerfilEntrada perfil`
- `bool ativo` (padrão `true`, mas o jogo só o usa quando atribuído)
- `bool usarEstadoExterno` (controle externo, ex.: `CadeiraRealControl`)
- `List<MonoBehaviour> dispositivos`

API:

- `EstadoControle Estado { get; }`
- `void DefinirEstado(EstadoControle)` — substitui o estado calculado
- `void ProcessarSinal(SinalEntrada)` — aplicação de um sinal (público para testes)

Ciclo por frame (`Update`):

1. Se `usarEstadoExterno`, retorna sem limpar (preserva estado externo).
2. `Estado.Limpar()`.
3. Se `!ativo || perfil == null`, retorna (estado zerado).
4. Para cada dispositivo ativo em `dispositivos` que implemente
   `IDispositivoEntrada` e tenha `Ativo == true`, chama `Coletar()` e
   `ProcessarSinal`.
5. `ProcessarSinal` aplica, por mapeamento coincidente (`origem` e `sinal`):
   - `valor = sinal.Valor * escala * (inverter ? -1 : 1)`
   - descarta se `|valor| < zonaMorta`
   - acumula em `Estado` conforme `acao`:
     - `MovimentoY`: `Movimento.y = clamp(Movimento.y + valor, -1, 1)`
     - `Giro`: `Giro = clamp(Giro + valor, -1, 1)`
     - `Iniciar/Parar/Confirmar`: ativa se `valor > 0.5`

### 3.5 Adaptadores Unity

Implementam `IDispositivoEntrada`:

- `AdaptadorImuUdp` (`Runtime/Adaptadores/AdaptadorImuUdp.cs`)
  - Id configurável (ex.: `"IMU"`, `"EMOTIV"`)
  - UDP JSON, porta configurável (5005/5007)
  - publica sinais: `forward`, `turn`, `yaw`, `pitch`, `roll`
  - expõe estado extra (Yaw, Pitch, Roll, Vivo, Focus, GateOpen, calibração)
  - watchdog de freshness zera sinais sem pacote
  - trava de segurança por foco (`gateOpen`)
- `AdaptadorVozUdp` (`ExoWorld/.../AdaptadorVozUdp.cs`, `VR_Cros/.../AdaptadorVozUdp.cs`)
  - Id `"Voz"`, porta 5006
  - publica: `forward`, `backward`, `turn`, `iniciar`, `parar`
- `AdaptadorJoystick` (`VR_Cros/.../AdaptadorJoystick.cs`)
  - Id `"Joystick"`, leitura via Input System (XR/gamepad)
  - publica: `axisY`, `axisX`, `iniciar`, `parar`

Todos seguem o mesmo padrão: thread UDP de recepção + fila `ConcurrentQueue`,
processamento na `Update`, `Coletar()` com `yield break` quando inativo ou sem
sinal fresco.

---

## 4. Integração com o jogo

`ExoWorld/Assets/Scripts/XR/DirectLocomotion.cs`

```csharp
public RoteadorEntrada entradaModular;

void Update()
{
    Vector2 raw = LerManual(); // teclado/XR

    if (raw.sqrMagnitude <= 0.0001f && entradaModular != null && entradaModular.ativo)
    {
        raw = entradaModular.Estado.Movimento;
        ApplyTurn(entradaModular.Estado.Giro);
    }

    // fluxo original (deadzone, histerese, suavização, bloqueio do cone)
    ...
}
```

- teclado/XR têm prioridade (só entram quando manuais estão parados);
- campo vazio (padrão) não altera comportamento;
- `ApplyTurn` aplica giro modular no rig;
- movimento continua passando por `MoveWithInput`.

Flags adicionais em `DirectLocomotion` para modos analógicos diretos:

- `aceitarControlesNativos`, `aceitarGiroModular`, `moverNaDirecaoDoRig`
- `entradaModularDireta` (bypass de zona morta/confirmação duplicadas)
- `rampaAceleracao` / `rampaDesaceleracao`

---

## 5. Modos de controle e orquestração

### 5.1 VR_Cros

`VR_Cros/.../Controle/GerenciadorModoControle.cs`

Modos: `Joystick`, `Emotiv` (imagética), `Imu` (só IMU), `Voz`.

Responsabilidades:

- liga/desliga adaptadores conforme modo;
- ativa/desativa roteador (`entradaModular.ativo = modular`);
- configura `DirectLocomotion` (controles nativos, giro modular, direção do rig);
- persiste preferência em `PlayerPrefs` (`VRCross.ModoControle`);
- expõe `AdaptadorImuAtual()` para o menu (estado de calibração).

`CadeiraRealControl` (modo `Imu`):

- assume o roteador via `usarEstadoExterno = true`;
- publica estado analógico já filtrado pela ponte (`Yaw -> Giro`, `Pitch -> Movimento.y`);
- fail-safe: zera estado se não houver pacote recente;
- restaura roteador ao sair do modo.

### 5.2 ExoWorld

`ExoWorld/Assets/Scripts/Input/ControleExo.cs`

Cria em runtime (`RuntimeInitializeOnLoadMethod`) o `ControleExo`, que instancia
roteador, `AdaptadorVozUdp`, `AdaptadorImuUdp` e `CalibradorImuRemoto`, e
seleciona perfis dinâmicos (`CriarPerfilVoz`, `CriarPerfilImu`).

Modos: `Joystick`, `Voz`, `Emotiv`.

---

## 6. Comunicação de rede

### 6.1 Transporte e portas

| Porta | Direção | Uso |
|---|---|---|
| 5005 | Python → Unity | IMU modo imagética (yaw analógico com zona neutra) |
| 5007 | Python → Unity | IMU modo "só IMU" (WSAD digital -1/0/+1) |
| 5006 | Python → Unity | Voz (comandos) |
| 5008 | Unity → Python | Comandos de calibração/heartbeat (`calibrar`, `estado`) e resposta de status |

A ponte envia para 5005 e 5007 simultaneamente (`portas_udp`), para que o modo
"IMU da cabeça" não fique mudo quando a ponte roda com porta padrão 5005.

### 6.2 Pacote IMU (UDP, JSON)

Enviado por `UdpBridge.send` (Python) e consumido por `AdaptadorImuUdp`.

```json
{
  "v": 4,
  "seq": 123,
  "t": 1700000000.0,
  "device": "insight",
  "source": "imagery",
  "act": "neutral",
  "pow": 0.0,
  "forward": false,
  "turn": 0.0,
  "yaw": 0.12,
  "pitch": 0.0,
  "roll": -0.05,
  "headVivo": true,
  "vivo": true,
  "quality": 1.0,
  "calibAtiva": false,
  "calibOk": true,
  "calibFase": "",
  "calibInstrucao": "",
  "calibTempo": "",
  "calibMensagem": "",
  "focus": 0.8,
  "gateOpen": true
}
```

Campos relevantes:

- `v`: versão do protocolo (mínimo 3; 4 para sinais de cabeça/foco).
- `seq`: sequência monotônica; adaptador descarta pacotes fora de ordem
  (`seq <= ultimoSeq`), exceto reinício (`seq <= 1` ou `seq < ultimoSeq - 100`).
- `forward`/`turn`: imagética (movimento e giro).
- `yaw`/`pitch`/`roll`: orientação da cabeça normalizada (-1..1).
- `headVivo`: cabeça calibrada e viva.
- `vivo`: sinal de imagética válido.
- `focus`/`gateOpen`: trava de segurança por foco.
- campos `calib*`: estado de calibração espelhado para o menu in-game.

### 6.3 Pacote voz (UDP, JSON)

Consumido por `AdaptadorVozUdp`.

```json
{
  "v": 4,
  "seq": 10,
  "forward": true,
  "backward": false,
  "turn": 0.0,
  "iniciar": false,
  "parar": false,
  "vivo": true
}
```

### 6.4 Comando e calibração (porta 5008)

Unity → Python (`CalibradorImuRemoto`):

- `{"cmd":"calibrar"}` — inicia calibração guiada.
- `{"cmd":"estado"}` — heartbeat; mantém status visível em qualquer modo.

Python → Unity (resposta `status`):

```json
{
  "tipo": "status",
  "ponte": true,
  "calibAtiva": false,
  "calibOk": true,
  "calibFase": "",
  "calibInstrucao": "",
  "calibTempo": "",
  "calibMensagem": "",
  "cabecaConectada": true,
  "somenteMot": false,
  "udpPort": 5005,
  "cmdPort": 5008,
  "mensagemPonte": "Ponte ativa."
}
```

O heartbeat é enviado periodicamente (1 s normal, 0.25 s durante calibração) e
a ponte é considerada offline se não responder em 3 s.

### 6.5 Freshness e watchdog

- `AdaptadorImuUdp.timeout` (0.6 s) e `AdaptadorVozUdp.timeout` (0.6 s):
  sem pacote recente, sinais são zerados (`frente=false`, `giro=0`, etc.).
- `Recebendo`/`Vivo` expõem o estado de freshness.
- `CadeiraRealControl` também verifica `atual.Vivo` e zera o estado.
- Python: `STALE_S = 3.0` para considerar headset sem dados.

---

## 7. Ponte Python (EMOTIV)

Arquivo principal: `ExoWorld/Bridge/emotiv_imagery_to_unity.py`
(wrappers: `emotiv_imu_to_unity.py` com `--somente-mot`).

### 7.1 Fluxo

1. Conexão WebSocket ao Cortex (`wss://localhost:6868`).
2. `getUserLogin` → `hasAccessRight`/`requestAccess` → `authorize`.
3. `queryHeadsets` / `controlDevice connect`.
4. Carrega perfil de imagética (`PERFIL_MC = "christian"`) quando não
   `somente_mot`.
5. `createSession` + `subscribe` aos streams.
6. Loop de leitura: processa mensagens `met`, `com`, `mot`, publica via
   `UdpBridge`, envia diagnóstico.

### 7.2 Streams

| Stream | Conteúdo | Uso |
|---|---|---|
| `met` | foco/atenção (`attention`, `eng`, ...) | trava de segurança (`FocusGate`) |
| `mot` | quaternion, ACC, GYRO, MAG (IMU) | orientação da cabeça, filtro de direção |
| `com` | imagética (`push`/`neutral`, `pow`) | comando de movimento no modo imagética |

Modo `somente_mot`: inscreve apenas `met` + `mot` (sem `com` nem perfil).

### 7.3 Calibração da IMU

Calibração guiada em 6 fases (postura neutra, direita, esquerda, cima, baixo,
inclinção). Gera:

- `qcal`: quaternion de referência;
- `mapa`: mapeamento de eixos;
- `tilt`: calibração por gravidade (para o modo "só IMU");
- `sinais`: sinais de eixo (+1/-1).

Persistida em `calibracao_imu.json`. Compartilhada entre execuções.

Compensação de deriva: snap inicial após ~2 s de estabilidade, depois EMA lenta
(`tau ~30 s`). Botão "Recentrar" força snap imediato.

### 7.4 Filtro analógico (modo "só IMU")

`FiltroDirecao` (Python, portado de `controle_imu.py`):

- entrada: pitch/roll em graus (via `insight_tilt.angulos_por_calib`);
- mediana das últimas N amostras (tremor);
- histerese: entra em `libera` (15°), solta abaixo de `solta` (9°);
- `dwell` (0.12 s) evita pico isolado;
- `margem` (5°) evita oscilação entre eixos;
- parada imediata (sem dwell);
- velocidade proporcional ao ângulo entre `libera` e `max_ang` (35°);
- só o eixo dominante ativo.

Saída: `(pitch_cmd, turn_cmd)` em -1..1, enviada no campo `turn`/`yaw` do
pacote (porta 5007) e consumida por `CadeiraRealControl` sem filtro duplicado.

### 7.5 UdpBridge (dual-port)

`UdpBridge.send` monta o pacote uma vez e envia para todas as portas. A porta
principal (5005) recebe yaw analógico com zona neutra; as demais (5007)
recebem WSAD digital. Imagética não depende da IMU/calibração.

---

## 8. Fail-safe e segurança

- `entradaModular` vazio por padrão → jogo inalterado.
- Adaptadores `ativo = false` por padrão → não abrem socket nem produzem
  comando.
- Teclado/XR têm prioridade sobre entrada modular.
- Watchdog zera sinais quando a ponte para de enviar.
- `CadeiraRealControl` zera estado se não houver pacote recente.
- Trava de foco (`gateOpen`): sem foco, nenhum sinal é publicado.
- Movimento continua passando por `MoveWithInput` (deadzone, histerese,
  suavização, bloqueio do cone).
- Cronômetro do VR_Cros continua começando na 2ª passagem; regra do cone não
  alterada.

---

## 9. Extensão: novo dispositivo

1. Criar classe implementando `IDispositivoEntrada`.
2. Publicar `SinalEntrada` com `Origem` = id do dispositivo e `Nome` de sinal
   coerente com o perfil.
3. Adicionar o componente ao GameObject `EntradaModular` e à lista
   `RoteadorEntrada.dispositivos`.
4. Criar/editar `PerfilEntrada` com mapeamentos `origem + sinal -> acao`.
5. Ligar `ativo` do adaptador e do roteador.

Para dispositivo serial/USB/voz via ponte: implementar adaptador UDP genérico
que converta o JSON da ponte em `SinalEntrada`, reutilizando `AdaptadorImuUdp`
ou `AdaptadorVozUdp` como template.

---

## 10. Mapa de arquivos

```
Shared/com.seriusgames.entrada/
  package.json
  Runtime/
    IDispositivoEntrada.cs
    SinalEntrada.cs
    AcaoEntrada.cs
    EstadoControle.cs
    PerfilEntrada.cs
    RoteadorEntrada.cs
    Adaptadores/AdaptadorImuUdp.cs
  Editor/
    CriarPerfilEntrada.cs
    VerificacaoEntradaModular.cs

ExoWorld/Assets/Scripts/
  Input/ControleExo.cs
  Input/AdaptadorVozUdp.cs
  XR/DirectLocomotion.cs

VR_Cros/Assets/VR_Cross/
  Scripts/Controle/
    GerenciadorModoControle.cs
    CadeiraRealControl.cs
    CalibradorImuRemoto.cs
    AdaptadorJoystick.cs
    AdaptadorVozUdp.cs
  Editor/
    ConfigurarControleCompleto.cs

ExoWorld/Bridge/
  emotiv_imagery_to_unity.py
  emotiv_imu_to_unity.py
  ponte_voz.py
  imu_head.py
  insight_tilt.py
```

---

## 11. Tabela de portas e identificadores

| Identificador | Tipo | Valor |
|---|---|---|
| `IMU` / `EMOTIV` | origem (perfil) | adaptador IMU |
| `Voz` | origem (perfil) | adaptador de voz |
| `Joystick` | origem (perfil) | adaptador joystick |
| `MovimentoY`, `Giro` | ação | movimento/giro |
| `Iniciar`, `Parar`, `Confirmar` | ação | comandos discretos |
| `forward`, `turn`, `yaw`, `pitch`, `roll` | sinal IMU | — |
| `forward`, `backward`, `turn`, `iniciar`, `parar` | sinal voz | — |
| `axisY`, `axisX`, `iniciar`, `parar` | sinal joystick | — |
| 5005 | porta UDP | IMU imagética |
| 5006 | porta UDP | voz |
| 5007 | porta UDP | IMU "só IMU" |
| 5008 | porta UDP | comando/calibração |

---

## 12. Referências de código

- `Shared/com.seriusgames.entrada/Runtime/RoteadorEntrada.cs` — roteador.
- `Shared/com.seriusgames.entrada/Runtime/PerfilEntrada.cs` — perfil.
- `Shared/com.seriusgames.entrada/Runtime/Adaptadores/AdaptadorImuUdp.cs` — IMU.
- `ExoWorld/Assets/Scripts/Input/AdaptadorVozUdp.cs` — voz.
- `VR_Cros/Assets/VR_Cross/Scripts/Controle/AdaptadorJoystick.cs` — joystick.
- `ExoWorld/Assets/Scripts/XR/DirectLocomotion.cs` — consumo de estado.
- `VR_Cros/Assets/VR_Cross/Scripts/Controle/GerenciadorModoControle.cs` — orquestração.
- `VR_Cros/Assets/VR_Cross/Scripts/Controle/CadeiraRealControl.cs` — estado externo.
- `VR_Cros/Assets/VR_Cross/Scripts/Controle/CalibradorImuRemoto.cs` — calibração.
- `ExoWorld/Bridge/emotiv_imagery_to_unity.py` — ponte EMOTIV.
