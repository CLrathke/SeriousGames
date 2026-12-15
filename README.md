# SeriusGames — introdução

Este repositório reúne os **dois projetos Unity** para aplicação em ambientes reais voltados a reabilitação.

## Resumo rápido

| Pasta | Nome amigável | O que é | Cena principal | Versão do Unity |
|---|---|---|---|--
| `VR_Cros/` | **VR Cros** | Cadeira C400
| `ExoWorld/` | **ExoWorld XR** | Caminhada/Cadeira C400


---

## 1. VR_Cros — a corrida no corredor

Com modelo simulado da cadeira C400, o objetivo e seguir a linha traçada no menor tempo possível e melhor precisão. O ambiente e uma replica dos corredores do departamento de elétrica da USP.

### Como funciona
1. Ao abrir a cena, **o jogo já começa ativo** — não existe menu.
2. A faixa branca fica em `z = 1,00`, bem à frente da cadeira.
3. A **faixa guia amarela contínua** ("pirulito", `0,14 m` de largura, `13,26 m` de linha pintada / `15,86 m` ida+volta) sai de `z = 1,00`, contorna o cone em `z = 6,00` com raio de `1,33 m` (folga livre `1,02 m`) e retorna ao início.
4. A **1ª passagem para frente** pela faixa branca inicia a contagem, com um beep leve.
5. Contorne o cone mantendo a faixa amarela centrada entre as duas rodas traseiras e **cruze a faixa branca de volta**: o tempo para e é salvo junto com a nota de controle (0–100), o desvio e o equilíbrio entre as rodas.
6. O resultado aparece **somente depois** de concluir e **fica na tela até você começar outra contagem**. Assim você consegue voltar ao ponto de partida e ainda ver o tempo e o controle.

## 2. ExoWorld XR — 

Uma simulação de ambiente em natureza realista para caminhada/reabilitação,mantendo aspecto de reabilitação com pista atlética e desafios para controle motor durante a caminhada. Para aumentar o engajamento do participante foi embutida gameficação com moedas recompensando a busca por mais.


## Entrada modular (Fase 1)

Os dois projetos agora compartilham o pacote `Shared/com.seriusgames.entrada`.
Ele permite ligar **IMU**, e nas próximas fases **voz** e **joystick serial/USB**,
sem editar o código do jogo.

- Dispositivos publicam sinais neutros (`Origem`, `Nome`, `Valor`).
- Um asset `PerfilEntrada` diz o que cada sinal faz (`MovimentoY`, `Giro`, `Iniciar`...).
- Um `RoteadorEntrada` por cena aplica o perfil e entrega o estado ao
  `DirectLocomotion` pelo novo campo **Entrada Modular**.
- Tudo vem **desligado por padrão**: se o campo estiver vazio, o jogo se
  comporta exatamente como antes.
- Teclado/XR continuam com prioridade; o cronômetro do VR_Cros começa na
  1ª passagem para frente e encerra ao retornar.

Como configurar: `Shared/com.seriusgames.entrada/README.md`.

Atalho no VR_Cros: prefab pronto em
`Assets/VR_Cross/Prefabs/EntradaModular.prefab`.

Explicação visual completa: `MODULARIDADE.md`.---

## Arquivos grandes (importante)

As texturas 4K, FBX, HDRIs e arquivos `.asset` grandes estão no **Git LFS**. Se você clonar sem o LFS, esses arquivos aparecem como pequenos arquivos de texto (ponteiros) e o Unity não consegue usá-los.

Se isso acontecer:
```bash
git lfs install
git lfs pull
```

---

