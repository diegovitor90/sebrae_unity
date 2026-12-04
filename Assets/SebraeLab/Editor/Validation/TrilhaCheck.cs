using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SebraeLab.Missions;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Verificação em Play da trilha dentro do prédio. Pedido: Logs/trilha-check.request (conteúdo "sair" fecha o editor
    /// ao terminar) ou menu. Resultado: Logs/trilha-check.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class TrilhaCheck
    {
        const string Request = "Logs/trilha-check.request";
        const string Report = "Logs/trilha-check.txt";
        const string ExitKey = "TrilhaCheck.Exit";
        const string FiltroKey = "TrilhaCheck.Filtro";

        sealed class Relatorio
        {
            public readonly StringBuilder Texto = new StringBuilder();
            public int Falhas;
            public void Secao(string nome) => Texto.AppendLine().AppendLine("== " + nome);
            public void Check(bool ok, string m) { if (!ok) Falhas++; Texto.AppendLine((ok ? "OK    " : "FALHA ") + m); }
            public void Info(string m) => Texto.AppendLine("      " + m);
        }

        /// <summary>Seções, na ordem em que rodam. Cada tarefa do plano acrescenta as suas.</summary>
        static readonly Func<ManagerMission, Relatorio, IEnumerator>[] Passos = { Abertura, CaixaDeConversa, Interacao, Sala2, Predio, MuralECafe, Organizacao, Vestigios, Guia, Seta, ForaDeOrdem,
            PortaDosFundos, Caminhada, Descompressao, PaineisEParedes, Recuperacao, Simulador, Orcamento, Encaixe };

        static DateTime pedidoCancelado;

        static TrilhaCheck() { EditorApplication.update += Poll; }

        [MenuItem("Sebrae Lab/Verificação/Trilha no prédio")]
        static void Menu() { Directory.CreateDirectory("Logs"); File.WriteAllText(Request, ""); }

        static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    // O editor pode abrir sem cena (Untitled): abre a da missão antes de entrar em Play.
                    if (SceneManager.GetActiveScene().path != ManagerMissionSetup.MissionScene)
                    {
                        // OpenScene descarta alterações não salvas. Se a pessoa cancelar, o pedido fica no disco e só volta a
                        // perguntar quando o arquivo for regravado (o menu regrava), para o diálogo não reaparecer a cada tick.
                        if (!Application.isBatchMode)
                        {
                            var pedido = File.GetLastWriteTimeUtc(Request);
                            if (pedido == pedidoCancelado) return;
                            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                            {
                                pedidoCancelado = pedido;
                                Debug.LogWarning("Trilha no prédio adiada: a cena aberta tem alterações não salvas. Use o menu de novo para tentar outra vez.");
                                return;
                            }
                        }
                        EditorSceneManager.OpenScene(ManagerMissionSetup.MissionScene);
                    }
                    EditorApplication.EnterPlaymode();
                }
                return;
            }
            var mission = Object.FindFirstObjectByType<ManagerMission>();
            if (!mission || !mission.day) return;
            // Conteúdo do pedido: "sair" fecha o editor ao terminar; "sair:Sala2,Guia" também roda só esses passos.
            var pedidoTexto = File.ReadAllText(Request).Trim();
            SessionState.SetBool(ExitKey, pedidoTexto.StartsWith("sair"));
            SessionState.SetString(FiltroKey, pedidoTexto.Contains(":") ? pedidoTexto.Substring(pedidoTexto.IndexOf(':') + 1) : "");
            File.Delete(Request);
            mission.StartCoroutine(Run(mission));
        }

        static IEnumerator Run(ManagerMission mission)
        {
            var r = new Relatorio();
            bool concluiu = false;
            r.Texto.AppendLine("Trilha no prédio • " + DateTime.Now);
            try
            {
                foreach (var passo in Passos)
                {
                    var filtro = SessionState.GetString(FiltroKey, "");
                    if (filtro.Length > 0 && !filtro.Split(',').Contains(passo.Method.Name)) continue;
                    var e = passo(mission, r);
                    while (true)
                    {
                        bool continua;
                        try { continua = e.MoveNext(); }
                        catch (Exception erro) { r.Check(false, $"{passo.Method.Name} lançou {erro.GetType().Name}: {erro.Message}"); break; }
                        if (!continua) break;
                        yield return e.Current;
                    }
                }
                concluiu = true;
            }
            finally
            {
                if (!concluiu) r.Check(false, "execução interrompida por exceção; ver o Console");
                r.Texto.AppendLine().AppendLine(r.Falhas == 0 ? "RESULTADO: OK" : $"RESULTADO: FALHA ({r.Falhas})");
                Directory.CreateDirectory("Logs");
                File.WriteAllText(Report, r.Texto.ToString());
                Debug.Log("TrilhaCheck\n" + r.Texto);
                if (SessionState.GetBool(ExitKey, false)) EditorApplication.Exit(r.Falhas == 0 ? 0 : 1);
            }
        }

        // ------------------------------------------------------------------------------------------- Seções

        static IEnumerator Abertura(ManagerMission mission, Relatorio r)
        {
            r.Secao("Abertura");
            yield return null;
            var caixa = AcharObjeto("Conversa com o gerente");
            r.Check(Distancia2D(mission.manager.position, PlantaDaTrilha.Gerente) < .05f, $"gerente em {Fmt(mission.manager.position)}");
            r.Check(caixa && Vector3.Distance(caixa.position, PlantaDaTrilha.CaixaDeConversa) < .05f,
                $"caixa de conversa em {(caixa ? Fmt(caixa.position) : "lugar nenhum")}");
            var olho = PlantaDaTrilha.Nascimento + Vector3.up * 1.62f;
            var rigDeVR = AcharObjeto("Jogador VR - Recepcao");
            r.Check(rigDeVR && Mathf.Abs(Mathf.DeltaAngle(rigDeVR.eulerAngles.y, PlantaDaTrilha.GuinadaDoNascimento)) < 1f,
                $"quem nasce fica virado para o gerente (guinada {(rigDeVR ? rigDeVR.eulerAngles.y : float.NaN):0.#}°)");
            var olhar = Quaternion.Euler(0f, PlantaDaTrilha.GuinadaDoNascimento, 0f) * Vector3.forward;
            float aGerente = GuiaDaTrilha.AnguloHorizontal(olho, olhar, mission.manager.position);
            float aCaixa = caixa ? GuiaDaTrilha.AnguloHorizontal(olho, olhar, caixa.position) : 999f;
            r.Check(Mathf.Abs(aGerente) < 5f, $"o gerente fica no centro da visão de quem nasce ({aGerente:0}°)");
            r.Check(Mathf.Abs(aCaixa) < 40f && aCaixa > aGerente, $"a caixa de conversa fica à direita do gerente, no campo de visão ({aCaixa:0}°)");
            if (caixa)
            {
                var cantos = new Vector3[4];
                caixa.GetComponent<RectTransform>().GetWorldCorners(cantos);
                float folgaAngular = cantos.Min(c => Mathf.Abs(GuiaDaTrilha.AnguloHorizontal(olho, olhar, c) - aGerente));
                r.Check(folgaAngular > 8f, $"a caixa não cobre o gerente para quem nasce (borda a {folgaAngular:0}° dele)");
                var paraACaixa = Chao(caixa.position - PlantaDaTrilha.ParadaDoGerente).normalized;
                r.Check(Vector3.Dot(Chao(caixa.forward).normalized, paraACaixa) > .98f, "a caixa fica de frente para quem está na parada do gerente");
                var rt = caixa.GetComponent<RectTransform>();
                var meio = Vector3.Scale(rt.rect.size, caixa.lossyScale) / 2f;
                var tocados = Physics.OverlapBox(caixa.position, new Vector3(meio.x, meio.y, .05f), caixa.rotation, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(mission.playerRoot) && !c.transform.IsChildOf(caixa)).Select(c => c.name).Distinct().ToList();
                r.Check(tocados.Count == 0, tocados.Count == 0 ? "a caixa de conversa não encosta em móvel, vidro nem parede" : "a caixa de conversa encosta em: " + string.Join(", ", tocados));
            }
            var placaDoNome = AcharObjeto("Identificacao do gerente");
            r.Check(placaDoNome && Distancia2D(placaDoNome.position, mission.manager.position) < .03f
                && Vector3.Dot(Chao(placaDoNome.forward).normalized, Chao(placaDoNome.position - PlantaDaTrilha.ParadaDoGerente).normalized) > .98f,
                "a placa com o nome fica sobre o gerente, de frente para quem está na parada do gerente");

            bool bateu = Physics.Raycast(olho, Vector3.right, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore);
            r.Check(bateu && DaFachada(hit.collider), $"o raio para leste bate na parede transparente ({(bateu ? hit.collider.name : "nada")})");
            var mira = (new Vector3(11f, 0f, 9f) - olho).normalized;
            bool teleporte = Physics.Raycast(olho, mira, out var hitT, 15f, ~0, QueryTriggerInteraction.Ignore);
            r.Check(teleporte && DaFachada(hitT.collider), $"o raio de teletransporte para a praça para na parede ({(teleporte ? hitT.collider.name : "nada")})");
            foreach (var fora in new[] { new Vector3(12f, 0f, 7f), new Vector3(9f, 0f, 11f) })
                r.Check(!Caminho(mission, PlantaDaTrilha.Nascimento, fora, out _), $"a pé, não se chega da recepção a {Fmt(fora)}");
            var trechos = AcharObjeto(PlantaDaTrilha.NomeDaFachada);
            r.Check(trechos && trechos.GetComponentsInChildren<BoxCollider>().All(c => c.enabled && !c.isTrigger && !c.GetComponent<Renderer>()),
                "a parede da fachada só tem colisores, sem nada visível");

            // Gerente atrás da mesa da recepção, que volta ao lugar e ao ângulo do modelo original. A mesa é girada (cerca de 55°):
            // as medidas seguem o retângulo dela, não a caixa alinhada aos eixos, cujo lado cai na quina da mesa.
            var mesa = AcharObjeto(PlantaDaTrilha.NomeDaMesaDoGerente);
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(PlantaDaTrilha.ModeloDoPredio);
            var original = modelo ? modelo.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == PlantaDaTrilha.NomeDaMesaDoGerente) : null;
            var malhaDaMesa = original && original.GetComponent<MeshFilter>() ? original.GetComponent<MeshFilter>().sharedMesh : null;
            bool temMesa = RetanguloDaMesa(mesa, malhaDaMesa, out var centroDaMesa, out var comprido, out var fundo, out var meioComprido, out var meiaProfundidade);
            r.Check(temMesa && Distancia2D(centroDaMesa, PlantaDaTrilha.MesaDoGerente) < .03f,
                $"a mesa do gerente está em {(temMesa ? Fmt(centroDaMesa) : "lugar nenhum")}");
            r.Check(mesa && original && Quaternion.Angle(mesa.rotation, original.rotation) < .5f, "a mesa está no ângulo do modelo original");
            r.Check(temMesa && meioComprido > meiaProfundidade * 1.5f, $"a mesa mede {meioComprido * 2f:0.##} x {meiaProfundidade * 2f:0.##} m");
            // No tampo: embaixo dele a mesa é oca, e o colisor de malha só existe nas faces.
            var daMesa = mesa ? Physics.OverlapBox(centroDaMesa + Vector3.up * .71f, new Vector3(.3f, .04f, .3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => c.transform.IsChildOf(mesa) || c.transform == mesa).ToList() : new List<Collider>();
            r.Check(daMesa.Count > 0, "a mesa tem colisor (sem ele, a mesa não barra o andar: ponha um BoxCollider nela)");
            if (Vector3.Dot(fundo, Chao(PlantaDaTrilha.Nascimento) - centroDaMesa) > 0f) fundo = -fundo; // o fundo é o lado oposto a quem nasce
            float frenteDoNascimento = -Vector3.Dot(Chao(PlantaDaTrilha.Nascimento) - centroDaMesa, fundo) - meiaProfundidade;
            r.Check(temMesa && frenteDoNascimento > .3f, $"quem nasce fica diante da mesa, a {frenteDoNascimento:0.##} m da borda da frente");
            var relativo = Chao(mission.manager.position) - centroDaMesa;
            float desvio = Vector3.Dot(relativo, comprido);
            float atras = Vector3.Dot(relativo, fundo) - meiaProfundidade;
            r.Check(temMesa && Mathf.Abs(desvio) < .03f, $"o gerente fica no meio da mesa (desvio de {desvio * 100f:0} cm do centro)");
            r.Check(temMesa && atras > .3f && atras < .6f, $"o gerente fica {atras:0.##} m atrás da borda de trás da mesa (entre 0,3 e 0,6 m)");
            r.Check(Vector3.Dot(Chao(mission.manager.forward).normalized, -fundo) > .98f, "o gerente olha para a frente da mesa");
            var gerenteNoChao = Chao(mission.manager.position);
            var encostos = Physics.OverlapCapsule(gerenteNoChao + Vector3.up * .35f, gerenteNoChao + Vector3.up * 1.6f, .27f, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => !c.transform.IsChildOf(mission.manager) && !c.transform.IsChildOf(mission.playerRoot)).Select(c => c.name).Distinct().ToList();
            r.Check(encostos.Count == 0, encostos.Count == 0 ? "o gerente não encosta em mesa, vidro nem armário" : "o gerente encosta em: " + string.Join(", ", encostos));
            var outros = temMesa ? Physics.OverlapBox(centroDaMesa + Vector3.up * .15f, new Vector3(meioComprido, .1f, meiaProfundidade) * .95f,
                    Quaternion.LookRotation(fundo), ~0, QueryTriggerInteraction.Ignore)
                .Where(c => !c.transform.IsChildOf(mesa) && c.transform != mesa && !c.transform.IsChildOf(mission.playerRoot)).Select(c => c.name).Distinct().ToList() : new List<string>();
            r.Check(outros.Count == 0, outros.Count == 0 ? "a mesa não invade outro móvel" : "a mesa invade: " + string.Join(", ", outros));
            var cabecaDoJogador = mission.playerHead;
            var cabecaAntes = cabecaDoJogador.position;
            cabecaDoJogador.position = PlantaDaTrilha.ParadaDoGerente + Vector3.up * 1.62f;
            bool podeConversar = mission.CanConverse();
            cabecaDoJogador.position = cabecaAntes;
            r.Check(podeConversar, "parado na parada do gerente, diante da mesa, dá para conversar com o gerente (distância e linha de visão)");
            r.Check(Caminho(mission, PlantaDaTrilha.Nascimento, PlantaDaTrilha.ParadaDoGerente, out var ateOGerente), $"do nascimento à parada do gerente ({ateOGerente:0.#} m)");
            r.Check(Caminho(mission, PlantaDaTrilha.ParadaDoGerente, PlantaDaTrilha.ParadaDaPortaDaSala2, out var dali), $"do gerente à porta da Sala 2, contornando a mesa ({dali:0.#} m)");

            // Marcador no começo: sobre o gerente, com a etiqueta só quando ele está à vista. Aqui o estado é sempre FindManager.
            var marcador = AcharObjeto("Marcador do objetivo") ? AcharObjeto("Marcador do objetivo").GetComponent<MarcadorDoObjetivo>() : null;
            r.Check(marcador, "o marcador existe na abertura");
            if (!marcador) yield break;
            yield return null; yield return null;
            r.Check(Vector3.Distance(marcador.Ponto, PlantaDaTrilha.AlvoDoGerente) < .01f && marcador.Frase == "Falar com o gerente",
                $"abertura: marcador sobre o gerente ({marcador.Frase})");
            ColocarJogador(mission, PlantaDaTrilha.ParadaDoGerente); yield return new WaitForSeconds(.5f);
            r.Check(marcador.EtiquetaVisivel, "do ponto de conversa, o gerente está à vista: a etiqueta aparece");
            ColocarJogador(mission, new Vector3(-2.2f, 0f, -4.75f)); yield return new WaitForSeconds(.5f); // dentro da Sala 2, longe, com paredes no meio
            r.Check(!marcador.EtiquetaVisivel, "de dentro da Sala 2, o gerente está atrás de paredes: a etiqueta some");
            ColocarJogador(mission, PlantaDaTrilha.Nascimento); yield return null;
        }

        /// <summary>A cor que o botão mostra parado: a do MissionButton (é ele que pinta em jogo), ou a da imagem se não houver.</summary>
        static Color CorDoBotao(UnityEngine.UI.Button botao)
        {
            if (!botao) return Color.clear;
            var pintor = botao.GetComponent<MissionButton>();
            return pintor ? pintor.corNormal : botao.targetGraphic ? botao.targetGraphic.color : Color.clear;
        }

        /// <summary>Razão de contraste WCAG 2.x entre duas cores opacas, de 1 a 21.</summary>
        static float Contraste(Color a, Color b)
        {
            static float Luminancia(Color c)
            {
                static float Canal(float v) => v <= .03928f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f);
                return .2126f * Canal(c.r) + .7152f * Canal(c.g) + .0722f * Canal(c.b);
            }
            float la = Luminancia(a), lb = Luminancia(b);
            return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
        }

        static bool MesmaCor(Color a, Color b) => Mathf.Abs(a.r - b.r) < .01f && Mathf.Abs(a.g - b.g) < .01f && Mathf.Abs(a.b - b.b) < .01f;

        /// <summary>Caixa de conversa, placa do gerente e painel de missão concluída: fundo claro, borda azul, texto escuro e legível.</summary>
        static IEnumerator CaixaDeConversa(ManagerMission mission, Relatorio r)
        {
            r.Secao("Caixa de conversa");
            yield return null;
            r.Check(mission.objectiveText.fontSize == PlantaDaTrilha.LetraDoTitulo && MesmaCor(mission.objectiveText.color, PlantaDaTrilha.AzulDaMarca), "título: tamanho 40, azul #005EB8");
            r.Check(mission.dialogueText.fontSize == PlantaDaTrilha.LetraDaFala && MesmaCor(mission.dialogueText.color, PlantaDaTrilha.TextoDaCaixa), "texto da conversa: tamanho 46, azul-marinho #0A2138");
            r.Check(mission.proximityText.fontSize == PlantaDaTrilha.LetraDoAviso && MesmaCor(mission.proximityText.color, PlantaDaTrilha.AvisoDaCaixa), "aviso de proximidade: tamanho 30, #3A4A5C");
            var rotulo = mission.conversationButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            r.Check(rotulo && rotulo.fontSize == PlantaDaTrilha.LetraDoBotao && MesmaCor(rotulo.color, Color.white), "botão: letra branca, tamanho 36");
            var graficoDoBotao = mission.conversationButton.targetGraphic as UnityEngine.UI.Image;
            var pintor = mission.conversationButton.GetComponent<MissionButton>();
            r.Check(pintor && MesmaCor(CorDoBotao(mission.conversationButton), PlantaDaTrilha.AzulDaMarca), $"botão azul #005EB8 (cor normal do MissionButton {(pintor ? pintor.corNormal.ToString() : "ausente")})");
            r.Check(pintor && MesmaCor(pintor.corHover, PlantaDaTrilha.AzulDeDestaque) && MesmaCor(pintor.corPressionado, PlantaDaTrilha.AzulDeDestaque)
                    && MesmaCor(pintor.textoNormal, Color.white) && MesmaCor(pintor.textoPressionado, Color.white),
                "botão: em foco e apertado #2F86D6, letra branca nos dois");
            r.Check(pintor && MesmaCor(pintor.corBloqueado, PlantaDaTrilha.AzulDoBotaoBloqueado), "botão: bloqueado #3A4A5E, mais apagado que o azul da marca");
            var painel = AcharObjeto("Conversa com o gerente");
            var borda = painel ? painel.GetComponent<UnityEngine.UI.Image>() : null;
            var fundo = painel ? painel.Find(PlantaDaTrilha.NomeDoFundoDaCaixa) : null;
            r.Check(borda && MesmaCor(borda.color, PlantaDaTrilha.AzulDaMarca) && !borda.sprite, "borda azul #005EB8");
            var fundoImagem = fundo ? fundo.GetComponent<UnityEngine.UI.Image>() : null;
            var retFundo = fundo as RectTransform;
            r.Check(fundoImagem && MesmaCor(fundoImagem.color, PlantaDaTrilha.FundoDaCaixa) && retFundo
                    && Mathf.Abs(retFundo.offsetMin.x - PlantaDaTrilha.BordaDaCaixa) < .1f && Mathf.Abs(retFundo.offsetMax.x + PlantaDaTrilha.BordaDaCaixa) < .1f
                    && Mathf.Abs(retFundo.offsetMin.y - PlantaDaTrilha.BordaDaCaixa) < .1f && Mathf.Abs(retFundo.offsetMax.y + PlantaDaTrilha.BordaDaCaixa) < .1f,
                "fundo #F4F6FA recuado 12 px da borda");
            r.Check(fundo && fundo.GetSiblingIndex() == 0, "o fundo fica atrás de todo o texto");
            r.Check(painel && painel.GetComponentsInChildren<Transform>(true).Count(t => t.name == PlantaDaTrilha.NomeDoFundoDaCaixa) == 1, "a caixa tem um só fundo (rodar o ajuste de novo não duplica)");
            // Contraste (WCAG): 4,5 para texto comum; o botão em foco (#2F86D6, escolhido pelo desenho) só chega a 3, o mínimo da letra grande (36 px).
            if (fundoImagem)
            {
                var pares = new (string nome, Color texto, Color baseDaCor, float minimo)[]
                {
                    ("título", mission.objectiveText.color, fundoImagem.color, 4.5f), ("fala", mission.dialogueText.color, fundoImagem.color, 4.5f),
                    ("aviso", mission.proximityText.color, fundoImagem.color, 4.5f),
                    ("botão", rotulo ? rotulo.color : Color.clear, CorDoBotao(mission.conversationButton), 4.5f),
                    ("botão em foco", rotulo ? rotulo.color : Color.clear, PlantaDaTrilha.AzulDeDestaque, 3f),
                    ("botão bloqueado (letra branca a 55%)", Color.Lerp(PlantaDaTrilha.AzulDoBotaoBloqueado, Color.white, .55f), PlantaDaTrilha.AzulDoBotaoBloqueado, 3f),
                };
                foreach (var par in pares)
                {
                    float razao = Contraste(par.texto, par.baseDaCor);
                    r.Check(razao >= par.minimo, $"contraste {par.nome}: {razao:0.0}:1 (mínimo {par.minimo:0.#})");
                }
            }
            // Nenhuma fala transborda: o texto cabe na altura do campo.
            var campo = mission.dialogueText.rectTransform;
            var falas = new List<string>(mission.dialogue) { "Bem-vindo ao seu primeiro dia! Encontre o gerente e converse com ele para receber sua missão.",
                "Siga o marcador dourado até a Sala 2. Abra a porta (clique no PC; no Quest, aponte e aperte o botão lateral) e entre.", "Saia da sala e leia o Mural do Conhecimento, na parede em frente." };
            var gerador = new TextGenerator();
            var ajustes = mission.dialogueText.GetGenerationSettings(new Vector2(campo.rect.width, 0f));
            foreach (var fala in falas)
            {
                float alturaDaFala = gerador.GetPreferredHeight(fala, ajustes) / mission.dialogueText.pixelsPerUnit;
                r.Check(alturaDaFala <= campo.rect.height, $"a fala cabe no campo ({alturaDaFala:0} de {campo.rect.height:0}): {fala.Substring(0, Mathf.Min(30, fala.Length))}...");
            }
            // Placa do gerente e painel de missão concluída
            var identificacao = AcharObjeto("Identificacao do gerente");
            var nome = identificacao ? identificacao.GetComponentInChildren<UnityEngine.UI.Text>(true) : null;
            r.Check(nome && nome.text == "GERENTE DO ESPAÇO", $"a placa do gerente diz GERENTE DO ESPAÇO ({(nome ? nome.text : "ausente")})");
            var fundoDaPlaca = identificacao ? identificacao.Find(PlantaDaTrilha.NomeDoFundoDaCaixa) : null;
            var imagemDaPlaca = fundoDaPlaca ? fundoDaPlaca.GetComponent<UnityEngine.UI.Image>() : null;
            var bordaDaPlaca = identificacao ? identificacao.GetComponent<UnityEngine.UI.Image>() : null;
            r.Check(nome && nome.fontSize == PlantaDaTrilha.LetraDaPlaca && MesmaCor(nome.color, PlantaDaTrilha.TextoDaCaixa) && imagemDaPlaca && MesmaCor(imagemDaPlaca.color, PlantaDaTrilha.FundoDaCaixa),
                "placa do gerente: texto escuro sobre fundo claro");
            r.Check(bordaDaPlaca && MesmaCor(bordaDaPlaca.color, PlantaDaTrilha.AzulDaMarca) && fundoDaPlaca && fundoDaPlaca.GetSiblingIndex() == 0, "placa do gerente: borda azul e fundo atrás do texto");
            if (nome && imagemDaPlaca) r.Check(Contraste(nome.color, imagemDaPlaca.color) >= 4.5f, $"contraste placa do gerente: {Contraste(nome.color, imagemDaPlaca.color):0.0}:1 (mínimo 4,5)");
            var concluida = mission.completionPanel ? mission.completionPanel.transform.Find(PlantaDaTrilha.NomeDoFundoDaCaixa) : null;
            var imagemConcluida = concluida ? concluida.GetComponent<UnityEngine.UI.Image>() : null;
            var bordaConcluida = mission.completionPanel ? mission.completionPanel.GetComponent<UnityEngine.UI.Image>() : null;
            r.Check(imagemConcluida && MesmaCor(imagemConcluida.color, PlantaDaTrilha.FundoDaCaixa) && concluida.GetSiblingIndex() == 0, "o painel de missão concluída tem o mesmo fundo claro");
            r.Check(bordaConcluida && MesmaCor(bordaConcluida.color, PlantaDaTrilha.AzulDaMarca), "o painel de missão concluída tem a borda azul");
            if (imagemConcluida)
                foreach (var texto in mission.completionPanel.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                {
                    // Letra de botão fica sobre o azul do botão; as demais, sobre o fundo claro.
                    var botao = texto.GetComponentInParent<UnityEngine.UI.Button>(true);
                    var baseDaCor = botao ? CorDoBotao(botao) : imagemConcluida.color;
                    float razao = Contraste(texto.color, baseDaCor);
                    r.Check(razao >= 4.5f, $"contraste do painel concluído, '{texto.name}': {razao:0.0}:1 (mínimo 4,5)");
                }
        }

        static IEnumerator Interacao(ManagerMission mission, Relatorio r)
        {
            r.Secao("Interação com folga");
            yield return null;
            r.Check(Mathf.Abs(mission.conversationDistance - 4f) < .001f, $"a conversa vale a até 4 m ({mission.conversationDistance})");
            var gerente = mission.manager.position;
            var direcao = Chao(PlantaDaTrilha.Nascimento) - Chao(gerente); direcao.Normalize();
            // Em linha reta do gerente na direção de quem nasce, com visão livre (a fachada é transparente aos raios do jogo).
            bool a39 = ConversaA(mission, gerente + direcao * 3.9f);
            bool a41 = ConversaA(mission, gerente + direcao * 4.1f);
            r.Check(a39, "a 3,9 m do gerente, com visão livre, dá para conversar");
            r.Check(!a41, "a 4,1 m do gerente, não dá");
            r.Check(Mathf.Abs(PlantaDaTrilha.DistanciaDeEncaixe - .6f) < .001f, "o item encaixa a até 60 cm do lugar");
            ColocarJogador(mission, PlantaDaTrilha.Nascimento);
        }

        static bool ConversaA(ManagerMission mission, Vector3 chao)
        {
            ColocarJogador(mission, chao);
            return mission.CanConverse();
        }

        static bool DaFachada(Collider c) => c && c.transform.parent && c.transform.parent.name == PlantaDaTrilha.NomeDaFachada;

        static IEnumerator Sala2(ManagerMission mission, Relatorio r)
        {
            r.Secao("Sala 2");
            yield return null;
            var folha = AcharObjeto("Porta • sala do estagiário");
            var porta = folha ? folha.GetComponent<PortaDeslizante>() : null;
            r.Check(porta, "a porta da Sala 2 é uma PortaDeslizante");
            r.Check(!AcharObjeto("Maçaneta"), "a porta da Sala 2 não tem maçaneta");
            r.Check(!AcharObjeto("Dobradiça da sala"), "a porta da Sala 2 não tem dobradiça");
            if (!porta) yield break;
            r.Check(!porta.Aberta && !mission.day.DoorOpen, "a porta começa fechada");
            var antes = folha.transform.position;
            r.Check(Mathf.Abs(antes.x - .575f) < .01f && Mathf.Abs(antes.z - -3.95f) < .01f, $"folha fechada no meio do vão ({Fmt(antes)})");
            var fora = PlantaDaTrilha.ParadaDaPortaDaSala2;
            var dentro = PlantaDaTrilha.ParadaDoPires;
            r.Check(!Caminho(mission, fora, dentro, out _), "com a porta fechada, não se entra na Sala 2");
            // Clique na folha, como o modo PC faz: IsStation + UseStation.
            r.Check(mission.day.IsStation(folha.gameObject), "a folha é clicável");
            mission.day.UseStation(folha.gameObject);
            yield return new WaitForSeconds(.9f);
            var depois = folha.transform.position;
            r.Check(porta.Aberta && mission.day.DoorOpen, "um clique abre a porta");
            r.Check(Mathf.Abs((antes.z - depois.z) - PortaDeslizante.Curso) < .02f && Mathf.Abs(depois.x - antes.x) < .001f,
                $"a folha desliza {PortaDeslizante.Curso} m para o sul, para dentro da parede ({antes.z - depois.z:0.###} m)");
            // Vão livre: um raio na altura do peito, atravessando o vão de leste a oeste, não bate em nada.
            bool livre = !Physics.Raycast(new Vector3(1.3f, 1.2f, -3.8f), Vector3.left, 2f, ~0, QueryTriggerInteraction.Ignore);
            r.Check(livre, "com a porta aberta, o vão (a 20 cm da dobradiça antiga) fica livre");
            r.Check(Caminho(mission, fora, dentro, out var d), $"com a porta aberta, entra-se na Sala 2 ({d:0.#} m)");
            r.Check(PlantaDaTrilha.Sala2.Contains(mission.room.transform.position + Vector3.up), "a área de conclusão fica dentro da Sala A");
            var placa = AcharPlaca("SALA 2");
            r.Check(placa && Mathf.Abs(Mathf.DeltaAngle(Repouso(placa), 270f)) < .5f, "placa SALA 2 lida por quem está no corredor (guinada de repouso 270°)");
            r.Check(mission.routeMarkers.transform.childCount == 0 || mission.routeMarkers.GetComponentsInChildren<Renderer>().Length == 0,
                "as marcas azuis da cena antiga saíram");
            mission.day.UseStation(folha.gameObject);
            yield return new WaitForSeconds(.9f);
            r.Check(!porta.Aberta && !mission.day.DoorOpen && Vector3.Distance(folha.transform.position, antes) < .02f, "o segundo clique fecha");
            // Cadeira
            var cadeira = AcharObjeto("Cadeira do escritório");
            var mesa = AcharObjeto("Mesa do escritório");
            r.Check(cadeira && mesa && Mathf.Abs(cadeira.position.x - mesa.position.x) <= .03f, $"cadeira centrada na mesa (desvio de {(cadeira && mesa ? Mathf.Abs(cadeira.position.x - mesa.position.x) : 99f):0.###} m)");
            r.Check(cadeira && Mathf.Abs(cadeira.position.z - -5.0f) < .03f, "assento em z −5,0");
            // Quadro e janela
            r.Check(!AcharObjeto("Quadro Redes"), "o Quadro Redes saiu");
            var janela = AcharObjeto("Janela falsa");
            r.Check(janela && Mathf.Abs(janela.position.x - -5.62f) < .05f && Mathf.Abs(janela.position.z - -4.67f) < .05f && Mathf.Abs(janela.position.y - 1.5f) < .05f,
                $"janela falsa na parede oeste ({(janela ? Fmt(janela.position) : "ausente")})");
            var vidro = janela ? janela.Find("Vidro") : null;
            r.Check(vidro && Mathf.Abs(vidro.lossyScale.x - 1.6f) < .02f && Mathf.Abs(vidro.lossyScale.y - 1.1f) < .02f, "vão de 1,6 x 1,1 m");
            r.Check(janela && janela.GetComponentsInChildren<Light>().Length == 0, "a janela falsa não tem luz de verdade");
            var textoDoHud = mission.day.RoomHint();
            r.Check(textoDoHud == null || !textoDoHud.ToLower().Contains("luz"), "o aviso da porta não fala em luz");
        }

        static IEnumerator Predio(ManagerMission mission, Relatorio r)
        {
            r.Secao("Prédio");
            yield return null;
            Physics.SyncTransforms();
            var caixa = PlantaDaTrilha.DivisoriaDaSala2;
            // 1. Nenhum colisor sólido nem renderer ocupa a caixa da divisória (descontando o vidro, a porta e os móveis da missão).
            var ocupantes = Physics.OverlapBox(caixa.center, caixa.extents * .9f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            r.Check(ocupantes.Length == 0, $"nada sólido na caixa da divisória ({string.Join(", ", ocupantes.Select(c => c.name).Distinct().Take(4))})");
            // 2. Passa-se de ponta a ponta onde ela estava: raios de leste a oeste (de x −0,2 a −1,5, passando pelas duas faces) a três alturas, de z −3,8 a −4,6.
            int bloqueios = 0;
            foreach (float z in new[] { -3.8f, -4.1f, -4.6f })
                foreach (float y in new[] { .3f, 1.2f, 2.3f })
                    if (Physics.Raycast(new Vector3(-.2f, y, z), Vector3.left, 1.3f, ~0, QueryTriggerInteraction.Ignore)) bloqueios++;
            r.Check(bloqueios == 0, $"raios atravessam o lugar da divisória sem bater ({bloqueios} bloqueios)");
            // 3. A parede norte continua fechada onde a divisória encostava: raio do sul para o norte, em x −1,0.
            foreach (float y in new[] { .3f, 1.4f, 2.6f })
            {
                bool bateu = Physics.Raycast(new Vector3(-1.0f, y, -4.3f), Vector3.forward, out var h, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(bateu && h.point.z > -3.5f && h.point.z < -3.38f, $"a parede norte da Sala 2 fecha em x −1,0, altura {y} ({(bateu ? h.point.z.ToString("0.###") : "sem parede")})");
            }
            // Fechamentos: a verga sobre a porta da Sala 2 (a placa fica colada nela) e o vão da antiga sala de estudos.
            foreach (var (nome, ponto) in new[] { ("sobre a porta da Sala 2", new Vector3(2f, 2.4f, -3.95f)), ("na antiga sala de estudos, baixo", new Vector3(2f, .5f, -8.15f)),
                         ("na antiga sala de estudos, meio", new Vector3(2f, 1.4f, -7.9f)), ("na antiga sala de estudos, alto", new Vector3(2f, 2.4f, -8.4f)) })
            {
                bool parede = Physics.Raycast(ponto, Vector3.left, out var bate, 2f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(parede && Mathf.Abs(bate.point.x - .69f) < .02f, $"parede fechada {nome}: o raio para oeste para na face do corredor ({(parede ? bate.point.x.ToString("0.###") : "passou")})");
            }
            var barras = GameObject.Find("SebraeLab - Ambiente/01 - Arquitetura/" + PlantaDaTrilha.NomeDasBarrasDaCopa);
            int barrasNoCaminho = 0;
            foreach (float z in new[] { .45f, .6f })
                foreach (float y in new[] { .3f, 1.4f, 2.5f })
                    if (Physics.Raycast(new Vector3(1f, y, z), Vector3.left, 1.5f, ~0, QueryTriggerInteraction.Ignore)) barrasNoCaminho++;
            r.Check(barras && !barras.activeSelf && barrasNoCaminho == 0, $"as barras diante da copa saíram de cena (ativas: {barras && barras.activeSelf}, raios que ainda batem: {barrasNoCaminho})");
            var placaSala2 = Object.FindObjectsByType<Placa>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.Frente && p.Frente.text == "SALA 2");
            r.Check(placaSala2 && placaSala2.ColadaEmParede && Mathf.Abs(placaSala2.transform.position.x - .71f) < .005f,
                $"a placa SALA 2 está colada na parede do corredor (x {(placaSala2 ? placaSala2.transform.position.x.ToString("0.###") : "ausente")}, colada {placaSala2 && placaSala2.ColadaEmParede})");
            // 4. Chão e teto sem buraco no lugar dela.
            bool piso = Physics.Raycast(new Vector3(-1.0f, 1.5f, -4.3f), Vector3.down, out var chao, 3f, ~0, QueryTriggerInteraction.Ignore);
            r.Check(piso && chao.point.y < .05f && chao.point.y > -.05f, "piso inteiro no lugar da divisória");
            bool teto = Physics.Raycast(new Vector3(-1.0f, 1.5f, -4.3f), Vector3.up, out var cima, 3f, ~0, QueryTriggerInteraction.Ignore);
            r.Check(!teto || cima.point.y > 2.6f, "teto no lugar certo");
            // 5. As malhas novas (lidas do asset: em Play o prédio é estático e o sharedMesh da cena vira a malha combinada, já em
            // coordenadas de mundo) só têm dentro da caixa os remendos esperados; qualquer outro triângulo é resto da divisória.
            var filtro = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).FirstOrDefault(m => m.name == PlantaDaTrilha.NomeDaBase);
            var malhaBase = AssetDatabase.LoadAssetAtPath<Mesh>(DivisoriaDaSala2.Caminho("Base"));
            r.Check(filtro && malhaBase, "a malha Base_SemDivisoria existe e o objeto Base está na cena");
            if (filtro && malhaBase) ConferirRemendos(r, "malha visível", malhaBase, filtro.transform, caixa, 2, 2, 2);
            var colisor = Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == PlantaDaTrilha.NomeDaColisaoDasParedes);
            var malhaColisao = AssetDatabase.LoadAssetAtPath<Mesh>(DivisoriaDaSala2.Caminho("ArchitectureCollision"));
            r.Check(colisor && malhaColisao, "a malha ArchitectureCollision_SemDivisoria existe e o objeto da colisão está na cena");
            if (colisor && malhaColisao) ConferirRemendos(r, "colisão das paredes", malhaColisao, colisor.transform, caixa, 2, 2, 0);
            // Geladeira no nicho: caixa inteira dentro de z −2,88..−1,89 e com o fundo a até 2 cm da face da parede (x −5,66).
            var geladeira = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Geladeira");
            var gb = geladeira ? Limites(geladeira.gameObject) : default;
            r.Check(geladeira && gb.min.z >= PlantaDaTrilha.NichoZMin - .005f && gb.max.z <= PlantaDaTrilha.NichoZMax + .005f, $"geladeira dentro do nicho em z ({(geladeira ? $"{gb.min.z:0.###} a {gb.max.z:0.###}" : "ausente")})");
            r.Check(geladeira && Mathf.Abs(gb.min.x - PlantaDaTrilha.FaceOesteDoNicho) <= .02f, $"fundo da geladeira a até 2 cm da parede ({(geladeira ? gb.min.x.ToString("0.###") : "-")})");
            r.Check(geladeira && Mathf.Abs((gb.max.z - gb.min.z) - PlantaDaTrilha.GeladeiraNoNicho.size.z) < .02f && Mathf.Abs((gb.max.x - gb.min.x) - PlantaDaTrilha.GeladeiraNoNicho.size.x) < .02f, "geladeira com o tamanho original");
            // Copo no centro do tampo da bancada.
            var copo = AcharObjeto("Copo de café");
            r.Check(copo && Distancia2D(copo.position, PlantaDaTrilha.CentroDoTampoDaBancada) <= .05f && Mathf.Abs(copo.position.y - PlantaDaTrilha.CopoDeCafe.y) <= .08f, $"copo a até 5 cm do centro do tampo ({(copo ? Fmt(copo.position) : "ausente")})");
            // Cubículo novo.
            var area1 = AcharObjeto("Area de Trabalho 1");
            var copia = AcharObjeto("Area de Trabalho 1" + PlantaDaTrilha.SufixoDoCubiculo);
            r.Check(copia && area1, "a cópia do cubículo existe");
            if (copia && area1)
            {
                var b1 = Limites(area1.gameObject); var b2 = Limites(copia.gameObject);
                r.Check(Mathf.Abs(b1.size.x - b2.size.x) < .01f && Mathf.Abs(b1.size.z - b2.size.z) < .01f, $"cubículo novo do tamanho do original ({b2.size.x:0.##} x {b2.size.z:0.##})");
                r.Check(Mathf.Abs(b2.center.z - PlantaDaTrilha.CentroDoCubiculoNovo.z) < .03f && Mathf.Abs(b2.center.x - PlantaDaTrilha.CentroDoCubiculoNovo.x) < .03f, $"centro do cubículo novo em (0,02; −1,955) ({b2.center.x:0.##}; {b2.center.z:0.##})");
                r.Check(b2.min.z - -3.42f >= .25f, $"a pelo menos 25 cm da parede norte da Sala 2 ({b2.min.z - -3.42f:0.##} m)");
            }
            // As quatro peças (cubículo, mesa e dois bancos): uma só cópia de cada, com o centro dentro da caixa do cubículo novo.
            var area = PlantaDaTrilha.CuboDoCubiculo; area.Expand(new Vector3(.1f, 0f, .1f));
            foreach (var peca in new[] { "Area de Trabalho 1", "Cube.012", "Cube.013", "Cube.014" })
            {
                var copias = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == peca + PlantaDaTrilha.SufixoDoCubiculo).ToList();
                r.Check(copias.Count == 1 && copias[0].gameObject.activeInHierarchy, $"{peca}: uma só cópia, ativa ({copias.Count})");
                if (copias.Count == 1)
                {
                    var centro = Limites(copias[0].gameObject).center;
                    r.Check(centro.x >= area.min.x && centro.x <= area.max.x && centro.z >= area.min.z && centro.z <= area.max.z, $"{peca}: a cópia está dentro do cubículo novo ({Fmt(centro)})");
                }
            }
            foreach (var nome in new[] { "Area de Trabalho 2", "Cube.005", "Cube.018", "Cube.026" })
                r.Check(!AcharObjetoAtivo(nome), $"{nome} está desligado");
        }

        /// <summary>
        /// Os triângulos com os 3 vértices na caixa devem ser exatamente os remendos: parede norte (normal −z em z −3,453), degrau
        /// (normal −x em x −1,117) e chão (normal +y em y 0), na quantidade pedida. A divisória encostava neles, por isso caem na caixa.
        /// </summary>
        static void ConferirRemendos(Relatorio r, string rotulo, Mesh malha, Transform dono, Bounds caixa, int parede, int degrau, int chao)
        {
            var vertices = malha.vertices;
            var triangulos = malha.triangles;
            int nParede = 0, nDegrau = 0, nChao = 0, restos = 0;
            for (int i = 0; i < triangulos.Length; i += 3)
            {
                var p = new Vector3[3];
                bool todos = true;
                for (int k = 0; k < 3 && todos; k++) todos = caixa.Contains(p[k] = dono.TransformPoint(vertices[triangulos[i + k]]));
                if (!todos) continue;
                var normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                if (normal.z < -.99f && p.All(q => Mathf.Abs(q.z - -3.453f) < .005f)) nParede++;
                else if (normal.x < -.99f && p.All(q => Mathf.Abs(q.x - -1.117f) < .005f)) nDegrau++;
                else if (normal.y > .99f && p.All(q => Mathf.Abs(q.y) < .005f)) nChao++;
                else restos++;
            }
            r.Check(restos == 0 && nParede == parede && nDegrau == degrau && nChao == chao,
                $"{rotulo}: dentro da caixa só os remendos (parede {nParede}/{parede}, degrau {nDegrau}/{degrau}, chão {nChao}/{chao}, restos da divisória {restos})");
        }

        static IEnumerator MuralECafe(ManagerMission mission, Relatorio r)
        {
            r.Secao("Mural e café");
            yield return null;
            var mural = AcharPlaca("MURAL DO CONHECIMENTO");
            r.Check(mural && Vector3.Distance(mural.position, PlantaDaTrilha.Mural) < .05f && Mathf.Abs(Mathf.DeltaAngle(Repouso(mural), 90f)) < .5f,
                "mural na parede leste, lido por quem olha para leste (guinada de repouso 90°)");
            r.Check(!GameObject.Find(PlantaDaTrilha.QuadroQueSai), "o quadro decorativo saiu do lugar do mural");
            var copo = GameObject.Find("Copo de café");
            r.Check(copo && PlantaDaTrilha.Copa.Contains(copo.transform.position), "copo de café na copa");
            r.Check(copo && Physics.Raycast(copo.transform.position, Vector3.down, out var apoio, .3f, ~0, QueryTriggerInteraction.Ignore)
                && apoio.collider.name == "Bancada Cozinha", "o copo está apoiado na bancada original da copa");
            var pires = AcharObjeto("Pires • café");
            r.Check(pires && PlantaDaTrilha.Sala2.Contains(pires.position), "pires sobre a mesa da Sala 2");
            // Marcador do café: sem o copo na mão manda pegar; com ele, leva ao pires.
            var semCafe = GuiaDaTrilha.Alvo(new EstadoDaTrilha { Gerente = ManagerMissionState.Completed, Etapa = EtapaExpediente.Cafe, CafeNaMao = false });
            var comCafe = GuiaDaTrilha.Alvo(new EstadoDaTrilha { Gerente = ManagerMissionState.Completed, Etapa = EtapaExpediente.Cafe, CafeNaMao = true });
            r.Check(semCafe.Frase == "Pegar o café", $"sem o café na mão, o marcador diz \"{semCafe.Frase}\"");
            r.Check(comCafe.Frase == "Levar o café à Sala 2" && pires && Vector3.Distance(comCafe.Ponto, pires.position) < .3f,
                $"com o café na mão, o marcador diz \"{comCafe.Frase}\" e fica no pires");
            var status = Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Placa" && Vector3.Distance(t.transform.position, PlantaDaTrilha.PlacaDoExpediente) < .05f);
            r.Check(status, "placa do expediente na entrada do corredor");
            r.Check(AcharObjeto("Cartilha de inovação") && AcharObjeto("Protótipo"), "cartilha e protótipo sobre a Mesa Grande");
            // Placas que não são de objetivo saíram: a pessoa descobre o caminho pelo marcador e pela conversa, não por etiquetas.
            foreach (var removida in TextosRemovidos)
                r.Check(!ExistePlacaCom(removida), $"não há placa \"{removida}\"");
        }

        static IEnumerator Organizacao(ManagerMission mission, Relatorio r)
        {
            r.Secao("Organização");
            yield return null;
            var corpos = Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var nome in new[] { "Livro", "Cadeira", "Notebook" })
            {
                var itens = corpos.Where(b => b.name == nome).ToList();
                r.Check(itens.Count == 2 && itens.All(i => PlantaDaTrilha.Fundos.Contains(i.position)), $"{nome}: 2 itens, começando nos fundos");
                var marcas = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(m => m.name == "Destino • " + nome).ToList();
                r.Check(marcas.Count == 2 && marcas.All(m => PlantaDaTrilha.Fundos.Contains(m.transform.position)), $"{nome}: 2 destinos nos fundos");
            }
            r.Check(!AcharObjetoAtivo(PlantaDaTrilha.NomeDaPortaDeVidro), "a porta de vidro dos fundos não está ativa na cena");
            var frestas = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("Fresta") || t.name == "Frestas • porta dos fundos").Select(t => t.name).ToList();
            r.Check(frestas.Count == 0, $"não há frestas na cena ({string.Join(", ", frestas)})");
            var corredor = new Vector3(2.2f, 0f, -6f);
            r.Check(Caminho(mission, corredor, PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDosLivros[0]), out var ate),
                $"do corredor à mesa do primeiro livro, nos fundos ({ate:0.#} m)");
            r.Check(Caminho(mission, PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDosLivros[0]), PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.DestinoDosLivros[0]), out var estante),
                $"da mesa até a estante ({estante:0.#} m)");
            r.Check(!AcharObjeto("Ala de atividades") && !AcharObjeto("Galeria da praça"), "a ala e a galeria de fora saíram");
        }

        static IEnumerator PortaDosFundos(ManagerMission mission, Relatorio r)
        {
            r.Secao("Porta dos fundos");
            yield return null;
            var day = mission.day;
            var corredor = new Vector3(2.2f, 0f, -6f);
            var ida = PortaDeIda();
            r.Check(!day.PortaDosFundosAberta, "a descompressão começa trancada");
            r.Check(ida && !ida.Liberada, "a porta da descompressão começa travada");
            r.Check(Caminho(mission, corredor, PlantaDaTrilha.ChegadaDosFundos, out var livre),
                $"sem porta de vidro, os fundos estão livres desde o início ({livre:0.#} m do corredor)");
            r.Check(!Physics.Raycast(new Vector3(2.5f, 1.2f, -9.5f), Vector3.forward, 1.2f, ~0, QueryTriggerInteraction.Ignore),
                "o vão dos fundos está livre: nada entre (2,5; 1,2; −9,5) e (2,5; 1,2; −8,3)");

            // Posição: a porta encosta na face da parede.
            var raiz = GameObject.Find("Passagem • descompressão");
            r.Check(raiz && Limites(raiz).max.x >= 3.95f && Limites(raiz).max.x <= 3.97f,
                $"a porta e o batente encostam na parede (x máximo {(raiz ? Limites(raiz).max.x : float.NaN):0.###}, esperado 3,95 a 3,97)");

            // Placas coladas na parede e fixas; nenhum texto da porta de vidro.
            var daPorta = PlacaEm("SALA DE DESCOMPRESSÃO", PlantaDaTrilha.PlacaDaPortaDoAnexo);
            var comp = daPorta ? daPorta.GetComponent<Placa>() : null;
            r.Check(daPorta && Mathf.Abs(daPorta.position.x - 3.93f) <= .02f, $"a placa da porta diz SALA DE DESCOMPRESSÃO e fica em x {(daPorta ? daPorta.position.x : float.NaN):0.###}");
            r.Check(comp && comp.ColadaEmParede && !comp.viraParaQuemOlha, $"a placa da porta está colada na parede e fica fixa (colada {comp && comp.ColadaEmParede}, vira {comp && comp.viraParaQuemOlha})");
            r.Check(!ExistePlacaCom("ABRE AO CONCLUIR") && !ExistePlacaCom("ENTRADA LIBERADA"), "nenhuma placa fala de \"abre ao concluir\" nem de \"entrada liberada\"");

            // Travada: o clique mostra o aviso por 3 s e não atravessa.
            var aviso = PlacaEm("Disponível ao fim do expediente", PlantaDaTrilha.PlacaDaPortaDoAnexo + Vector3.down * .16f);
            r.Check(aviso && !aviso.gameObject.activeSelf, "o aviso da porta começa escondido");
            var macaneta = GameObject.Find("Maçaneta • descompressão");
            r.Check(macaneta && day.IsStation(macaneta), "a maçaneta da descompressão responde ao clique do modo PC");
            var cabecaAntes = mission.playerHead.position;
            r.Check(ida && !ida.Usar(), "travada, a maçaneta do anexo não faz nada");
            r.Check(macaneta && day.UseStation(macaneta), "o clique na maçaneta é aceito");
            yield return null;
            yield return null;
            r.Check(aviso && aviso.gameObject.activeSelf, "um clique na porta travada mostra \"Disponível ao fim do expediente\"");
            var avisoComp = aviso ? aviso.GetComponent<Placa>() : null;
            r.Check(avisoComp && avisoComp.ColadaEmParede && !avisoComp.viraParaQuemOlha, "o aviso também fica colado na parede e fixo");
            yield return new WaitForSeconds(Passagem.Tempo * 2f + .2f);
            r.Check(Distancia2D(mission.playerHead.position, cabecaAntes) < .05f, "travada, a cabeça não sai do lugar");
            yield return new WaitForSeconds(Mathf.Max(0f, 3.2f - (Passagem.Tempo * 2f + .2f)));
            r.Check(aviso && !aviso.gameObject.activeSelf, "o aviso some depois de 3 s");

            day.LiberarDescompressao();
            yield return null;
            r.Check(day.PortaDosFundosAberta, "LiberarDescompressao abre a porta");
            r.Check(ida && ida.Liberada, "a porta do anexo destrava");
            r.Check(Caminho(mission, corredor, PlantaDaTrilha.ChegadaDosFundos, out var d), $"destrancada, os fundos seguem livres ({d:0.#} m)");
        }

        /// <summary>Placa (TextMesh raiz de uma Placa) pelo texto exato e a menos de 5 cm de <paramref name="onde"/>, ativa ou não.</summary>
        static Transform PlacaEm(string texto, Vector3 onde) =>
            Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == "Placa" && t.text == texto && Vector3.Distance(t.transform.position, onde) < .05f).Select(t => t.transform).FirstOrDefault();

        static IEnumerator Caminhada(ManagerMission mission, Relatorio r)
        {
            r.Secao("Caminhada");
            yield return null;
            var porta = Object.FindFirstObjectByType<PortaDeslizante>();
            if (porta && !porta.Aberta) { porta.Alternar(); yield return new WaitForSeconds(PortaDeslizante.Duracao + .2f); }
            var paradas = new List<(string nome, Vector3 ponto)>
            {
                ("nascimento", PlantaDaTrilha.Nascimento), ("gerente", PlantaDaTrilha.ParadaDoGerente),
                ("porta da Sala 2", PlantaDaTrilha.ParadaDaPortaDaSala2), ("dentro da Sala 2", PlantaDaTrilha.ParadaDoPires),
                ("mural", PlantaDaTrilha.ParadaDoMural), ("bancada", PlantaDaTrilha.ParadaDaBancada), ("pires", PlantaDaTrilha.ParadaDoPires),
            };
            paradas.Add(("porta dos fundos", PlantaDaTrilha.ParadaDaPortaDosFundos));
            for (int i = 0; i < 2; i++)
            {
                paradas.Add(($"livro {i + 1}", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDosLivros[i])));
                paradas.Add(("estante", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.DestinoDosLivros[i])));
            }
            for (int i = 0; i < 2; i++)
            {
                paradas.Add(($"cadeira {i + 1}", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDasCadeiras[i])));
                paradas.Add(($"lugar {i + 1}", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.DestinoDasCadeiras[i])));
            }
            for (int i = 0; i < 2; i++)
            {
                paradas.Add(($"notebook {i + 1}", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDosNotebooks[i])));
                paradas.Add(($"mesa {i + 1}", PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.DestinoDosNotebooks[i])));
            }
            paradas.Add(("porta da descompressão", PlantaDaTrilha.ParadaDaPortaDoAnexo));
            mission.day.LiberarDescompressao();
            yield return null;
            float total = 0f;
            for (int i = 1; i < paradas.Count; i++)
            {
                // Itens e marcas ocupam o chão onde a pessoa "fica": a parada é o chão livre mais próximo, a até 1 m do ponto.
                var de = ParadaLivre(mission, paradas[i - 1].ponto);
                var ate = ParadaLivre(mission, paradas[i].ponto);
                bool ok = Caminho(mission, de, ate, out var d);
                r.Check(ok && d <= PlantaDaTrilha.LimiteDoTrecho,
                    $"{paradas[i - 1].nome} → {paradas[i].nome}: {(ok ? d.ToString("0.#") + " m" : "sem caminho")}");
                total += d;
                if (i % 4 == 0) yield return null;
            }
            r.Check(total <= PlantaDaTrilha.LimiteDaCaminhada, $"caminhada total {total:0} m (limite {PlantaDaTrilha.LimiteDaCaminhada:0} m)");
        }

        static IEnumerator Vestigios(ManagerMission mission, Relatorio r)
        {
            r.Secao("Vestígios");
            int erros = 0;
            void Contar(string mensagem, string pilha, LogType tipo) { if (tipo == LogType.Error || tipo == LogType.Exception) erros++; }
            Application.logMessageReceived += Contar;
            yield return new WaitForSeconds(1f);
            Application.logMessageReceived -= Contar;
            var praca = GameObject.Find("Praça do Sebrae Lab");
            bool DaPraca(Component c) => praca && c.transform.IsChildOf(praca.transform);
            var visiveis = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(x => x.enabled && !DaPraca(x) && !PlantaDaTrilha.Predio.Intersects(x.bounds)).ToList();
            r.Check(visiveis.Count == 0, $"nada visível fora do prédio além da praça ({visiveis.Count}: {string.Join(", ", visiveis.Take(5).Select(x => x.name))})");
            var solidos = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)
                .Where(c => c.enabled && !c.isTrigger && !DaPraca(c) && !PlantaDaTrilha.Predio.Intersects(c.bounds)).ToList();
            r.Check(solidos.Count == 0, $"nenhum colisor fora do prédio além da praça ({solidos.Count}: {string.Join(", ", solidos.Take(5).Select(c => c.name))})");
            var raiz = AcharObjeto(PlantaDaTrilha.NomeDoAnexo);
            r.Check(raiz && !raiz.gameObject.activeSelf, "o anexo fica desligado durante a trilha");
            r.Check(erros == 0, $"nenhum erro no Console com o anexo desligado ({erros})");
        }

        static IEnumerator Guia(ManagerMission mission, Relatorio r)
        {
            r.Secao("Marcador do objetivo");
            yield return null;
            var objeto = AcharObjeto("Marcador do objetivo");
            var marcador = objeto ? objeto.GetComponent<MarcadorDoObjetivo>() : null;
            r.Check(marcador, "o marcador existe");
            if (!marcador) yield break;
            // Regras puras
            r.Check(Mathf.Abs(MarcadorDoObjetivo.AlturaDoCentro(1.0f) - 1.4f) < .001f, "alvo a 1,0 m: centro do losango a 1,4 m");
            float teto = MarcadorDoObjetivo.AlturaMaxima - MarcadorDoObjetivo.AlturaDoLosango / 2f - MarcadorDoObjetivo.Balanco;
            r.Check(Mathf.Abs(MarcadorDoObjetivo.AlturaDoCentro(2.4f) - teto) < .001f, "alvo alto: o centro para no teto do marcador");
            float topoEscala2 = MarcadorDoObjetivo.AlturaDoCentro(2.4f, 2f) + MarcadorDoObjetivo.AlturaDoLosango / 2f * 2f + MarcadorDoObjetivo.Balanco;
            r.Check(Mathf.Abs(topoEscala2 - MarcadorDoObjetivo.AlturaMaxima) < .001f, $"alvo alto, escala 2: o topo com o balanço fica em {MarcadorDoObjetivo.AlturaMaxima} m ({topoEscala2:0.###})");
            r.Check(MarcadorDoObjetivo.EscalaPorDistancia(1.4f) == .6f && MarcadorDoObjetivo.OpacidadePorDistancia(1.4f) == .4f, "a menos de 1,5 m: 60% e 40%");
            r.Check(MarcadorDoObjetivo.EscalaPorDistancia(1.6f) >= 1f && MarcadorDoObjetivo.OpacidadePorDistancia(1.6f) == 1f, "a mais de 1,5 m: tamanho cheio e opaco");
            r.Check(MarcadorDoObjetivo.EscalaPorDistancia(30f) <= 2f, "de longe, o tamanho não passa do dobro");
            // Sobre o alvo certo em cada passo
            yield return null; yield return null;
            var alvoDaGuia = GuiaDaTrilha.Alvo(mission.day.Estado());
            r.Check(Vector3.Distance(marcador.Ponto, alvoDaGuia.Ponto) < .01f && marcador.Frase == alvoDaGuia.Frase, $"o marcador está onde a guia manda ({marcador.Frase})");
            r.Check(Distancia2D(marcador.Losango.position, marcador.Ponto) < .01f, "o losango fica na vertical do alvo");
            // O topo do losango nunca passa de 2,65 m, nem de perto (escala pequena) nem de longe (escala 2): mede o maior topo em dois ciclos do balanço.
            foreach (var (nome, minimo) in new[] { ("a 6 m ou mais", 6f), ("a 3 m ou mais", 3f) })
            {
                var lugar = LugarLongeDo(marcador.Ponto, minimo);
                if (!lugar.HasValue) { r.Info($"sem ponto conhecido {nome} do marcador; teste do topo pulado"); continue; }
                ColocarJogador(mission, lugar.Value); yield return new WaitForSeconds(1f);
                float maiorTopo = 0f;
                for (int i = 0; i < 40; i++) { maiorTopo = Mathf.Max(maiorTopo, marcador.Losango.GetComponent<Renderer>().bounds.max.y); yield return new WaitForSeconds(.1f); }
                r.Check(maiorTopo <= MarcadorDoObjetivo.AlturaMaxima + .001f,
                    $"o topo do losango fica abaixo de {MarcadorDoObjetivo.AlturaMaxima} m, {nome} (escala {marcador.Escala:0.##}, topo {maiorTopo:0.###})");
            }
            // Perto
            var distante = LugarLongeDo(marcador.Ponto, 3f) ?? PlantaDaTrilha.Nascimento;
            ColocarJogador(mission, distante); yield return new WaitForSeconds(.5f);
            float longe = marcador.Escala;
            ColocarJogador(mission, marcador.Ponto - new Vector3(.5f, marcador.Ponto.y, 0f)); yield return new WaitForSeconds(1.2f);
            r.Check(marcador.Escala <= .65f && marcador.Opacidade <= .45f, $"a menos de 1,5 m, encolhe e esmaece ({marcador.Escala:0.##}; {marcador.Opacidade:0.##})");
            r.Check(longe > marcador.Escala, $"de longe é maior que de perto ({longe:0.##} contra {marcador.Escala:0.##})");
            ColocarJogador(mission, PlantaDaTrilha.Nascimento); yield return null;
        }

        /// <summary>Primeiro ponto conhecido do prédio a pelo menos <c>minimo</c> metros do alvo, no plano do chão; nulo se nenhum serve.</summary>
        static Vector3? LugarLongeDo(Vector3 alvo, float minimo)
        {
            foreach (var p in new[] { PlantaDaTrilha.Nascimento, PlantaDaTrilha.ParadaDaPortaDaSala2, PlantaDaTrilha.ParadaDoPires, PlantaDaTrilha.ParadaDoMural, PlantaDaTrilha.ParadaDaBancada })
                if (Distancia2D(p, alvo) >= minimo) return p;
            return null;
        }

        /// <summary>Põe a cabeça do jogador em (x, z) do chão, mantendo a altura dos olhos; o rig é movido pela pessoa que joga, aqui só no teste.</summary>
        static void ColocarJogador(ManagerMission mission, Vector3 chao)
        {
            var rig = mission.playerRoot;
            var cc = rig.GetComponent<CharacterController>();
            bool ligado = cc && cc.enabled;
            if (ligado) cc.enabled = false;
            rig.position += new Vector3(chao.x - mission.playerHead.position.x, 0f, chao.z - mission.playerHead.position.z);
            if (ligado) cc.enabled = true;
            Physics.SyncTransforms();
        }

        static IEnumerator Seta(ManagerMission mission, Relatorio r)
        {
            r.Secao("Seta do pulso");
            yield return null;
            var seta = Object.FindObjectsByType<SetaDoPulso>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            r.Check(seta && seta.name == "Left Controller", "a seta fica no controle esquerdo");
            if (!seta) yield break;
            var marcador = Object.FindFirstObjectByType<MarcadorDoObjetivo>(FindObjectsInactive.Include);
            r.Check(marcador, "há um marcador para a seta apontar");
            if (!marcador) yield break;
            var alvo = GuiaDaTrilha.Alvo(mission.day.Estado()).Ponto;
            var olho = PlantaDaTrilha.Nascimento + Vector3.up * 1.6f;
            seta.Atualizar(olho, alvo - olho, alvo);
            r.Check(!seta.Seta.gameObject.activeSelf, "olhando para o marcador, a seta some");
            seta.Atualizar(olho, Vector3.right, alvo); // olhando para leste, o marcador fica fora da vista
            r.Check(seta.Seta.gameObject.activeSelf, "fora da vista do marcador, a seta aparece");
            var direcao = alvo - seta.Seta.position;
            direcao.y = 0f;
            r.Check(Vector3.Angle(seta.Seta.forward, direcao) < 2f, "a seta aponta para o marcador no plano do chão");
            r.Check(seta.Seta.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Haste").All(t => t.localScale.z <= SetaDoPulso.Tamanho),
                "a seta é pequena (cerca de 8 cm)");
            // No mesmo quadro: o DesktopPlayer reescreve a rotação da cabeça no Update.
            var cabeca = mission.playerHead;
            var giro = cabeca.rotation;
            var paraOMarcador = Vector3.ProjectOnPlane(marcador.Ponto - cabeca.position, Vector3.up);
            cabeca.rotation = Quaternion.LookRotation(paraOMarcador);
            r.Check(mission.day.SetaDoHud() == "", "olhando para o marcador, o HUD do PC não mostra seta");
            cabeca.rotation = Quaternion.LookRotation(-paraOMarcador);
            r.Check(mission.day.SetaDoHud().Contains("atrás"), "de costas para o marcador, o HUD do PC diz que ele está atrás");
            cabeca.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, 90f, 0f) * paraOMarcador); // virado 90° à direita, o marcador fica à esquerda
            r.Check(mission.day.SetaDoHud().Contains("esquerda"), "virado para a direita, o HUD do PC diz que o marcador está à esquerda");
            cabeca.rotation = giro;
        }

        static IEnumerator Descompressao(ManagerMission mission, Relatorio r)
        {
            r.Secao("Anexo da descompressão");
            mission.day.LiberarDescompressao();
            yield return null;
            var raiz = GameObject.Find(PlantaDaTrilha.NomeDoAnexo);
            r.Check(raiz, "o anexo liga quando a porta da descompressão destranca");
            if (!raiz) yield break;
            var caixa = Limites(raiz);
            r.Check(caixa.min.x >= PlantaDaTrilha.FaceLesteDoPredio - .01f && caixa.max.z <= PlantaDaTrilha.InicioDoVidroDaRecepcao,
                $"o anexo fica do lado de fora, sem invadir os fundos nem o vidro da recepção (x {caixa.min.x:0.##} a {caixa.max.x:0.##}, z {caixa.min.z:0.##} a {caixa.max.z:0.##})");
            var pista = Object.FindFirstObjectByType<BowlingLane>();
            r.Check(pista && pista.Pista && pista.Pista.transform.IsChildOf(raiz.transform), "a pista de boliche está dentro do anexo");
            var placas = Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Where(t => t.name == "Placa" && t.transform.IsChildOf(raiz.transform)).ToList();
            var volta = placas.FirstOrDefault(t => t.text == "VOLTAR AO PRÉDIO");
            r.Check(volta && Mathf.Abs(Mathf.DeltaAngle(Repouso(volta.transform), PlantaDaTrilha.GuinadaDaPlacaDeVolta)) < .5f,
                "a placa VOLTAR AO PRÉDIO fica sobre a porta, lida por quem olha para oeste (guinada de repouso)");
            var dasAtividades = placas.Where(t => t != volta).ToList();
            r.Check(dasAtividades.Count >= 5 && dasAtividades.All(t => Mathf.Abs(Mathf.DeltaAngle(Repouso(t.transform), PlantaDaTrilha.GuinadaDaDescompressao)) < .5f),
                $"as {dasAtividades.Count} placas das atividades têm guinada de repouso 90°");
            var placaDaPorta = PlacaEm("SALA DE DESCOMPRESSÃO", PlantaDaTrilha.PlacaDaPortaDoAnexo);
            r.Check(placaDaPorta && Mathf.Abs(Mathf.DeltaAngle(Repouso(placaDaPorta), PlantaDaTrilha.GuinadaDaPlacaDaPortaDoAnexo)) < .5f,
                "a placa SALA DE DESCOMPRESSÃO fica sobre a porta dos fundos, lida por quem olha para leste (guinada de repouso)");
            r.Check(!Peca("SALA DE DESCOMPRESSÃO") && !Peca("VOLTAR AO PRÉDIO"), "os botões antigos de ida e volta saíram");
            r.Check(Peca("RECOMEÇAR O DIA"), "RECOMEÇAR O DIA continua no anexo");

            var ida = PortaDeIda();
            var deVolta = PortaDeVolta();
            var passagem = Object.FindFirstObjectByType<Passagem>();
            r.Check(ida && deVolta && passagem, "há uma porta de cada lado e uma passagem");
            if (!ida || !deVolta || !passagem) yield break;
            var cabeca = mission.playerHead;
            var marcador = Object.FindFirstObjectByType<MarcadorDoObjetivo>(FindObjectsInactive.Include);

            var macaneta = GameObject.Find("Maçaneta • descompressão");
            r.Check(macaneta && mission.day.UseStation(macaneta), "o clique na maçaneta dos fundos é aceito");
            yield return null;
            yield return null;
            r.Check(passagem.EmAndamento, "destrancada, o clique na maçaneta inicia a passagem");
            r.Check(!ida.Usar() && !deVolta.Usar(), "um segundo uso durante a passagem é ignorado");
            yield return new WaitForSeconds(Passagem.Tempo * 2f + .3f);
            r.Check(NoAnexo(cabeca), $"a porta dos fundos leva para dentro do anexo {Fmt(cabeca.position)}");
            r.Check(Mathf.Abs(Mathf.DeltaAngle(GuinadaDaCabeca(cabeca), PlantaDaTrilha.GuinadaDeChegadaNoAnexo)) < 10f,
                $"chega olhando para leste ({GuinadaDaCabeca(cabeca):0}°)");
            r.Check(!passagem.EmAndamento && passagem.AlfaAtual == 0f && !passagem.Escuro.activeSelf, "a tela clareia e o escuro desliga");
            yield return null;
            r.Check(marcador && !marcador.gameObject.activeSelf, "dentro do anexo, o marcador se apaga");
            r.Check(mission.day.SetaDoHud() == "", "dentro do anexo, o HUD do PC fica sem seta");

            r.Check(deVolta.Usar(), "a maçaneta do anexo responde");
            yield return new WaitForSeconds(Passagem.Tempo * 2f + .3f);
            r.Check(NosFundos(cabeca), $"a porta do anexo devolve aos fundos {Fmt(cabeca.position)}");
            r.Check(Mathf.Abs(Mathf.DeltaAngle(GuinadaDaCabeca(cabeca), PlantaDaTrilha.GuinadaDeChegadaDosFundos)) < 10f,
                $"volta olhando para oeste ({GuinadaDaCabeca(cabeca):0}°)");
            r.Check(!passagem.EmAndamento && passagem.AlfaAtual == 0f && !passagem.Escuro.activeSelf, "na volta, a tela clareia e o escuro desliga");
            yield return null;
            r.Check(marcador && marcador.gameObject.activeSelf, "de volta aos fundos, o marcador acende de novo");

            // Interrompida no meio do escurecimento (objeto desligado), a passagem não pode deixar a tela escura nem travada.
            r.Check(ida.Usar(), "a maçaneta dos fundos responde de novo");
            yield return new WaitForSeconds(Passagem.Tempo * .5f);
            bool escurecia = passagem.EmAndamento && passagem.Escuro.activeSelf;
            passagem.gameObject.SetActive(false);
            yield return null;
            r.Check(escurecia && !passagem.EmAndamento && !passagem.Escuro.activeSelf && passagem.AlfaAtual == 0f,
                $"desligada no meio, a passagem solta a tela (escurecia {escurecia}, em andamento {passagem.EmAndamento}, escuro {passagem.Escuro.activeSelf}, alfa {passagem.AlfaAtual:0.##})");
            passagem.gameObject.SetActive(true);
            yield return null;
            r.Check(NosFundos(cabeca), $"a passagem interrompida não moveu a pessoa {Fmt(cabeca.position)}");

            bool aPe = Caminho(mission, PlantaDaTrilha.ChegadaDosFundos, PlantaDaTrilha.ChegadaNoAnexo, out _);
            r.Check(!aPe, $"a pé, não se vai dos fundos ao anexo: só pela porta ({(aPe ? "há caminho" : "sem caminho")})");
            var gramado = PlantaDaTrilha.NaDescompressao(new Vector3(48f, 0f, -10f)); // 2 m ao sul do anexo
            bool saiu = Caminho(mission, PlantaDaTrilha.ChegadaNoAnexo, gramado, out _);
            r.Check(!saiu, $"a pé, não se sai do anexo para o gramado ({(saiu ? "há caminho" : "sem caminho")})");
        }

        /// <summary>
        /// Fotografa cada painel e placa de pontos do prédio em que uma parede opaca fica entre a pessoa e ele, ligado e
        /// desligado. Fotos diferentes: o painel aparece; cada pixel que mudou é conferido pela própria linha de visão, e só
        /// conta como falha o que está atrás de superfície opaca (atrás de vidro, o painel é visível de verdade).
        /// </summary>
        static IEnumerator PaineisEParedes(ManagerMission mission, Relatorio r)
        {
            r.Secao("Painéis e paredes");
            yield return null;

            var paineis = new List<(string nome, Bounds caixa, Action<bool> ligar, Plane plano, string shader, bool original)>();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                         .Where(c => c.isRootCanvas && c.renderMode == RenderMode.WorldSpace && c.gameObject.activeInHierarchy))
            {
                var cantos = new Vector3[4];
                c.GetComponent<RectTransform>().GetWorldCorners(cantos);
                var caixa = new Bounds(cantos[0], Vector3.zero);
                foreach (var v in cantos) caixa.Encapsulate(v);
                var canvas = c;
                var nome = c.transform.parent && (c.name == "Frente" || c.name == "Verso") ? $"{c.transform.parent.name} • {c.name}" : c.name;
                var grafico = c.GetComponentInChildren<UnityEngine.UI.Text>();
                paineis.Add((nome, caixa, ligado => canvas.enabled = ligado, new Plane(c.transform.forward, c.transform.position),
                    grafico ? grafico.materialForRendering.shader.name : "?", c.enabled));
            }
            foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Where(t => t.gameObject.activeInHierarchy))
            {
                var render = t.GetComponent<MeshRenderer>();
                if (!render) continue;
                paineis.Add(($"{t.name} \"{t.text.Replace('\n', ' ')}\"", render.bounds, ligado => render.enabled = ligado,
                    new Plane(t.transform.forward, t.transform.position), render.sharedMaterial ? render.sharedMaterial.shader.name : "?", render.enabled));
            }
            r.Info($"{paineis.Count} painéis e placas ativos medidos");

            var objetoCamera = new GameObject("Câmera dos painéis");
            var alvo = new RenderTexture(160, 160, 24);
            var textura = new Texture2D(160, 160, TextureFormat.RGB24, false);
            try
            {
            var camera = objetoCamera.AddComponent<Camera>();
            camera.fieldOfView = 40f; camera.nearClipPlane = .05f; camera.farClipPlane = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.targetTexture = alvo;
            Color32[] Foto()
            {
                RenderTexture.active = alvo;
                camera.Render();
                textura.ReadPixels(new Rect(0, 0, 160, 160), 0, 0);
                textura.Apply(false);
                RenderTexture.active = null;
                return textura.GetPixels32();
            }
            // Material do ponto atingido. Num modelo com parede e vidro na mesma malha, vale o da submalha do triângulo atingido.
            Material MaterialAtingido(RaycastHit h)
            {
                var render = h.collider.GetComponent<Renderer>();
                if (!render) return null;
                var materiais = render.sharedMaterials;
                if (materiais.Length == 1) return materiais[0];
                if (h.collider is MeshCollider malha && malha.sharedMesh && h.triangleIndex >= 0)
                {
                    int indice = h.triangleIndex * 3;
                    for (int s = 0; s < malha.sharedMesh.subMeshCount && s < materiais.Length; s++)
                    {
                        var sub = malha.sharedMesh.GetSubMesh(s);
                        if (indice >= sub.indexStart && indice < sub.indexStart + sub.indexCount) return materiais[s];
                    }
                }
                return materiais.FirstOrDefault(m => m && m.renderQueue >= 2500) ?? materiais.FirstOrDefault();
            }
            bool Opaco(RaycastHit h)
            {
                var material = MaterialAtingido(h);
                return material && material.renderQueue < 2500;
            }

            byte[] Png(Color32[] pixels)
            {
                var copia = new Texture2D(160, 160, TextureFormat.RGB24, false);
                copia.SetPixels32(pixels); copia.Apply(false);
                var png = copia.EncodeToPNG(); Object.Destroy(copia); return png;
            }
            int Diferentes(Color32[] com, Color32[] sem)
            {
                int n = 0;
                for (int i = 0; i < com.Length; i++)
                    if (Mathf.Abs(com[i].r - sem[i].r) + Mathf.Abs(com[i].g - sem[i].g) + Mathf.Abs(com[i].b - sem[i].b) > 24) n++;
                return n;
            }
            // Cada pixel que mudou tem a própria linha de visão até o plano do painel: livre, através de vidro ou através de
            // superfície opaca. O veredito e o controle negativo usam esta mesma conta.
            (int livres, int porVidro, int porOpaco) Classificar(Color32[] com, Color32[] sem, Plane plano)
            {
                int livres = 0, porVidro = 0, porOpaco = 0;
                for (int i = 0; i < com.Length; i++)
                {
                    if (Mathf.Abs(com[i].r - sem[i].r) + Mathf.Abs(com[i].g - sem[i].g) + Mathf.Abs(com[i].b - sem[i].b) <= 24) continue;
                    var raio = camera.ViewportPointToRay(new Vector3((i % 160 + .5f) / 160f, (i / 160 + .5f) / 160f, 0f));
                    if (!plano.Raycast(raio, out var ate)) continue;
                    if (!Physics.Raycast(raio, out var antes, ate - .02f, ~0, QueryTriggerInteraction.Ignore)) livres++;
                    else if (Opaco(antes)) porOpaco++;
                    else porVidro++;
                }
                return (livres, porVidro, porOpaco);
            }
            const int PixelsDeFalha = 12;

            // Controle: de frente, a 2 m e sem nada no meio, a medição precisa enxergar o painel da conversa.
            var conversa = paineis.FirstOrDefault(p => p.nome == "Conversa com o gerente");
            if (conversa.ligar != null)
            {
                var canvasDaConversa = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).First(c => c.name == "Conversa com o gerente");
                var olhoDeControle = conversa.caixa.center - canvasDaConversa.transform.forward * 2f;
                objetoCamera.transform.SetPositionAndRotation(olhoDeControle, Quaternion.LookRotation(conversa.caixa.center - olhoDeControle));
                conversa.ligar(true); var com = Foto();
                conversa.ligar(false); var sem = Foto();
                conversa.ligar(conversa.original);
                int vistos = Diferentes(com, sem);
                r.Check(vistos > PixelsDeFalha, $"controle: sem parede no meio, a medição enxerga o painel da conversa ({vistos} pixels mudam)");

                // Controle negativo: um cubo opaco no meio e o painel forçado a desenhar por cima de tudo (ZTest Always).
                // A mesma classificação do veredito precisa apontar o caso como texto atrás de parede opaca.
                var graficos = canvasDaConversa.GetComponentsInChildren<UnityEngine.UI.Graphic>();
                var materiaisOriginais = graficos.Select(g => g.material).ToArray();
                var forcados = new List<Material>();
                var cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubo.name = "Cubo do controle negativo (painéis)";
                try
                {
                    cubo.transform.SetPositionAndRotation(Vector3.Lerp(olhoDeControle, conversa.caixa.center, .5f), objetoCamera.transform.rotation);
                    cubo.transform.localScale = new Vector3(1.6f, 1.2f, .1f);
                    Physics.SyncTransforms();
                    bool cuboOpaco = Physics.Raycast(olhoDeControle, conversa.caixa.center - olhoDeControle, out var noCubo, 2f, ~0, QueryTriggerInteraction.Ignore)
                        && noCubo.collider.gameObject == cubo && Opaco(noCubo);
                    r.Check(cuboOpaco, "controle negativo: o cubo opaco fica entre a câmera e o painel e a medição o reconhece como opaco");
                    conversa.ligar(true); var semForcar = Foto(); conversa.ligar(false); var semPainel = Foto();
                    var normal = Classificar(semForcar, semPainel, conversa.plano);
                    r.Info($"controle negativo, material normal (UI/Default): {Diferentes(semForcar, semPainel)} pixels mudam, {normal.porOpaco} através de parede opaca");

                    // Jeito 1: a propriedade do UI/Default. Jeito 2, se o Canvas a sobrescrever: GUI/Text Shader, que tem ZTest Always fixo.
                    var jeitos = new (string nome, Func<UnityEngine.UI.Graphic, Material> material)[]
                    {
                        ("UI/Default com unity_GUIZTestMode = Always", g =>
                        {
                            var m = new Material(g.materialForRendering);
                            m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                            return m;
                        }),
                        ("GUI/Text Shader (ZTest Always)", g =>
                        {
                            var m = new Material(Shader.Find("GUI/Text Shader"));
                            m.mainTexture = g.mainTexture;
                            return m;
                        }),
                    };
                    bool apontou = false;
                    foreach (var jeito in jeitos)
                    {
                        for (int i = 0; i < graficos.Length; i++)
                        {
                            var m = jeito.material(graficos[i]);
                            forcados.Add(m);
                            graficos[i].material = m;
                        }
                        conversa.ligar(true); var comForcado = Foto(); conversa.ligar(false); var semForcado = Foto();
                        var conta = Classificar(comForcado, semForcado, conversa.plano);
                        r.Info($"controle negativo, {jeito.nome}: {Diferentes(comForcado, semForcado)} pixels mudam " +
                               $"({conta.livres} com visão livre, {conta.porVidro} através de vidro, {conta.porOpaco} através de parede opaca)");
                        for (int i = 0; i < graficos.Length; i++) graficos[i].material = materiaisOriginais[i];
                        if (conta.porOpaco > PixelsDeFalha) { apontou = true; break; }
                    }
                    r.Check(apontou, apontou ? "controle negativo: texto com ZTest Always atrás de um cubo opaco é apontado como atravessando parede"
                        : "controle negativo: texto forçado por cima de um cubo opaco NÃO foi apontado; a medição está cega");
                }
                finally
                {
                    for (int i = 0; i < graficos.Length; i++) if (graficos[i]) graficos[i].material = materiaisOriginais[i];
                    foreach (var m in forcados) Object.Destroy(m);
                    conversa.ligar(conversa.original);
                    cubo.SetActive(false); // Destroy só vale no fim do quadro: desligado, já não entra nos raios do veredito
                    Object.Destroy(cubo);
                    Physics.SyncTransforms();
                }
            }
            else r.Check(false, "controle: painel \"Conversa com o gerente\" não encontrado");

            var falhas = new List<string>();
            var atrasDeVidro = new HashSet<string>();
            var casosPorPainel = new Dictionary<int, int>();
            int fotos = 0;
            const int limiteDeFotos = 2400, casosPorPainelNoMaximo = 12;
            var predio = PlantaDaTrilha.Predio;
            for (float x = predio.min.x; x <= predio.max.x && fotos < limiteDeFotos; x += 1.5f)
            for (float z = predio.min.z; z <= predio.max.z && fotos < limiteDeFotos; z += 1.5f)
            {
                var pe = new Vector3(x, 0f, z);
                if (!Physics.Raycast(pe + Vector3.up * .6f, Vector3.down, out var chao, 1.2f, ~0, QueryTriggerInteraction.Ignore) || chao.point.y > .5f) continue;
                var cabeca = new Vector3(x, chao.point.y + 1.6f, z);
                if (Physics.CheckSphere(cabeca, .2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                for (int k = 0; k < paineis.Count; k++)
                {
                    var p = paineis[k];
                    var centro = p.caixa.center;
                    var vetor = centro - cabeca;
                    if (vetor.magnitude > 9f || fotos >= limiteDeFotos) continue;
                    casosPorPainel.TryGetValue(k, out var casos);
                    if (casos >= casosPorPainelNoMaximo) continue; // espalha a amostra pelo prédio todo
                    var bateu = Physics.Raycast(cabeca, vetor, out var parede, vetor.magnitude - .05f, ~0, QueryTriggerInteraction.Ignore);
                    if (!bateu) continue;
                    if (!Opaco(parede))
                    {
                        // Livre de parede opaca: o que a pessoa vê através de vidro é visível de verdade. Anota para o relatório.
                        var material = MaterialAtingido(parede);
                        if (material && material.renderQueue >= 2500 && !parede.collider.GetComponent<TextMesh>())
                            atrasDeVidro.Add($"{p.nome} atrás de {parede.collider.name} ({material.name})");
                        continue;
                    }
                    objetoCamera.transform.SetPositionAndRotation(cabeca, Quaternion.LookRotation(vetor));
                    p.ligar(true);
                    var com = Foto();
                    p.ligar(false);
                    var sem = Foto();
                    p.ligar(p.original);
                    fotos += 2;
                    casosPorPainel[k] = casos + 1;
                    int diferentes = Diferentes(com, sem);
                    if (diferentes <= PixelsDeFalha) continue;
                    // O raio do centro bateu em algo opaco, mas o painel é largo: cada pixel que mudou tem a própria linha de
                    // visão. Só conta como "através da parede" o pixel cuja primeira superfície no caminho é opaca; atrás de
                    // vidro (caixilho ao lado) o painel é visível de verdade.
                    var (livres, porVidro, porOpaco) = Classificar(com, sem, p.plano);
                    r.Info($"{p.nome} visto de {Fmt(cabeca)} com o centro atrás de {parede.collider.name}: {diferentes} pixels mudam " +
                           $"({livres} com visão livre, {porVidro} através de vidro, {porOpaco} através de parede opaca); shader {p.shader}");
                    if (porOpaco <= PixelsDeFalha) continue;
                    File.WriteAllBytes($"Logs/paineis-{falhas.Count}-com.png", Png(com));
                    File.WriteAllBytes($"Logs/paineis-{falhas.Count}-sem.png", Png(sem));
                    falhas.Add($"{p.nome} aparece através de {parede.collider.name}, visto de {Fmt(cabeca)} ({porOpaco} pixels atrás de parede opaca)");
                }
                yield return null;
            }
            r.Check(fotos > 0, $"a medição fotografou {fotos / 2} casos de parede opaca entre a pessoa e o painel, cobrindo {casosPorPainel.Count} dos {paineis.Count} painéis e placas");
            r.Check(fotos < limiteDeFotos, $"a amostra percorreu o prédio inteiro antes do limite de {limiteDeFotos} fotos");
            r.Check(falhas.Count == 0, falhas.Count == 0 ? "nenhum painel ou placa aparece através de parede opaca"
                : $"{falhas.Count} casos, por exemplo: {string.Join(" | ", falhas.Take(3))}");
            foreach (var f in falhas.Skip(3).Take(20)) r.Info(f);
            r.Info(atrasDeVidro.Count == 0 ? "nenhum painel visto através de vidro" : $"vistos através de vidro ({atrasDeVidro.Count}): {string.Join(" | ", atrasDeVidro.Take(40))}");

            // Lista exata do que fica: só placas de objetivo (e as do anexo), nenhuma etiqueta de item ou de destino.
            var textos = TextosDasPlacas();
            r.Info($"{textos.Count} placas na cena: {string.Join(" | ", textos.Select(t => t.Replace('\n', ' ')).Distinct().Take(40))}");
            foreach (var trecho in new[] { "SALA 2", "MURAL DO CONHECIMENTO", "SALA DE DESCOMPRESSÃO", "VOLTAR AO PRÉDIO", "BOLICHE", "ARCO" })
                r.Check(textos.Any(t => t.Contains(trecho)), $"a placa \"{trecho}\" existe");
            foreach (var proibido in TextosRemovidos.Concat(new[] { "Livro ", "Cadeira ", "Notebook " }))
                r.Check(!textos.Any(t => t.Contains(proibido)), $"nenhuma placa contém \"{proibido}\"");
            }
            finally
            {
                foreach (var p in paineis) p.ligar(p.original);
                Object.Destroy(objetoCamera);
                Object.Destroy(textura);
                alvo.Release();
                Object.Destroy(alvo);
            }
        }

        /// <summary>
        /// Ata da reunião: nada avança sem a etapa anterior, peças e jogador caídos voltam, e tudo que se pega é alcançável.
        /// Roda antes da porta dos fundos, com o gerente ainda à espera e a porta trancada (LiberarDescompressao não volta atrás).
        /// </summary>
        static IEnumerator ForaDeOrdem(ManagerMission mission, Relatorio r)
        {
            r.Secao("Fora de ordem");
            yield return null;
            var day = mission.day;
            var cabeca = mission.playerHead;
            var cabecaAntes = cabeca.position;
            var gerente = Chao(mission.manager.position);
            var perto = PlantaDaTrilha.ParadaDoGerente + Vector3.up * 1.62f;
            var longe = gerente + (Chao(PlantaDaTrilha.ParadaDoGerente) - gerente).normalized * 6f + Vector3.up * 1.62f;
            r.Check(mission.State == ManagerMissionState.FindManager, $"a seção começa com o gerente à espera ({mission.State})");

            // 1. Sem aproximar, a conversa não começa.
            cabeca.position = longe;
            mission.Interact();
            cabeca.position = cabecaAntes;
            r.Check(mission.State == ManagerMissionState.FindManager, "a 6 m do gerente, interagir não começa a conversa");

            // 3. Sem o gerente, o marcador não pula etapas.
            r.Check(Vector3.Distance(GuiaDaTrilha.Alvo(day.Estado()).Ponto, PlantaDaTrilha.AlvoDoGerente) < .01f, "sem falar com o gerente, o marcador fica sobre ele");

            // 4. Atividades fora de ordem, com o gerente à espera.
            var etapaAntes = day.Estado().Etapa;
            bool portaAntes = day.PortaDosFundosAberta;
            var copo = GameObject.Find("Copo de café");
            var pegaCopo = copo ? copo.GetComponent<XRGrabInteractable>() : null;
            r.Check(pegaCopo, "o copo de café pode ser pego");
            if (pegaCopo)
            {
                var corpo = copo.GetComponent<Rigidbody>();
                var (pos, rot) = (corpo.position, corpo.rotation);
                pegaCopo.selectEntered.Invoke(new SelectEnterEventArgs());
                bool naMao = day.Estado().CafeNaMao;
                Colocar(corpo, PlantaDaTrilha.Pires + Vector3.up * .11f, rot);
                pegaCopo.selectExited.Invoke(new SelectExitEventArgs());
                yield return null;
                yield return null;
                var etapa = day.Estado().Etapa;
                Colocar(corpo, pos, rot);
                r.Check(!naMao && etapa == etapaAntes, $"pegar o café e soltar no pires antes da hora não conta (café na mão: {naMao}; etapa {etapa})");
            }
            var corpos = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            foreach (var (nome, inicio, destino) in new[] {
                ("Livro", PlantaDaTrilha.InicioDosLivros[0], PlantaDaTrilha.DestinoDosLivros[0]),
                ("Cadeira", PlantaDaTrilha.InicioDasCadeiras[0], PlantaDaTrilha.DestinoDasCadeiras[0]),
                ("Notebook", PlantaDaTrilha.InicioDosNotebooks[0], PlantaDaTrilha.DestinoDosNotebooks[0]) })
            {
                var item = corpos.Where(b => b.name == nome).OrderBy(b => Vector3.Distance(b.position, inicio)).FirstOrDefault();
                var pega = item ? item.GetComponent<XRGrabInteractable>() : null;
                if (!pega) { r.Check(false, $"{nome} 1 não encontrado"); continue; }
                var (pos, rot) = (item.position, item.rotation);
                pega.selectEntered.Invoke(new SelectEnterEventArgs());
                Colocar(item, destino, Quaternion.identity);
                pega.selectExited.Invoke(new SelectExitEventArgs());
                yield return null;
                yield return null;
                var etapa = day.Estado().Etapa;
                bool entregue = item.isKinematic || !pega.enabled;
                Colocar(item, pos, rot);
                r.Check(!entregue && etapa == etapaAntes, $"soltar {nome} 1 na marca antes da organização não conta (entregue: {entregue}; etapa {etapa})");
            }
            var porta = Object.FindFirstObjectByType<PortaDeslizante>();
            if (porta)
            {
                porta.Alternar();
                yield return new WaitForSeconds(PortaDeslizante.Duracao + .2f);
                bool aberta = day.DoorOpen;
                cabeca.position = mission.room.transform.position + Vector3.up * 1.6f;
                bool dentro = mission.room.Contains(cabeca.position);
                mission.EvaluatePlayer();
                cabeca.position = cabecaAntes;
                yield return null;
                var etapa = day.Estado().Etapa;
                r.Check(aberta && dentro && mission.State == ManagerMissionState.FindManager && mission.CompletionCount == 0 && etapa == etapaAntes,
                    $"entrar na Sala 2 sem falar com o gerente não conclui a sala (porta aberta: {aberta}; dentro: {dentro}; {mission.State}; etapa {etapa})");
                porta.Alternar();
                yield return new WaitForSeconds(PortaDeslizante.Duracao + .2f);
            }
            else r.Check(false, "porta da Sala 2 não encontrada");
            var lerMural = Peca("LER O MURAL");
            r.Check(lerMural && day.UseStation(lerMural), "o botão Ler o mural responde");
            yield return null;
            yield return null;
            r.Check(!day.Reading && day.Estado().Etapa == etapaAntes, $"Ler o mural antes da hora não abre o painel nem avança (etapa {day.Estado().Etapa})");
            r.Check(day.PortaDosFundosAberta == portaAntes && !day.PortaDosFundosAberta, "nenhuma ação fora de ordem abre a porta dos fundos");
            r.Check(Vector3.Distance(GuiaDaTrilha.Alvo(day.Estado()).Ponto, PlantaDaTrilha.AlvoDoGerente) < .01f, "depois das tentativas, o marcador continua sobre o gerente");

            // 2. Sem estar perto, o diálogo não avança.
            cabeca.position = perto;
            mission.Interact();
            bool emDialogo = mission.State == ManagerMissionState.Dialogue;
            int indice = mission.DialogueIndex;
            cabeca.position = longe;
            mission.Interact();
            bool parado = mission.State == ManagerMissionState.Dialogue && mission.DialogueIndex == indice;
            cabeca.position = cabecaAntes;
            r.Check(emDialogo && parado, $"perto, a conversa começa; longe, o diálogo não avança (fala {mission.DialogueIndex}, {mission.State})");
            mission.RestartMission(); // volta à espera para as seções seguintes
            r.Check(mission.State == ManagerMissionState.FindManager, "a missão volta à espera do gerente");

            // 5. Peça perdida volta.
            var nomes = new[] { "Livro", "Cadeira", "Notebook", "Cartilha de inovação", "Protótipo" };
            var pecas = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Where(b => nomes.Contains(b.name)).ToList();
            var inicioDasPecas = pecas.ToDictionary(b => b, b => b.position);
            foreach (var b in pecas) Colocar(b, new Vector3(b.position.x, -3f, b.position.z), b.rotation);
            yield return new WaitForSeconds(1f);
            var perdidas = pecas.Where(b => Vector3.Distance(b.position, inicioDasPecas[b]) >= .3f).Select(b => $"{b.name} em {Fmt(b.position)}").ToList();
            r.Check(pecas.Count == 8 && perdidas.Count == 0,
                $"{pecas.Count} peças jogadas para y = −3 voltaram ao lugar{(perdidas.Count == 0 ? "" : "; não voltaram: " + string.Join(", ", perdidas))}");

            // 6. Jogador caído volta.
            var raiz = mission.playerRoot;
            var controle = raiz.GetComponent<CharacterController>();
            bool ligado = controle && controle.enabled;
            if (ligado) controle.enabled = false;
            raiz.position = new Vector3(raiz.position.x, -5f, raiz.position.z);
            if (ligado) controle.enabled = true;
            yield return new WaitForSeconds(1f);
            var ondeFicou = new Vector3(mission.playerHead.position.x, raiz.position.y, mission.playerHead.position.z);
            r.Check(Vector3.Distance(ondeFicou, PlantaDaTrilha.Nascimento) < 1f, $"o jogador caído volta ao nascimento ({Fmt(ondeFicou)})");

            // 7. Tudo que se pega é alcançável: há chão livre a até 1 m do lugar de cada peça.
            foreach (var b in pecas)
                r.Check(Caminho(mission, PlantaDaTrilha.Nascimento, Chao(inicioDasPecas[b]), out var d, 1f),
                    $"{b.name} em {Fmt(inicioDasPecas[b])} é alcançável a pé ({d:0.#} m)");
        }

        static void Colocar(Rigidbody corpo, Vector3 posicao, Quaternion giro)
        {
            if (!corpo.isKinematic) { corpo.linearVelocity = Vector3.zero; corpo.angularVelocity = Vector3.zero; }
            corpo.position = posicao;
            corpo.rotation = giro;
            corpo.transform.SetPositionAndRotation(posicao, giro);
            Physics.SyncTransforms();
        }

        static IEnumerator Recuperacao(ManagerMission mission, Relatorio r)
        {
            r.Secao("Objetos perdidos voltam sem recomeçar");
            yield return null;
            foreach (var (nome, inicio, perdido, motivo) in new[] {
                ("Cartilha de inovação", PlantaDaTrilha.Cartilha, new Vector3(2.6f, .05f, -2.03f), "no chão"),
                ("Protótipo", PlantaDaTrilha.Prototipo, new Vector3(2.6f, 2.48f, -2.03f), "alto demais (sobre um apoio)") })
            {
                var corpo = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == nome);
                var pega = corpo ? corpo.GetComponent<XRGrabInteractable>() : null;
                if (!pega) { r.Check(false, $"{nome} não encontrado"); continue; }
                // Apoio parado sob o objeto alto, retirado no fim.
                GameObject apoio = null;
                if (perdido.y > 1f)
                {
                    apoio = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    apoio.name = "Apoio do teste";
                    apoio.transform.position = perdido - Vector3.up * .18f;
                    apoio.transform.localScale = new Vector3(.6f, .1f, .6f);
                }
                Colocar(corpo, perdido, Quaternion.identity);
                yield return new WaitForSeconds(InternshipDay.TempoParaDevolver * .5f);
                bool aindaLa = Vector3.Distance(corpo.position, inicio) > .3f;
                yield return new WaitForSeconds(InternshipDay.TempoParaDevolver * .5f + 1.5f);
                float distancia = Vector3.Distance(corpo.position, inicio);
                if (apoio) Object.Destroy(apoio);
                r.Check(aindaLa, $"{nome} {motivo} não volta antes do prazo");
                r.Check(distancia < .3f, $"{nome} {motivo} volta à origem em até {InternshipDay.TempoParaDevolver + 1.5f:0.#} s (a {distancia:0.00} m)");
            }
            var segurado = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Cartilha de inovação");
            if (segurado)
            {
                var pega = segurado.GetComponent<XRGrabInteractable>();
                var xr = Object.FindFirstObjectByType<XRInteractionManager>();
                var mao = new GameObject("Mão do teste de recuperação");
                mao.AddComponent<SphereCollider>().isTrigger = true;
                var interactor = mao.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor>();
                mao.transform.position = new Vector3(2.6f, .2f, -2.03f);
                yield return null;
                xr.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)interactor, (IXRSelectInteractable)pega);
                yield return new WaitForSeconds(InternshipDay.TempoParaDevolver + 1.5f);
                bool naMao = pega.isSelected;
                float longe = Vector3.Distance(segurado.position, PlantaDaTrilha.Cartilha);
                if (pega.isSelected) xr.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)interactor, (IXRSelectInteractable)pega);
                Object.Destroy(mao);
                r.Check(!naMao || longe > .3f, $"objeto na mão, abaixo da origem, não é tirado da mão (na mão: {naMao}; a {longe:0.00} m da origem)");
            }
        }

        static IEnumerator Simulador(ManagerMission mission, Relatorio r)
        {
            r.Secao("Simulador XR");
            yield return null;
            var simulador = AcharObjeto("Simulador PC - excluido da build");
            r.Check(simulador, "o XR Device Simulator está na cena");
            r.Check(simulador && !simulador.gameObject.activeSelf && simulador.CompareTag("EditorOnly"), "desligado e fora da build");
            r.Check(AcharObjeto("Left Controller") && AcharObjeto("Right Controller"), "os dois controles existem no jogador");
            r.Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.0.11/XR Device Simulator/XR Device Simulator.prefab"),
                "o prefab do simulador existe nos Samples");
        }

        static IEnumerator Orcamento(ManagerMission mission, Relatorio r)
        {
            r.Secao("Orçamento de interface");
            yield return null;
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.WorldSpace).ToList();
            var graficos = canvases.Sum(c => c.GetComponentsInChildren<UnityEngine.UI.Graphic>().Count(g => g.isActiveAndEnabled));
            var luzes = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled);
            var placas = Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.GetComponent<MeshRenderer>().enabled);
            r.Info($"Canvas de mundo ativos: {canvases.Count}; elementos de UI ativos: {graficos}; placas com texto: {placas}; luzes ativas: {luzes}");
            r.Info("Só informa. O custo de verdade se mede no Quest (ver o roteiro).");
        }

        /// <summary>
        /// Solta o item a 5 cm a mais e a 5 cm a menos do limite de encaixe, pelo mesmo caminho do jogo (pegar e soltar).
        /// Roda por último: o encaixe é definitivo (o copo e o livro ficam presos e a etapa avança), então não dá para desfazê-lo
        /// e deixar as outras seções com o expediente intacto.
        /// </summary>
        static IEnumerator Encaixe(ManagerMission mission, Relatorio r)
        {
            r.Secao("Encaixe dos itens");
            yield return null;
            var day = mission.day;
            var etapas = day.Etapas;
            float perto = PlantaDaTrilha.DistanciaDeEncaixe - .05f, longe = PlantaDaTrilha.DistanciaDeEncaixe + .05f;
            var lado = Vector3.right;

            // Café: leva o expediente até a etapa do café pelo caminho de quem joga (mural lido e confirmado).
            etapas.Reiniciar();
            etapas.Concluir(EtapaExpediente.Sala);
            var ler = Peca("LER O MURAL");
            r.Check(ler && day.UseStation(ler), "o botão Ler o mural responde na etapa do mural");
            yield return null; yield return null;
            day.ConfirmReading();
            yield return null; yield return null;
            r.Check(etapas.Em(EtapaExpediente.Cafe), $"mural lido, o expediente está na etapa do café ({etapas.Atual})");
            var copo = GameObject.Find("Copo de café");
            var pegaCopo = copo ? copo.GetComponent<XRGrabInteractable>() : null;
            var corpoDoCopo = copo ? copo.GetComponent<Rigidbody>() : null;
            if (pegaCopo && corpoDoCopo)
            {
                var (inicio, giro) = (corpoDoCopo.position, corpoDoCopo.rotation);
                var pires = PlantaDaTrilha.Pires + Vector3.up * .11f;
                yield return Soltar(pegaCopo, corpoDoCopo, pires + lado * longe, giro);
                float volta = Vector3.Distance(corpoDoCopo.position, PlantaDaTrilha.CopoDeCafe);
                r.Check(!corpoDoCopo.isKinematic && etapas.Em(EtapaExpediente.Cafe) && volta < .1f,
                    $"café solto a {longe * 100:0} cm do pires não encaixa e volta à bancada (etapa {etapas.Atual}, a {volta:0.###} m da bancada, partiu de {Vector3.Distance(inicio, PlantaDaTrilha.CopoDeCafe):0.###} m dela)");
                yield return Soltar(pegaCopo, corpoDoCopo, pires + lado * perto, giro);
                r.Check(corpoDoCopo.isKinematic && etapas.Em(EtapaExpediente.Organizacao),
                    $"café solto a {perto * 100:0} cm do pires encaixa e libera a organização (etapa {etapas.Atual})");
            }
            else r.Check(false, "copo de café não encontrado");

            // Item: o primeiro livro, a etapa já é a da organização.
            var corpos = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            var marcador = Object.FindFirstObjectByType<MarcadorDoObjetivo>(FindObjectsInactive.Include);
            ColocarJogador(mission, PlantaDaTrilha.Nascimento); // fora do anexo, para o marcador estar aceso
            yield return new WaitForSeconds(.3f); // a seção anterior reposicionou itens pelo Rigidbody: o Transform só acompanha no próximo passo da física
            var inicioDoLivro = PlantaDaTrilha.InicioDosLivros[0];
            var livro = corpos.Where(b => b.name == "Livro").OrderBy(b => Vector3.Distance(b.position, inicioDoLivro)).FirstOrDefault();
            var pegaLivro = livro ? livro.GetComponent<XRGrabInteractable>() : null;
            if (marcador && livro && pegaLivro)
            {
                var vazio = AlvoComGerenteConcluido(mission);
                r.Check(vazio.Frase == "Pegar o livro" && corpos.Any(b => b.name == "Livro" && Vector3.Distance(vazio.Ponto, b.position) < .3f),
                    $"organização, mão vazia: o marcador diz \"{vazio.Frase}\" e fica sobre o livro dos fundos (marcador em {Fmt(vazio.Ponto)}; livros: {string.Join(" | ", corpos.Where(b => b.name == "Livro").Select(b => Fmt(b.position)))}; etapa {etapas.Atual})");
                pegaLivro.selectEntered.Invoke(new SelectEnterEventArgs());
                yield return null; yield return null; yield return null;
                var estante = PlantaDaTrilha.DestinoDosLivros[0];
                var comLivro = AlvoComGerenteConcluido(mission);
                r.Check(comLivro.Frase == "Guardar o livro na estante" && Vector3.Distance(comLivro.Ponto, estante) < .15f,
                    $"livro na mão: o marcador diz \"{comLivro.Frase}\" e fica na estante ({Vector3.Distance(comLivro.Ponto, estante):0.###} m do lugar)");
                pegaLivro.selectExited.Invoke(new SelectExitEventArgs());
                yield return null; yield return null;
            }
            else r.Check(false, "marcador ou livro ausente para o teste do marcador na organização");
            if (pegaLivro)
            {
                var (origem, giroDoLivro) = (livro.position, livro.rotation);
                var destino = PlantaDaTrilha.DestinoDosLivros[0];
                var daOutra = PlantaDaTrilha.DestinoDosLivros[1];
                yield return Soltar(pegaLivro, livro, destino + lado * longe, Quaternion.identity);
                r.Check(!livro.isKinematic && pegaLivro.enabled && etapas.Em(EtapaExpediente.Organizacao),
                    $"livro solto a {longe * 100:0} cm da marca não encaixa (preso: {livro.isKinematic})");
                Colocar(livro, origem, giroDoLivro);
                // As duas marcas dos livros são iguais: soltar na que seria do outro livro também vale.
                yield return Soltar(pegaLivro, livro, daOutra + lado * perto, Quaternion.identity);
                r.Check(livro.isKinematic && !pegaLivro.enabled,
                    $"livro solto a {perto * 100:0} cm da marca do outro livro encaixa (preso: {livro.isKinematic})");
            }
            else r.Check(false, "livro não encontrado");

            // Os outros cinco itens, na ordem do jogo (livro, cadeiras, notebooks): o sexto conclui a organização.
            var entregas = new List<(string nome, Vector3 inicio, Vector3 destino)>
            {
                ("Livro", PlantaDaTrilha.InicioDosLivros[1], PlantaDaTrilha.DestinoDosLivros[0]),
                ("Cadeira", PlantaDaTrilha.InicioDasCadeiras[0], PlantaDaTrilha.DestinoDasCadeiras[0]),
                ("Cadeira", PlantaDaTrilha.InicioDasCadeiras[1], PlantaDaTrilha.DestinoDasCadeiras[1]),
                ("Notebook", PlantaDaTrilha.InicioDosNotebooks[0], PlantaDaTrilha.DestinoDosNotebooks[0]),
                ("Notebook", PlantaDaTrilha.InicioDosNotebooks[1], PlantaDaTrilha.DestinoDosNotebooks[1]),
            };
            int entregues = 1;
            // O gerente concluído de verdade: o marcador passa a seguir os itens e a etiqueta pode ser conferida.
            typeof(ManagerMission).GetProperty("State").GetSetMethod(true).Invoke(mission, new object[] { ManagerMissionState.Completed });
            var conferidos = new HashSet<string>();
            foreach (var (nome, inicio, destino) in entregas)
            {
                if ((nome == "Cadeira" || nome == "Notebook") && conferidos.Add(nome))
                {
                    ColocarJogador(mission, ParadaLivre(mission, new Vector3(inicio.x + 2.5f, 0f, inicio.z)));
                    yield return new WaitForSeconds(.6f);
                    r.Check(marcador.EtiquetaVisivel && Distancia2D(marcador.Ponto, inicio) < .3f,
                        $"a 2,5 m do primeiro item ({nome}), a etiqueta do marcador aparece (\"{marcador.Frase}\", marcador em {Fmt(marcador.Ponto)}, visível: {marcador.EtiquetaVisivel})");
                }
                var item = corpos.Where(b => b.name == nome && !b.isKinematic).OrderBy(b => Vector3.Distance(b.position, inicio)).FirstOrDefault();
                var pega = item ? item.GetComponent<XRGrabInteractable>() : null;
                if (!pega) { r.Check(false, $"{nome} em {Fmt(inicio)} não encontrado"); continue; }
                yield return Soltar(pega, item, destino, Quaternion.identity);
                bool preso = item.isKinematic && !pega.enabled;
                if (preso) entregues++;
                r.Check(preso, $"{nome} entregue nos fundos em {Fmt(destino)} ({entregues} de 6)");
            }
            r.Check(entregues == 6 && etapas.Em(EtapaExpediente.Descompressao) && day.PortaDosFundosAberta,
                $"os seis itens entregues concluem a organização e a descompressão está liberada ({entregues} de 6, etapa {etapas.Atual})");
            yield return null; yield return null; yield return null;
            // As cadeiras entregues ficam de frente para a mesa: o encosto está do lado oposto a ela.
            foreach (var cadeira in corpos.Where(b => b.name == "Cadeira"))
            {
                var encosto = cadeira.transform.Find("Encosto");
                var mesaMaisPerto = PlantaDaTrilha.Mesas.OrderBy(m => Distancia2D(m, cadeira.position)).First();
                r.Check(encosto && Distancia2D(encosto.position, mesaMaisPerto) > Distancia2D(cadeira.position, mesaMaisPerto) + .1f,
                    $"cadeira em {Fmt(cadeira.position)}: o assento fica de frente para a mesa e o encosto do lado oposto");
            }
            var noFim = AlvoComGerenteConcluido(mission);
            r.Check(noFim.Frase == "Entrar na descompressão" && Vector3.Distance(noFim.Ponto, PlantaDaTrilha.AlvoDaPortaDaDescompressao) < .01f,
                $"no fim, o marcador diz \"{noFim.Frase}\" e fica sobre a porta da descompressão");
        }

        /// <summary>
        /// O alvo que o marcador teria com o estado de agora e o gerente já concluído: a seção Encaixe não faz a conversa com o
        /// gerente (State só avança pelo diálogo), mas o resto do estado (etapa, item na mão, quantos entregues) é o de verdade.
        /// </summary>
        static AlvoDoMarcador AlvoComGerenteConcluido(ManagerMission mission)
        {
            var estado = mission.day.Estado();
            estado.Gerente = ManagerMissionState.Completed;
            return GuiaDaTrilha.Alvo(estado);
        }

        /// <summary>Pega o item, leva até <paramref name="onde"/> e solta, como as mãos fariam; espera o jogo processar a soltura.</summary>
        static IEnumerator Soltar(XRGrabInteractable pega, Rigidbody corpo, Vector3 onde, Quaternion giro)
        {
            pega.selectEntered.Invoke(new SelectEnterEventArgs());
            Colocar(corpo, onde, giro);
            pega.selectExited.Invoke(new SelectExitEventArgs());
            yield return null;
            yield return null;
        }

        // ------------------------------------------------------------------------------------------- Ajudantes

        /// <summary>
        /// Chão onde um corpo de 0,22 m de raio cabe, o mais perto possível de <paramref name="ponto"/> (a até 1 m, em passos de 10 cm).
        /// Itens soltos no chão ocupam o lugar em que a pessoa "fica" (cadeiras), então a parada é o primeiro chão livre ao lado.
        /// Devolve o próprio ponto se nenhum servir.
        /// </summary>
        static Vector3 ParadaLivre(ManagerMission mission, Vector3 ponto)
        {
            var jogador = mission.playerRoot;
            bool Livre(Vector3 v)
            {
                if (!Physics.Raycast(v + Vector3.up * .6f, Vector3.down, out var chao, 1.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (chao.point.y < -.3f || chao.point.y > .5f || (jogador && chao.collider.transform.IsChildOf(jogador))) return false;
                var baixo = new Vector3(v.x, chao.point.y + .15f + .22f, v.z);
                var alto = new Vector3(v.x, chao.point.y + 1.75f - .22f, v.z);
                return !Physics.OverlapCapsule(baixo, alto, .22f, ~0, QueryTriggerInteraction.Ignore).Any(c => !(jogador && c.transform.IsChildOf(jogador)));
            }
            for (float raio = 0f; raio <= 1f; raio += .1f)
                for (int k = 0; k < (raio == 0f ? 1 : 16); k++)
                {
                    float ang = k * Mathf.PI / 8f;
                    var v = ponto + new Vector3(Mathf.Cos(ang) * raio, 0f, Mathf.Sin(ang) * raio);
                    if (Livre(v)) return v;
                }
            return ponto;
        }

        /// <summary>
        /// Busca em largura numa grade de 20 cm, em quatro direções, com um corpo de 0,22 m de raio e 1,75 m de altura:
        /// chão firme embaixo e espaço livre do degrau (0,15 m) até a cabeça. Ignora gatilhos e o próprio jogador.
        /// O comprimento é o número de passos vezes 0,2 m.
        /// <c>chegada</c>: distância no chão que conta como ter chegado (padrão 0,15 m, menos que uma casa da grade).
        /// </summary>
        static bool Caminho(ManagerMission mission, Vector3 de, Vector3 ate, out float comprimento, float chegada = .15f)
        {
            const float grade = .2f, raio = .22f, altura = 1.75f, degrau = .15f;
            var jogador = mission.playerRoot;
            bool DoJogador(Component c) => jogador && c.transform.IsChildOf(jogador);
            bool Livre(Vector3 v)
            {
                if (!Physics.Raycast(v + Vector3.up * .6f, Vector3.down, out var chao, 1.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (chao.point.y < -.3f || chao.point.y > .5f || DoJogador(chao.collider)) return false;
                var baixo = new Vector3(v.x, chao.point.y + degrau + raio, v.z);
                var alto = new Vector3(v.x, chao.point.y + altura - raio, v.z);
                return !Physics.OverlapCapsule(baixo, alto, raio, ~0, QueryTriggerInteraction.Ignore).Any(c => !DoJogador(c));
            }
            Vector3 Mundo(Vector2Int c) => new Vector3(de.x + c.x * grade, 0f, de.z + c.y * grade);
            var anterior = new Dictionary<Vector2Int, Vector2Int> { [Vector2Int.zero] = Vector2Int.zero };
            var fila = new Queue<Vector2Int>();
            fila.Enqueue(Vector2Int.zero);
            while (fila.Count > 0)
            {
                var c = fila.Dequeue();
                var p = Mundo(c);
                if (new Vector2(p.x - ate.x, p.z - ate.z).magnitude < chegada)
                {
                    int passos = 0;
                    for (var k = c; k != Vector2Int.zero; k = anterior[k]) passos++;
                    comprimento = passos * grade;
                    return true;
                }
                foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    var n = c + d;
                    if (anterior.ContainsKey(n) || Mathf.Abs(n.x) > 150 || Mathf.Abs(n.y) > 150 || !Livre(Mundo(n))) continue;
                    anterior[n] = c;
                    fila.Enqueue(n);
                }
            }
            comprimento = 0f;
            return false;
        }

        static bool AcharObjetoAtivo(string nome) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.name == nome && t.gameObject.activeInHierarchy);

        /// <summary>Objeto da cena pelo nome exato, ativo ou não.</summary>
        static Transform AcharObjeto(string nome) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == nome);

        /// <summary>Textos das placas que saíram (a de descompressão da porta dos fundos sai na etapa da porta de vidro).</summary>
        static readonly string[] TextosRemovidos = { "PRIMEIRO DIA", "MESA DE INOVAÇÃO", "RETIRE O CAFÉ", "ENTREGUE NO PIRES", "ESTANTE", "SALA DE AULA" };

        /// <summary>Texto de toda placa da cena, ativa ou não.</summary>
        static List<string> TextosDasPlacas() =>
            Object.FindObjectsByType<Placa>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(p => p.Frente.text).ToList();

        static bool ExistePlacaCom(string trecho) => TextosDasPlacas().Any(t => t.Contains(trecho));

        /// <summary>Guinada em que a placa foi criada. A placa gira para quem olha; o lado em que a parede a lê é o do repouso.</summary>
        static float Repouso(Transform placa) => placa.GetComponent<Placa>().GuinadaDeRepouso;

        /// <summary>Placa (TextMesh raiz de uma Placa) pelo texto exato, ativa ou não.</summary>
        static Transform AcharPlaca(string texto) =>
            Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == "Placa" && t.text == texto).Select(t => t.transform).FirstOrDefault();

        /// <summary>Peça de um botão de missão (pai das duas faces) pela legenda, ativa ou não.</summary>
        static GameObject Peca(string legenda) =>
            Object.FindObjectsByType<MissionButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(b => b.Peca).FirstOrDefault(p => p && p.name == legenda);

        /// <summary>Porta dos fundos, a que leva para dentro do anexo.</summary>
        static PortaDoAnexo PortaDeIda() =>
            Object.FindObjectsByType<PortaDoAnexo>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => PlantaDaTrilha.Anexo.Contains(p.Chegada + Vector3.up));

        /// <summary>Porta do anexo, a que devolve aos fundos.</summary>
        static PortaDoAnexo PortaDeVolta() =>
            Object.FindObjectsByType<PortaDoAnexo>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => PlantaDaTrilha.Fundos.Contains(p.Chegada + Vector3.up));

        static float GuinadaDaCabeca(Transform cabeca)
        {
            var frente = cabeca.forward;
            frente.y = 0f;
            return frente.sqrMagnitude < 1e-6f ? cabeca.eulerAngles.y : Quaternion.LookRotation(frente).eulerAngles.y;
        }

        static bool NoAnexo(Transform cabeca) => PlantaDaTrilha.Anexo.Contains(new Vector3(cabeca.position.x, 1.6f, cabeca.position.z));
        static bool NosFundos(Transform cabeca) => PlantaDaTrilha.Fundos.Contains(new Vector3(cabeca.position.x, 1.4f, cabeca.position.z));

        static Vector3 Chao(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Distancia2D(Vector3 a, Vector3 b) => Vector3.Distance(Chao(a), Chao(b));

        static Bounds Limites(GameObject raiz)
        {
            var renderers = raiz.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(raiz.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var x in renderers) b.Encapsulate(x.bounds);
            return b;
        }

        /// <summary>
        /// Retângulo da mesa no chão, tirado da caixa da malha no espaço dela: centro, eixo comprido, eixo de profundidade
        /// e as meias medidas. Vale para a mesa girada, ao contrário da caixa alinhada aos eixos do mundo.
        /// </summary>
        static bool RetanguloDaMesa(Transform mesa, Mesh malha, out Vector3 centro, out Vector3 comprido, out Vector3 profundidade,
            out float meioComprido, out float meiaProfundidade)
        {
            centro = comprido = profundidade = Vector3.zero;
            meioComprido = meiaProfundidade = 0f;
            // A malha vem do modelo: em Play, o lote estático troca a malha da cena por uma combinada, com medidas do mundo.
            if (!mesa || !malha) return false;
            var t = mesa;
            var b = malha.bounds;
            centro = Chao(t.TransformPoint(b.center));
            var meios = new[] {
                t.TransformVector(new Vector3(b.extents.x, 0f, 0f)),
                t.TransformVector(new Vector3(0f, b.extents.y, 0f)),
                t.TransformVector(new Vector3(0f, 0f, b.extents.z)) };
            var horizontais = meios.OrderBy(v => Mathf.Abs(v.y)).Take(2).Select(Chao).OrderByDescending(v => v.magnitude).ToArray();
            comprido = horizontais[0].normalized;
            meioComprido = horizontais[0].magnitude;
            profundidade = horizontais[1].normalized;
            meiaProfundidade = horizontais[1].magnitude;
            return true;
        }

        static string Fmt(Vector3 v) => $"({v.x:0.##}; {v.y:0.##}; {v.z:0.##})";
    }
}
