using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using SebraeLab.Missions;
using Object = UnityEngine.Object;

namespace SebraeLab.Editor.Validation
{
    /// <summary>
    /// Joga a missão com o XR Device Simulator ligado (os mesmos controles do Quest 2, simulados no computador) e confere,
    /// pelos dois controles simulados, o que a pessoa faz no óculos: andar com o analógico esquerdo, girar com o direito,
    /// apertar o botão da conversa com o gatilho do raio e abrir a porta da Sala 2 com o gatilho ou o botão lateral (grip).
    /// O Play usa a preferência do menu "5 - Testar com XR Device Simulator"; o teste liga a preferência e a devolve no fim.
    /// </summary>
    [InitializeOnLoad]
    public static class SimuladorXRCheck
    {
        const string Request = "Logs/simulador-xr-check.request";
        const string Report = "Logs/simulador-xr-check.txt";
        const string ExitKey = "SimuladorXRCheck.Exit";
        const string PrefAntesKey = "SimuladorXRCheck.PrefAntes";
        const BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

        sealed class Relatorio
        {
            public readonly StringBuilder Texto = new StringBuilder();
            public int Falhas;
            public void Secao(string nome) => Texto.AppendLine().AppendLine("== " + nome);
            public void Check(bool ok, string m) { if (!ok) Falhas++; Texto.AppendLine((ok ? "OK    " : "FALHA ") + m); }
            public void Info(string m) => Texto.AppendLine("      " + m);
        }

        static SimuladorXRCheck() { EditorApplication.update += Poll; }

        [MenuItem("Sebrae Lab/Verificação/Controles do Quest 2 (simulador XR)")]
        static void Menu() { Directory.CreateDirectory("Logs"); File.WriteAllText(Request, ""); }

