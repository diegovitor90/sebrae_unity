# O que a revisão encontrou no projeto (explicado de forma simples)

Fizemos uma revisão completa do projeto **Missão Estágio — Sebrae Lab VR**. Lemos o código, rodamos o projeto no Unity e usamos os testes automáticos que o próprio projeto já tem.

Resumo em uma frase: **o jogo está bem montado, mas tinha 3 problemas, e os 3 foram corrigidos. Ainda falta testar no óculos (Quest).**

---

## Antes de começar: 3 palavras que vão aparecer

- **Branch:** uma "cópia paralela" do projeto no Git. Você mexe nela sem estragar a versão principal (`main`).
- **Commit:** um "ponto de salvamento" no Git, com a descrição do que mudou.
- **Verificador:** um script que joga o jogo sozinho e confere se tudo funciona. O projeto já tinha vários (menu **Sebrae Lab → Verificação**).

---

## O que estava funcionando bem ✅

| O que testamos | Resultado |
|---|---|
| Textos e placas aparecendo **através das paredes** | Não acontece. O verificador olhou as placas em 432 situações diferentes, com uma parede no meio, e nenhuma vazou |
| Jogador tentar **pular a conversa com o gerente** | Não consegue. Sem falar com o gerente, nada avança |
| Fazer as **atividades fora de ordem** (café antes do mural, livro antes do café...) | Não conta. O jogo avisa na placa o que precisa ser feito antes |
| **Fachada** sempre fechada | OK |
| **Porta dos fundos** só abre no final | OK, só depois dos 6 itens organizados |

---

## Problema 1: objetos perdidos travavam o jogo 🔴

**O que acontecia:**
Na área de organização, nos fundos do prédio, o jogador precisa guardar 6 itens (2 livros, 2 cadeiras e 2 notebooks). Se ele deixasse um livro cair no chão, atrás de um móvel ou em cima de um armário, o livro **ficava lá para sempre**.

Sem esse livro, a tarefa nunca terminava. E o botão "Recomeçar o dia" fica na sala de descompressão, que **só abre quando a tarefa termina**. Resultado: o jogador ficava preso e precisava fechar o jogo.

> É como um jogo de tabuleiro em que uma peça cai embaixo do sofá e não dá para continuar a partida.

**Por que acontecia:**
O código só devolvia o objeto se ele caísse **através do chão** (abaixo de −1 metro). Cair **no** chão não contava.

**O que foi feito:**
Agora, se um objeto fica **6 segundos parado** num lugar ruim, ele volta sozinho para onde começou e a placa avisa: *"Livro voltou ao lugar de origem"*. Lugar ruim é:
- no chão (mais de 20 cm abaixo de onde ele começou);
- alto demais (acima de 2,3 m);
- fora do prédio.

Objetos que estão **na mão** do jogador ou **já entregues** não são mexidos.

📁 Arquivo: `Assets/SebraeLab/Scripts/Missions/InternshipDay.cs` (função `Grab`)
🧪 Testado: sim, com um teste novo no verificador "Trilha no prédio". Passou.

---

## Problema 2: os controles não apareciam no XR Simulator 🟠

**O que acontecia:**
O **XR Device Simulator** serve para testar o jogo VR no computador, sem o óculos, com controles virtuais na tela. Na cena da missão, os controles **nunca apareciam**, mesmo ligando o simulador.

**Por que acontecia:**
Quando o jogo começa no Unity, o script `ManagerMission` **sempre** liga o "modo PC" (andar com WASD e mouse). Para isso, ele **desliga o jogador VR e o simulador**.

Ou seja, o simulador era ligado e, logo depois, desligado pelo próprio jogo.

> É como acender a luz e alguém apagar o interruptor logo em seguida, sem você ver.

**O que foi feito:**
Criamos uma opção no menu: **Sebrae Lab → 5 - Testar com XR Device Simulator**.
- **Marcado:** o Play usa o simulador VR, com os controles virtuais.
- **Desmarcado:** o Play usa o modo PC de antes (WASD e mouse). Este é o padrão, então nada muda para quem não mexer.

📁 Arquivos: `ManagerMission.cs` e o novo `Editor/Setup/ModoSimuladorXR.cs`
🧪 Testado: **ainda não com o simulador aberto**. Alguém da equipe precisa testar (passo a passo no final).

---

## Problema 3: abrir o projeto "sujava" o Git de todo mundo 🟠

