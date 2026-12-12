# Estrutura do projeto ExoWorld

Organização das pastas em `Assets/`:

- `Audio/`: trilhas, efeitos sonoros e recursos de áudio do jogo.
- `Coin/`: prefab e recursos do sistema de moedas (gerado pelas ferramentas de Editor).
- `Editor/`: ferramentas de Editor (criação de conteúdo e inicialização da cena).
- `Environment/`: ambiente/pista gerado pelas ferramentas de Editor.
- `Models/`: modelos 3D do projeto (obstáculos, rampas etc.).
- `Prefabs/`: prefabs reutilizáveis do projeto.
- `Resources/CadeiraC400/`: modelo, prefab e áudio da cadeira C400 (carregados em runtime).
- `Scenes/`: cenas do jogo. Cena principal: `SampleScene.unity` (fase da pista).
- `Scripts/`: código do jogo, separado por responsabilidade:
  - `Gameplay/`: moedas, recompensas, pista, ciclo dia/noite, passos etc.
  - `Input/`: entrada EEG/UDP.
  - `UI/`: menu, HUD e feedback visual.
  - `XR/`: locomotion, câmera e utilitários de XR.
- `Settings/`: configurações de render pipeline e presets do projeto.
- `ThirdParty/`: pacotes/assets de terceiros (céu, vegetação, sons, modelos etc.).
- `UI/`: texturas e recursos de interface.
- `XR/`, `XRI/`, `Samples/`, `VRTemplateAssets/`, `TextMesh Pro/`: configurações e recursos dos pacotes Unity/XR (manter nos locais padrão).

Fora de `Assets/`:

- `Bridge/`: scripts Python de integração EEG/IMU.
- `ProjectSettings/`, `Packages/`: configuração do projeto Unity.
- `Library/`, `Logs/`, `UserSettings/`: arquivos locais gerados pelo Unity (não versionar/organizar manualmente).