        static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    // Em batch (Unity aberto pela linha de comando) a cena da missão não vem aberta, e o teste esperaria
                    // para sempre por um ManagerMission que não existe.
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ManagerMissionSetup.MissionScene)
                        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ManagerMissionSetup.MissionScene);
                    SessionState.SetBool(PrefAntesKey, EditorPrefs.GetBool(ManagerMission.ChaveModoSimuladorXR, false));
                    EditorPrefs.SetBool(ManagerMission.ChaveModoSimuladorXR, true);
                    EditorApplication.EnterPlaymode();
                }
                return;
            }
            var mission = Object.FindFirstObjectByType<ManagerMission>();
            if (!mission || !mission.day) return;
            SessionState.SetBool(ExitKey, File.ReadAllText(Request).Trim() == "sair");
            File.Delete(Request);
            mission.StartCoroutine(Run(mission));
        }

        static IEnumerator Run(ManagerMission mission)
        {
            var r = new Relatorio();
            bool concluiu = false;
            r.Texto.AppendLine("Controles do Quest 2 pelo XR Device Simulator • " + DateTime.Now);
            try
            {
                foreach (var passo in new Func<ManagerMission, Relatorio, IEnumerator>[] { Modo, Locomocao, Conversa, Porta })
                {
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
                EditorPrefs.SetBool(ManagerMission.ChaveModoSimuladorXR, SessionState.GetBool(PrefAntesKey, false));
                r.Texto.AppendLine().AppendLine(r.Falhas == 0 ? "RESULTADO: OK" : $"RESULTADO: FALHA ({r.Falhas})");
                Directory.CreateDirectory("Logs");
                File.WriteAllText(Report, r.Texto.ToString());
                Debug.Log("SimuladorXRCheck\n" + r.Texto);
                if (SessionState.GetBool(ExitKey, false)) EditorApplication.Exit(r.Falhas == 0 ? 0 : 1);
            }
        }

        // ------------------------------------------------------------------------------------------- Simulador e controles

        static XRDeviceSimulator Simulador() => Object.FindFirstObjectByType<XRDeviceSimulator>(FindObjectsInactive.Include);

        static FieldInfo Campo(bool direita) => typeof(XRDeviceSimulator).GetField(direita ? "m_RightControllerState" : "m_LeftControllerState", Privado);

        static void Mexer(bool direita, Func<XRSimulatedControllerState, XRSimulatedControllerState> muda)
        {
            var sim = Simulador();
            var campo = Campo(direita);
            campo.SetValue(sim, muda((XRSimulatedControllerState)campo.GetValue(sim)));
        }

        enum Botao { Gatilho, Lateral }

        /// <summary>Aperta ou solta um botão como o simulador faz: o valor do eixo e o bit em <c>buttons</c> (o XRI lê o bit).</summary>
        static void Apertar(bool direita, Botao botao, bool apertado)
        {
            Mexer(direita, s =>
            {
                if (botao == Botao.Gatilho) { s.trigger = apertado ? 1f : 0f; s = s.WithButton(ControllerButton.TriggerButton, apertado); }
                else { s.grip = apertado ? 1f : 0f; s = s.WithButton(ControllerButton.GripButton, apertado); }
                return s;
            });
        }

        static Transform Controle(bool direita) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == (direita ? "Right Controller" : "Left Controller"));

        /// <summary>Leva a mão simulada até <paramref name="mao"/> (mundo), apontando para <paramref name="alvo"/>; corrige o desvio do ponto de montagem do controle.</summary>
        static IEnumerator Apontar(bool direita, Transform rig, Vector3 mao, Vector3 alvo)
        {
            var giro = Quaternion.Inverse(rig.rotation) * Quaternion.LookRotation((alvo - mao).normalized);
            var local = rig.InverseTransformPoint(mao);
            var controle = Controle(direita);
            for (int i = 0; i < 3; i++)
            {
                var p = local;
                Mexer(direita, s => { s.devicePosition = p; s.deviceRotation = giro; s.isTracked = true; s.trackingState = 3; return s; });
                yield return null; yield return null;
                if (controle) local += rig.InverseTransformVector(mao - controle.position);
            }
        }

        static void Colocar(ManagerMission mission, Vector3 chao, float guinada)
        {
            var rig = mission.playerRoot;
            var cc = rig.GetComponent<CharacterController>();
            bool ligado = cc && cc.enabled;
            if (ligado) cc.enabled = false;
            rig.rotation = Quaternion.Euler(0f, guinada, 0f);
            rig.position += new Vector3(chao.x - mission.playerHead.position.x, 0f, chao.z - mission.playerHead.position.z);
            if (ligado) cc.enabled = true;
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------------------------------- Passos

        static IEnumerator Modo(ManagerMission mission, Relatorio r)
        {
            r.Secao("Modo simulador");
            for (int i = 0; i < 10; i++) yield return null;
            var sim = Simulador();
            r.Check(sim && sim.gameObject.activeInHierarchy, "o XR Device Simulator está ligado no Play");
            r.Check(!mission.GetComponent<DesktopPlayer>(), "o jogador de teclado e mouse (DesktopPlayer) não entrou");
            r.Check(mission.playerRoot && mission.playerRoot.gameObject.activeInHierarchy, "o rig VR está ativo");
            r.Check(sim && typeof(XRDeviceSimulator).GetField("m_LeftControllerDevice", Privado)?.GetValue(sim) != null
                    && typeof(XRDeviceSimulator).GetField("m_RightControllerDevice", Privado)?.GetValue(sim) != null, "os dois controles simulados existem");
            r.Check(Controle(false) && Controle(true), "os objetos Left Controller e Right Controller estão ativos no rig");
            r.Check(Placa.Cabeca == mission.playerHead, "as placas olham para a câmera do rig");
        }

        static IEnumerator Locomocao(ManagerMission mission, Relatorio r)
        {
            r.Secao("Andar e girar");
            var rig = mission.playerRoot;
            // Analógico esquerdo para a frente: anda.
            var antes = rig.position;
            Mexer(false, s => { s.primary2DAxis = new Vector2(0f, 1f); return s; });
            yield return new WaitForSeconds(1f);
            Mexer(false, s => { s.primary2DAxis = Vector2.zero; return s; });
            yield return null;
            float andou = Vector3.Distance(new Vector3(antes.x, 0f, antes.z), new Vector3(rig.position.x, 0f, rig.position.z));
            r.Check(andou > .3f, $"analógico esquerdo para a frente anda ({andou:0.##} m em 1 s)");
            // Analógico direito para o lado: gira (o giro de 45° é por clique, então só confere que o ângulo mudou).
            float giroAntes = rig.eulerAngles.y;
            Mexer(true, s => { s.primary2DAxis = new Vector2(1f, 0f); return s; });
            yield return new WaitForSeconds(.5f);
            Mexer(true, s => { s.primary2DAxis = Vector2.zero; return s; });
            yield return new WaitForSeconds(.3f);
            float girou = Mathf.Abs(Mathf.DeltaAngle(giroAntes, rig.eulerAngles.y));
            r.Check(girou > 20f, $"analógico direito para o lado gira o jogador ({girou:0.#}°)");
        }

        static IEnumerator Conversa(ManagerMission mission, Relatorio r)
        {
            r.Secao("Conversa com o gatilho");
            var rig = mission.playerRoot;
            Colocar(mission, PlantaDaTrilha.ParadaDoGerente, Quaternion.LookRotation(PlantaDaTrilha.Gerente - PlantaDaTrilha.ParadaDoGerente).eulerAngles.y);
            yield return new WaitForSeconds(.5f);
            var botao = mission.conversationButton;
            r.Check(botao && botao.gameObject.activeInHierarchy, "o botão da conversa aparece perto do gerente");
            if (!botao) yield break;
            int apertos = 0;
            for (int i = 0; i < mission.dialogue.Length + 2 && mission.State != ManagerMissionState.FindRoom; i++)
            {
                var cabeca = mission.playerHead.position;
                var mao = cabeca + rig.right * .25f + Vector3.down * .3f + rig.forward * .25f;
                yield return Apontar(true, rig, mao, botao.transform.position);
                Apertar(true, Botao.Gatilho, true);
                yield return new WaitForSeconds(.25f);
                Apertar(true, Botao.Gatilho, false);
                yield return new WaitForSeconds(.4f);
                apertos++;
                if (i == 0) r.Check(mission.State == ManagerMissionState.Dialogue, $"o gatilho no botão aponta a conversa (estado {mission.State})");
            }
            r.Check(mission.State == ManagerMissionState.FindRoom, $"{apertos} toques de gatilho levam da conversa ao objetivo da Sala 2 (estado {mission.State})");
        }

        static IEnumerator Porta(ManagerMission mission, Relatorio r)
        {
            r.Secao("Porta com o gatilho e o botão lateral");
            var rig = mission.playerRoot;
            var porta = GameObject.Find("Porta • sala do estagiário");
            r.Check(porta, "a porta da Sala 2 existe");
            if (!porta) yield break;
            Colocar(mission, PlantaDaTrilha.ParadaDaPortaDaSala2, 270f);
            yield return new WaitForSeconds(.4f);
            var alvo = PlantaDaTrilha.PortaDaSala2;
            var cabeca = mission.playerHead.position;
            var mao = cabeca + rig.right * .25f + Vector3.down * .3f + rig.forward * .25f;
            yield return Apontar(true, rig, mao, alvo);
            // O gatilho sozinho, que é o que a maioria aperta, abre.
            bool antes = mission.day.DoorOpen;
            Apertar(true, Botao.Gatilho, true);
            yield return new WaitForSeconds(.3f);
            Apertar(true, Botao.Gatilho, false);
            yield return new WaitForSeconds(.8f);
            r.Check(!antes && mission.day.DoorOpen, $"o gatilho no raio abre a porta (antes {antes}, depois {mission.day.DoorOpen})");
            // Aberta, a folha desliza para o lado e o raio passa direto: fecha por código para repetir com o botão lateral.
            var folha = porta.GetComponent<PortaDeslizante>();
            folha.Alternar();
            yield return new WaitForSeconds(PortaDeslizante.Duracao + .4f);
            r.Check(!mission.day.DoorOpen && !folha.Aberta, "a porta fechou para repetir o teste");
            // O botão lateral também abre.
            Apertar(true, Botao.Lateral, true);
            yield return new WaitForSeconds(.3f);
            Apertar(true, Botao.Lateral, false);
            yield return new WaitForSeconds(.8f);
            r.Check(mission.day.DoorOpen, $"o botão lateral (grip) no raio abre a porta (depois {mission.day.DoorOpen})");
            // Os dois juntos contam como um aperto só: de porta fechada, termina aberta (duas trocas a deixariam fechada).
            folha.Alternar();
            yield return new WaitForSeconds(PortaDeslizante.Duracao + .4f);
            Apertar(true, Botao.Lateral, true);
            Apertar(true, Botao.Gatilho, true);
            yield return new WaitForSeconds(.3f);
            Apertar(true, Botao.Gatilho, false);
            Apertar(true, Botao.Lateral, false);
            yield return new WaitForSeconds(.8f);
            r.Check(mission.day.DoorOpen, $"lateral e gatilho juntos mudam a porta uma vez só (aberta: {mission.day.DoorOpen})");
        }
    }
}
