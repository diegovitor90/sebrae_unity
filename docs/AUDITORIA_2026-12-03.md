# Auditoria de qualidade — etapa atual (03/12/2026)

Branch auditada: `origin/main` em `169d747` (merge do PR #12, `feature/anexo-da-descompressao`).
Branch de correções: `qa/auditoria-etapa-atual`. Unity 6000.0.83f1, Windows, sem headset conectado.

## 1. Resumo executivo

O fluxo da missão está bem protegido contra ordem errada. A verificação automática `TrilhaCheck` passou inteira, antes e depois das correções. Foram encontrados e corrigidos três problemas:

1. **Objetos perdidos travavam a missão.** Só voltavam se caíssem abaixo de −1 m. Um livro ou notebook no chão, atrás de um móvel, alto demais ou fora do prédio ficava perdido, e a organização exige os seis itens. O único "Recomeçar o dia" fica no anexo, que só abre depois da organização.
2. **O XR Device Simulator não funcionava na cena da missão.** No editor, `ManagerMission.Start` sempre cria o jogador PC, que desliga o rig VR **e** o simulador. Com isso, os controles simulados nunca apareciam, mesmo com "4 - Alternar simulador PC" ligado.
3. **Todo clone novo sujava o Git.** `EnvironmentSetup` e `VRProjectSetup` rodam sozinhos quando faltam marcadores que ficam fora do Git (`Logs/…`, `vr-scene-v2.txt`). Eles reabrem cenas e regravam materiais, prévias e `ProjectSettings`. A cópia local em `Documents/sebrae_unity` tem exatamente essas alterações espúrias.

**A etapa não está validada no Quest.** Nenhum teste foi executado em headset, e desempenho, conforto e legibilidade continuam pendentes (seção 6).

## 2. Divergência de escopo — decidir com a equipe

O plano diz que o **anexo definitivo é da Etapa 3** e que, nesta etapa, a descompressão é provisória. Porém o `main` **já contém o anexo** (PR #12: `Leva a descompressão para um anexo a leste dos fundos`, `PlantaDaTrilha` com a seção "Anexo da descompressão (Etapa 3)"). Os portões batem com o plano: a fachada fica fechada e a porta de vidro dos fundos só abre ao concluir os seis itens. Mas o anexo já não é provisório. Falta definir se o PR #12 entra nesta entrega ou se a entrega deve sair de um commit anterior (`c7d0f2c`).

## 3. Estado das branches

| Item | Situação |
| --- | --- |
| `main` local (`Documents/sebrae_unity`) | **32 commits atrás** do `origin/main` (parado em `5dda8bf`, PR #8), com 4 arquivos modificados não commitados |
| `origin/main` | Contém todas as branches de feature da equipe, exceto `integracao/contribuicoes-gilberto` (2 commits de 19/10, substituídos depois) |
| Modificações locais não commitadas | `Paredes.mat` (arredondamento), prévias PNG e `ProjectSettings` (`preloadedAssets` vazio: remove `XRGeneralSettings` e `OpenXR Package Settings`). **Não commitar**: vêm do problema 3 e de builds |
| Remoto `upstream` (Nybly/sebrae_unity) | Desatualizado (19/10) |

## 4. Matriz dos pontos da transcrição

| Ponto | Situação | Evidência |
| --- | --- | --- |
| Textos dentro das caixas e não atravessando paredes | **Implementado** (editor) | Seção "Painéis e paredes": 432 casos de parede opaca, 48 de 52 painéis cobertos, 0 vazamentos; controle negativo com ZTest Always detectado. Visíveis através de vidro (35), o que é esperado |
| XR Simulator e controles | **Corrigido, falta teste manual** | Causa encontrada no código; novo menu **Sebrae Lab → 5 - Testar com XR Device Simulator**. O Play com simulador **não** foi exercitado aqui |
| Objetos no chão ou inacessíveis recuperáveis | **Corrigido e testado** | Nova seção "Objetos perdidos voltam sem recomeçar": 5/5 OK |
| Pular a conversa com o gerente / fora de ordem | **Implementado** | Seção "Fora de ordem": todas as verificações OK (café, livro, cadeira, notebook, Sala 2, mural, porta dos fundos) |
| Fachada fechada; porta dos fundos abre ao concluir | **Implementado** | Seções "Abertura" e "Porta dos fundos" OK |
| Desempenho, leitura e conforto no Quest | **Não executado** | Requer headset (roteiro na seção 7) |
| Branch com as últimas alterações | **Verificado** | Seção 3 |

## 5. Correções (branch `qa/auditoria-etapa-atual`)

| Arquivo | Mudança |
| --- | --- |
| `Scripts/Missions/InternshipDay.cs` | `Grab()` devolve à origem, após 6 s parado, um objeto solto que está 20 cm abaixo da origem (chão, atrás de móvel), acima de 2,3 m ou fora do prédio/anexo, e avisa na placa. Não mexe em objeto na mão, entregue ou desligado pela etapa. A bola de boliche fica fora dessa regra |
| `Scripts/Missions/ManagerMission.cs` | No editor, com o modo simulador ligado, mantém o rig VR e liga o XR Device Simulator em vez do jogador PC. Sem o modo, nada muda (padrão) |
| `Editor/Setup/ModoSimuladorXR.cs` (novo) | Menu com marca **Sebrae Lab → 5 - Testar com XR Device Simulator** (EditorPrefs, por computador, fora da build) |
| `Editor/Setup/EnvironmentSetup.cs`, `VRProjectSetup.cs` | Rodam sozinhos só se a cena não existe. Para refazer, use o menu |
| `Editor/Validation/TrilhaCheck.cs` | Nova seção "Objetos perdidos voltam sem recomeçar" |

## 6. Riscos pendentes, por prioridade

| # | Risco | Gravidade | Probabilidade | Ação |
| --- | --- | --- | --- | --- |
| 1 | Nada validado no Quest (FPS, conforto, legibilidade, controles reais) | Alta | Certa até testar | Roteiro da seção 7 |
| 2 | Escopo do anexo (seção 2) | Alta | — | Decisão da equipe |
| 3 | Cópias locais atrasadas ou sujas (problema 3) | Média | Alta | Cada pessoa: `git fetch` + `git pull` e descartar `Paredes.mat`, `Vidro.mat`, prévias e `ProjectSettings` espúrios |
| 4 | Objeto preso **dentro** de parede/móvel na altura normal não é detectado | Baixa | Baixa | Observar no teste; se ocorrer, adicionar botão "Devolver objetos" |
| 5 | Sombras rígidas ligadas no perfil Android (Medium: sombras 1, MSAA 4x, 1 luz por pixel) e 7 luzes no anexo | Média | Média | Medir no Quest; se faltar FPS, desligar sombras |
| 6 | Unity 6000.0.83f1 × roteiro acadêmico (6.3 LTS) | Média | — | Confirmar com a disciplina (já no README) |
| 7 | Verificadores não rodam em CI; dependem de alguém abrir o editor | Média | Alta | Rodar em batch (seção 8) antes de cada merge |

## 7. Roteiro de teste manual

**XR Simulator (editor):**
1. Abra a missão (**Sebrae Lab → Missao 01 → 2**), marque **Sebrae Lab → 5 - Testar com XR Device Simulator** e dê Play.
2. Esperado: Console com `SEBRAE_SIMULADOR ligado`; dois controles visíveis; raio aparece; gatilho aciona o botão do gerente.
3. Desmarque o menu e dê Play: deve voltar o jogador PC (WASD).

**Objetos perdidos (editor ou Quest):** jogue um livro no chão do corredor e espere cerca de 6 s; ele volta à mesa e a placa avisa. Repita com um notebook atrás da estante.

**Quest (anotar dispositivo, commit e APK):**
- [ ] Instala e abre; cabeça e dois controles rastreados.
- [ ] FPS estável em 72 Hz (OVR Metrics Tool), sobretudo no corredor com placas e no anexo com as luzes.
- [ ] Placas legíveis a 1–2 m sem inclinar a cabeça; nenhum texto atravessando parede.
- [ ] Teletransporte e giro sem desconforto; ninguém atravessa a fachada nem as frestas dos fundos.
- [ ] Missão completa, incluindo jogar um item no chão e vê-lo voltar.
- [ ] Sessão com alguém que não conhece os controles.

## 8. Testes

| Teste | Antes | Depois |
| --- | --- | --- |
| Compilação (batch) | OK, 0 erros | OK, 0 erros |
| `TrilhaCheck` completo em batch (`Logs/trilha-check.request` com `sair`) | 1ª execução não concluiu: o setup automático trocou a cena aberta (problema 3) | **RESULTADO: OK** (todas as seções) |
| Recuperação de objetos | Não existia | 5/5 OK |
| Play com o XR Device Simulator | — | **Não executado** (exige editor com janela) |
| Placas, Boliche, Arco, Navegação, Missão 01 (outros verificadores) | Não executados nesta auditoria | Não executados |
| Quest | Não executado | Não executado |

Para repetir: `Unity.exe -batchmode -projectPath <pasta>` com `Logs/trilha-check.request` contendo `sair`; o resultado sai em `Logs/trilha-check.txt`.

## 9. Checklist antes de apresentar a etapa

- [ ] Equipe decidiu o escopo do anexo (seção 2).
- [ ] Todos com `main` atualizado e sem alterações espúrias.
- [ ] Este PR revisado e mesclado.
- [ ] `TrilhaCheck` e os demais verificadores OK no commit da entrega.
- [ ] Roteiro do XR Simulator executado.
- [ ] Roteiro do Quest executado e resultado registrado (modelo em `docs/TESTES.md`).
- [ ] APK gerado a partir do commit verificado.
