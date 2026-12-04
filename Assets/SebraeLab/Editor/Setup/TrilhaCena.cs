using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SebraeLab.Missions;
using Object = UnityEngine.Object;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Ajusta a cena da missão para a trilha dentro do prédio: leva o gerente e a caixa de conversa para a frente de quem
    /// nasce, fecha a fachada com uma parede transparente medida a partir da malha do vidro e retira a divisória da Sala 2, leva a geladeira ao nicho da copa,
    /// monta o cubículo novo, desliga a porta de vidro dos fundos e dá fundo claro, borda azul e letra escura às caixas de texto do gerente. Pode ser rodado de novo: refaz a parede e regrava as posições.
    /// </summary>
    public static class TrilhaCena
    {
        [MenuItem("Sebrae Lab/Trilha/Ajustar cena")]
        public static void AjustarCena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Pare o Play antes de ajustar a cena.");
            // OpenScene descarta alterações não salvas da cena aberta; em lote não há ninguém para perguntar.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new InvalidOperationException("Cancelado: a cena aberta tem alterações não salvas.");
            var cena = EditorSceneManager.OpenScene(ManagerMissionSetup.MissionScene);
            var missao = Object.FindFirstObjectByType<ManagerMission>();
            if (!missao || !missao.manager) throw new InvalidOperationException("ManagerMission ou gerente ausente na cena.");
            missao.conversationDistance = 4f; // a cena guarda o valor serializado (antes 2,2) e vence o padrão do código
            missao.manager.SetPositionAndRotation(PlantaDaTrilha.Gerente, Quaternion.Euler(0f, PlantaDaTrilha.GuinadaDoGerente, 0f));
            Achar("Ponto do gerente").position = PlantaDaTrilha.Gerente + Vector3.up * .008f;
            DeFrenteParaQuemChega(Achar("Identificacao do gerente"), PlantaDaTrilha.IdentificacaoDoGerente);
            DeFrenteParaQuemChega(Achar("Conversa com o gerente"), PlantaDaTrilha.CaixaDeConversa);
            EstilizarCaixas(missao);
            Achar("Jogador VR - Recepcao").SetPositionAndRotation(PlantaDaTrilha.Nascimento, Quaternion.Euler(0f, PlantaDaTrilha.GuinadaDoNascimento, 0f));
            PosicionarMesaDoGerente();
            MontarFachada();
            RemoverDivisoriaDaSala2();
            MoverGeladeira();
            MontarCubiculo();
            MontarFechamentos();
            Achar(PlantaDaTrilha.NomeDasBarrasDaCopa).gameObject.SetActive(false); // as barras verticais diante da copa
            // A porta de vidro dos fundos sai de cena: só a porta da descompressão fica travada até o fim do expediente.
            Achar(PlantaDaTrilha.NomeDaPortaDeVidro).gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Debug.Log("SEBRAE_TRILHA_CENA_AJUSTADA");
        }

        public static void RodarPelaLinhaDeComando()
        {
            try { AjustarCena(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogError(e); EditorApplication.Exit(1); }
        }

        /// <summary>
        /// Devolve a mesa da recepção à pose que ela tem no modelo do prédio, com a raiz onde o EnvironmentSetup a pôs. O
        /// gerente fica atrás dela, pelas medidas da planta. Pode ser rodado de novo.
        /// </summary>
        static void PosicionarMesaDoGerente()
        {
            var mesa = Achar(PlantaDaTrilha.NomeDaMesaDoGerente);
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(PlantaDaTrilha.ModeloDoPredio);
            if (!modelo) throw new InvalidOperationException("Modelo do prédio ausente: " + PlantaDaTrilha.ModeloDoPredio);
            var original = modelo.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == PlantaDaTrilha.NomeDaMesaDoGerente);
            if (!original) throw new InvalidOperationException("A mesa não está no modelo do prédio: " + PlantaDaTrilha.NomeDaMesaDoGerente);
            mesa.SetPositionAndRotation(PlantaDaTrilha.OrigemDoModelo + (original.position - modelo.transform.position), original.rotation);
        }

        /// <summary>
        /// Aponta a malha visível, a colisão das paredes e o piso do prédio para cópias sem a divisória da Sala 2 (ver
        /// DivisoriaDaSala2). Sempre parte das malhas originais, então pode ser rodado de novo.
        /// </summary>
        static void RemoverDivisoriaDaSala2()
        {
            var visivel = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(m => m.name == PlantaDaTrilha.NomeDaBase);
            if (!visivel) throw new InvalidOperationException("Objeto da malha Base ausente na cena: " + PlantaDaTrilha.NomeDaBase);
            var colisores = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var paredes = colisores.FirstOrDefault(c => c.name == PlantaDaTrilha.NomeDaColisaoDasParedes);
            if (!paredes) throw new InvalidOperationException("Colisão das paredes ausente na cena: " + PlantaDaTrilha.NomeDaColisaoDasParedes);
            var piso = colisores.FirstOrDefault(c => c.name == PlantaDaTrilha.NomeDoPisoCaminhavel);
            if (!piso) throw new InvalidOperationException("Piso caminhável ausente na cena: " + PlantaDaTrilha.NomeDoPisoCaminhavel);
            DivisoriaDaSala2.Aplicar(visivel, paredes, piso);
        }

        /// <summary>Põe a geladeira no nicho da copa: caixa centrada em z −2,385 e o fundo encostado na face da parede oeste (x −5,66). Pode ser rodado de novo.</summary>
        static void MoverGeladeira()
        {
            var g = Achar("Geladeira");
            var caixa = LimitesDoObjeto(g.gameObject);
            g.position += new Vector3(PlantaDaTrilha.FaceOesteDoNicho - caixa.min.x, 0f, PlantaDaTrilha.CentroDoNichoEmZ - caixa.center.z); // a caixa, não o pivô
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Blocos de parede com o material das paredes do prédio: a verga sobre a porta da Sala 2 e o fechamento do vão da Sala B.
        /// Pode ser rodado de novo: apaga a raiz da rodada anterior.
        /// </summary>
        static void MontarFechamentos()
        {
            var antiga = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == PlantaDaTrilha.NomeDosFechamentos);
            if (antiga) Object.DestroyImmediate(antiga.gameObject);
            var paredes = AssetDatabase.LoadAssetAtPath<Material>("Assets/SebraeLab/Environment/Materials/Paredes.mat");
            if (!paredes) throw new InvalidOperationException("Material das paredes ausente.");
            var raiz = new GameObject(PlantaDaTrilha.NomeDosFechamentos).transform;
            foreach (var (nome, limites) in new[] { ("Verga da porta da Sala 2", PlantaDaTrilha.VergaDaPorta), ("Parede do vão da Sala B", PlantaDaTrilha.FechamentoDaSalaB) })
            {
                var bloco = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bloco.name = nome;
                bloco.transform.SetParent(raiz, false);
                bloco.transform.position = limites.center;
                bloco.transform.localScale = limites.size;
                bloco.GetComponent<MeshRenderer>().sharedMaterial = paredes;
                GameObjectUtility.SetStaticEditorFlags(bloco, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
            Physics.SyncTransforms();
        }

        static Bounds LimitesDoObjeto(GameObject o)
        {
            var rs = o.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// Desliga o cubículo pequeno da Sala 2 e põe uma cópia do cubículo da recepção (Area de Trabalho 1, Cube.012, .013 e .014)
        /// centrada em (0,0175; −1,955), com as mesmas distâncias entre as peças e a mesma orientação. A malha tem parede completa
        /// ao norte, ao sul e a oeste e a leste só sobra um trecho de parede de 0,41 m², que é o lado aberto (faces externas medidas: 3,11, 3,11, 3,71 e 0,41 m²): a abertura é para
        /// leste, longe da parede da Sala 2 (ao sul do cubículo), então a cópia não gira.
        /// Pode ser rodado de novo: apaga as cópias da rodada anterior antes de copiar.
        /// </summary>
        static void MontarCubiculo()
        {
            foreach (var nome in new[] { "Area de Trabalho 2", "Cube.005", "Cube.018", "Cube.026" }) Achar(nome).gameObject.SetActive(false);
            // Apaga cópias de uma rodada anterior (antes de achar os originais, para que Achar nunca devolva uma cópia).
            foreach (var antiga in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .Where(t => t.name.EndsWith(PlantaDaTrilha.SufixoDoCubiculo)).ToList()) Object.DestroyImmediate(antiga.gameObject);
            var originais = new[] { "Area de Trabalho 1", "Cube.012", "Cube.013", "Cube.014" }.Select(n => Achar(n)).ToArray();
            var caixa = LimitesDoObjeto(originais[0].gameObject);
            var deslocamento = new Vector3(PlantaDaTrilha.CentroDoCubiculoNovo.x - caixa.center.x, 0f, PlantaDaTrilha.CentroDoCubiculoNovo.z - caixa.center.z);
            foreach (var o in originais)
            {
                var copia = Object.Instantiate(o.gameObject, o.parent);
                copia.name = o.name + PlantaDaTrilha.SufixoDoCubiculo;
                copia.transform.position += deslocamento;
                copia.SetActive(true);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Põe uma placa ou caixa no lugar e a vira para ser lida por quem chega à parada do gerente.</summary>
        static void DeFrenteParaQuemChega(Transform placa, Vector3 posicao)
        {
            var leitura = posicao - PlantaDaTrilha.ParadaDoGerente;
            leitura.y = 0f;
            placa.rotation = Quaternion.LookRotation(leitura);
            // Numa RectTransform fora de Canvas, a cena grava x e y em anchoredPosition: mexer só em position não fica salvo.
            var local = placa.parent ? placa.parent.InverseTransformPoint(posicao) : posicao;
            if (placa is RectTransform retangulo) retangulo.anchoredPosition3D = local;
            else placa.localPosition = local;
        }

        /// <summary>
        /// Fundo claro com borda azul, texto escuro e letra maior na caixa de conversa, na placa do gerente e no painel de missão
        /// concluída. Pode ser rodado de novo: reaproveita o objeto "Fundo". Não roda de novo o ManagerMissionSetup.
        /// </summary>
        static void EstilizarCaixas(ManagerMission missao)
        {
            ComBordaAzul((RectTransform)Achar("Conversa com o gerente"));
            Estilo(missao.objectiveText, PlantaDaTrilha.LetraDoTitulo, PlantaDaTrilha.AzulDaMarca);
            Estilo(missao.dialogueText, PlantaDaTrilha.LetraDaFala, PlantaDaTrilha.TextoDaCaixa);
            Estilo(missao.proximityText, PlantaDaTrilha.LetraDoAviso, PlantaDaTrilha.AvisoDaCaixa);
            EstilizarBotao(missao.conversationButton);
            // A fala mais longa precisa caber no campo de texto; se não couber, o aviso pede para aumentar o campo e a caixa.
            var campo = missao.dialogueText.rectTransform;
            var gerador = new TextGenerator();
            var ajustes = missao.dialogueText.GetGenerationSettings(new Vector2(campo.rect.width, 0f));
            float maior = 0f;
            foreach (var fala in missao.dialogue) maior = Mathf.Max(maior, gerador.GetPreferredHeight(fala, ajustes) / missao.dialogueText.pixelsPerUnit);
            if (maior > campo.rect.height) Debug.LogWarning($"Fala de {maior:0} px não cabe no campo de {campo.rect.height:0} px: aumentar o campo e a caixa e conferir o ângulo de cobertura da Abertura.");

            var identificacao = (RectTransform)Achar("Identificacao do gerente");
            ComBordaAzul(identificacao);
            Estilo(identificacao.GetComponentInChildren<UnityEngine.UI.Text>(true), PlantaDaTrilha.LetraDaPlaca, PlantaDaTrilha.TextoDaCaixa);

            if (!missao.completionPanel) return;
            var concluida = (RectTransform)missao.completionPanel.transform;
            ComBordaAzul(concluida);
            foreach (var texto in concluida.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                var botao = texto.GetComponentInParent<UnityEngine.UI.Button>(true);
                if (botao) continue; // a letra do botão é tratada com o botão
                // O título (primeiro texto) leva o azul da marca, como o título da conversa; a mensagem, o azul-marinho.
                Estilo(texto, texto.fontSize, texto.name == "Titulo" ? PlantaDaTrilha.AzulDaMarca : PlantaDaTrilha.TextoDaCaixa);
            }
            foreach (var botao in concluida.GetComponentsInChildren<UnityEngine.UI.Button>(true)) EstilizarBotao(botao);
        }

        static void Estilo(UnityEngine.UI.Text texto, int tamanho, Color cor)
        {
            if (!texto) return;
            texto.fontSize = tamanho;
            texto.color = cor;
        }

        /// <summary>Botão azul da marca, mais claro em foco ou apertado, com letra branca.</summary>
        static void EstilizarBotao(UnityEngine.UI.Button botao)
        {
            if (!botao) return;
            if (botao.targetGraphic is UnityEngine.UI.Image imagem) imagem.color = PlantaDaTrilha.AzulDaMarca;
            // Em jogo quem pinta o botão é o MissionButton (a transição do Button fica em Nenhuma), então o estilo vai nele.
            var pintor = botao.GetComponent<MissionButton>();
            if (!pintor) pintor = botao.gameObject.AddComponent<MissionButton>();
            pintor.corNormal = PlantaDaTrilha.AzulDaMarca;
            pintor.corHover = PlantaDaTrilha.AzulDeDestaque;
            pintor.corPressionado = PlantaDaTrilha.AzulDeDestaque;
            pintor.corBloqueado = PlantaDaTrilha.AzulDoBotaoBloqueado;
            pintor.textoNormal = Color.white;
            pintor.textoPressionado = Color.white;
            EditorUtility.SetDirty(pintor);
            Estilo(botao.GetComponentInChildren<UnityEngine.UI.Text>(true), PlantaDaTrilha.LetraDoBotao, Color.white);
        }

        /// <summary>O painel vira a borda azul; um filho "Fundo" claro, recuado 12 px, fica atrás de tudo.</summary>
        static void ComBordaAzul(RectTransform painel)
        {
            var borda = painel.GetComponent<UnityEngine.UI.Image>();
            if (!borda) borda = painel.gameObject.AddComponent<UnityEngine.UI.Image>();
            borda.sprite = null;
            borda.color = PlantaDaTrilha.AzulDaMarca;
            var existente = painel.Find(PlantaDaTrilha.NomeDoFundoDaCaixa);
            var fundo = existente ? (RectTransform)existente
                : new GameObject(PlantaDaTrilha.NomeDoFundoDaCaixa, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            fundo.SetParent(painel, false);
            fundo.anchorMin = Vector2.zero; fundo.anchorMax = Vector2.one;
            fundo.offsetMin = new Vector2(PlantaDaTrilha.BordaDaCaixa, PlantaDaTrilha.BordaDaCaixa);
            fundo.offsetMax = new Vector2(-PlantaDaTrilha.BordaDaCaixa, -PlantaDaTrilha.BordaDaCaixa);
            var imagem = fundo.GetComponent<UnityEngine.UI.Image>();
            imagem.color = PlantaDaTrilha.FundoDaCaixa;
            imagem.raycastTarget = false;
            fundo.SetAsFirstSibling();
        }

        static Transform Achar(string nome)
        {
            var t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == nome);
            if (!t) throw new InvalidOperationException("Objeto ausente na cena: " + nome);
            return t;
        }

        /// <summary>
        /// Raios horizontais a 1,2 m, de grau em grau, do nascimento contra uma cópia temporária do colisor do vidro.
        /// Os pontos achados, em ordem, viram trechos de colisor de 2,8 m. Onde o raio não acha vidro (o vão da porta),
        /// os pontos vizinhos se ligam direto. As duas pontas avançam 0,3 m para encostar nas paredes.
        /// </summary>
        static void MontarFachada()
        {
            var antiga = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == PlantaDaTrilha.NomeDaFachada);
            if (antiga) Object.DestroyImmediate(antiga.gameObject);
            var entrada = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(m => m.name == PlantaDaTrilha.NomeDaEntrada);
            if (!entrada) throw new InvalidOperationException("Vidro da recepção ausente: '" + PlantaDaTrilha.NomeDaEntrada + "'");
            var temporario = entrada.gameObject.AddComponent<MeshCollider>();
            temporario.sharedMesh = entrada.sharedMesh;
            Physics.SyncTransforms();
            var pontos = new List<Vector3>();
            var origem = PlantaDaTrilha.Nascimento + Vector3.up * 1.2f;
            for (int grau = -90; grau <= 270; grau++)
            {
                var direcao = Quaternion.Euler(0f, grau, 0f) * Vector3.forward;
                if (temporario.Raycast(new Ray(origem, direcao), out var hit, 15f))
                    pontos.Add(new Vector3(hit.point.x, 0f, hit.point.z));
            }
            Object.DestroyImmediate(temporario);
            if (pontos.Count < 10) throw new InvalidOperationException($"Só {pontos.Count} pontos do vidro achados; confira o objeto Entrada.");
            pontos[0] += (pontos[0] - pontos[1]).normalized * .3f;
            int ultimo = pontos.Count - 1;
            pontos[ultimo] += (pontos[ultimo] - pontos[ultimo - 1]).normalized * .3f;

            var raiz = new GameObject(PlantaDaTrilha.NomeDaFachada).transform;
            int trechos = 0;
            for (int i = 1; i < pontos.Count; i++)
            {
                var a = pontos[i - 1];
                var b = pontos[i];
                float comprimento = Vector3.Distance(a, b);
                if (comprimento < .01f) continue;
                var trecho = new GameObject("Trecho " + (++trechos)).transform;
                trecho.SetParent(raiz, false);
                trecho.SetPositionAndRotation((a + b) / 2f, Quaternion.LookRotation(b - a));
                var caixa = trecho.gameObject.AddComponent<BoxCollider>();
                caixa.center = new Vector3(0f, 1.4f, 0f);
                caixa.size = new Vector3(.1f, 2.8f, comprimento + .05f);
            }
            Debug.Log($"Fachada: {pontos.Count} pontos do vidro, {trechos} trechos de colisor");
        }
    }
}