**O que acontecia:**
Ao clonar o projeto e abrir no Unity, apareciam **arquivos modificados que ninguém mexeu**: materiais (`Paredes.mat`, `Vidro.mat`), imagens de prévia e até as configurações do projeto (`ProjectSettings.asset`).

Isso é perigoso: alguém pode fazer commit dessas mudanças sem perceber. Uma delas, inclusive, **remove as configurações de XR** da lista de arquivos que o jogo carrega ao iniciar.

**Por que acontecia:**
Dois scripts (`EnvironmentSetup` e `VRProjectSetup`) rodam **sozinhos** quando o Unity abre. Eles deveriam rodar só uma vez e, para saber se já rodaram, procuram um "arquivo-marcador".

Só que esses marcadores **não vão para o Git** (estão no `.gitignore`). Então, em todo computador novo, os scripts acham que nunca rodaram e **refazem tudo**.

> É como um recado "já limpei a cozinha" que fica só na sua geladeira. Na casa de cada colega, alguém limpa a cozinha de novo e muda as coisas de lugar.

**O que foi feito:**
Agora os scripts só rodam sozinhos se a **cena ainda não existe** (é a mesma regra que outro script do projeto, `ManagerMissionSetup`, já usava). Se precisar refazer, use o menu do Sebrae Lab.

📁 Arquivos: `Editor/Setup/EnvironmentSetup.cs` e `Editor/Setup/VRProjectSetup.cs`

---

## ⚠️ Um ponto para a equipe decidir

O plano dizia: *"o anexo definitivo da descompressão fica para a Etapa 3; nesta etapa, ela é provisória"*.

Mas o anexo **já está no `main`**: ele entrou no Pull Request #12. Ele funciona e passou nos testes, mas **não é provisório**. A equipe precisa decidir:
- **Opção A:** o anexo entra nesta entrega (mais simples, já está pronto).
- **Opção B:** a entrega sai de uma versão anterior, sem o anexo.

---

## 📋 O que cada pessoa da equipe precisa fazer

**1. Atualizar o projeto no seu computador**

Algumas cópias locais estão **muito atrasadas**: uma delas está 32 commits atrás. No terminal, dentro da pasta do projeto:

```
git status
```

Se aparecerem `Paredes.mat`, `Vidro.mat`, `Previews/*.png` ou `ProjectSettings.asset` modificados **e você não mexeu neles**, descarte:

```
git restore Assets/SebraeLab/Environment/Materials/Paredes.mat Assets/SebraeLab/Environment/Materials/Vidro.mat Previews ProjectSettings/ProjectSettings.asset
```

Depois atualize:

```
git pull
```

**2. Testar o simulador (5 minutos)**
1. Abra a cena: **Sebrae Lab → Missao 01 → 2 - Abrir missao do gerente**.
2. Marque **Sebrae Lab → 5 - Testar com XR Device Simulator**.
3. Dê **Play**. O esperado é ver os **dois controles** e conseguir apertar o botão do gerente com o gatilho.
4. Desmarque o menu e dê Play de novo: deve voltar o modo WASD.

**3. Testar o objeto perdido (2 minutos)**
Pegue um livro, solte no chão do corredor e espere uns 6 segundos. Ele deve voltar para a mesa e a placa deve avisar.

**4. Testar no Quest (o mais importante que falta)**
- [ ] O jogo abre e os dois controles funcionam.
- [ ] O jogo roda liso, sem travar (principalmente no corredor e na sala de descompressão).
- [ ] As placas dão para ler a 1–2 metros de distância.
- [ ] Teletransporte e giro não causam enjoo.
- [ ] Dá para terminar a missão inteira, do gerente até a descompressão.
- [ ] Alguém que **nunca jogou** consegue jogar sem ajuda.

Anote o resultado usando o modelo em `docs/TESTES.md`.

---

## 💡 O que dá para aprender com isso

1. **Testar o caminho errado, não só o certo.** O jogo funcionava quando tudo dava certo. O problema 1 só aparece quando o jogador faz algo inesperado, como derrubar um objeto.
2. **"Funciona no meu computador" não basta.** O problema 3 só aparece num computador novo. Testar num clone limpo revela isso.
3. **Um teste que passou não prova tudo.** Os testes passam no Unity, mas nada substitui jogar no óculos de verdade.
4. **Ler o `git status` antes de cada commit.** Se apareceu um arquivo que você não mexeu, pergunte antes de commitar.

---

*Detalhes técnicos completos: `docs/AUDITORIA_2026-12-03.md`. Branch: `qa/auditoria-etapa-atual`.*
