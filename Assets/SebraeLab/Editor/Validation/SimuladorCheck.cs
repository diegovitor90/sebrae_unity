using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using SebraeLab.Missions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Verifica em Play o modo "5 - Testar com XR Device Simulator": o XR Origin (prefab do Starter Assets) fica ligado,
    /// o simulador cria a cabeça e os dois controles, e os modelos dos controles aparecem perto da cabeça.
    /// Pedido: menu ou Logs/simulador-check.request (conteúdo "sair" fecha o editor). Resultado: Logs/simulador-check.txt.
    /// A escolha do modo (EditorPrefs) volta ao que era antes no fim.
    /// </summary>
    [InitializeOnLoad]
    public static class SimuladorCheck
    {
        const string Request = "Logs/simulador-check.request";
        const string Report = "Logs/simulador-check.txt";
        const string ExitKey = "SimuladorCheck.Exit";
        const string PrefAntesKey = "SimuladorCheck.PrefAntes";
        const string EmAndamentoKey = "SimuladorCheck.EmAndamento";

        static SimuladorCheck() { EditorApplication.update += Poll; }

        [MenuItem("Sebrae Lab/Verificação/XR Device Simulator")]
        static void Menu() { Directory.CreateDirectory("Logs"); File.WriteAllText(Request, ""); }

        static void Poll()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(EmAndamentoKey, false)) return;
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { File.Delete(Request); return; }
                SessionState.SetBool(EmAndamentoKey, true);
                SessionState.SetBool(PrefAntesKey, EditorPrefs.GetBool(ManagerMission.ChaveModoSimuladorXR, false));
                SessionState.SetBool(ExitKey, File.ReadAllText(Request).Trim() == "sair");
                EditorPrefs.SetBool(ManagerMission.ChaveModoSimuladorXR, true);
                // Sem janela (modo batch) a Game view nunca tem foco, e o Input System mandaria a entrada dos aparelhos
                // simulados para o editor, não para o jogo. Só nesta verificação, e só em memória, toda entrada vai
                // para o jogo, como acontece quando alguém clica na Game view.
                if (Application.isBatchMode)
                {
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    // Sem foco, o padrão (ResetAndDisableNonBackgroundDevices) desliga os aparelhos simulados.
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                }
                if (SceneManager.GetActiveScene().path != ManagerMissionSetup.MissionScene) EditorSceneManager.OpenScene(ManagerMissionSetup.MissionScene);
                EditorApplication.EnterPlaymode();
                return;
            }
            var mission = Object.FindFirstObjectByType<ManagerMission>();
            if (!mission || !mission.day) return;
            File.Delete(Request);
            mission.StartCoroutine(Run(mission));
        }

        static IEnumerator Run(ManagerMission mission)
        {
            var texto = new StringBuilder("XR Device Simulator • " + System.DateTime.Now + "\n\n");
            int falhas = 0;
            void Check(bool ok, string m) { if (!ok) falhas++; texto.AppendLine((ok ? "OK    " : "FALHA ") + m); }
            void Info(string m) => texto.AppendLine("      " + m);

            // O simulador precisa de alguns quadros para criar os aparelhos e o XR Origin para ligar os controles.
            yield return new WaitForSecondsRealtime(2f);

            var simulador = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == ManagerMission.NomeDoSimulador);
            Check(simulador && simulador.gameObject.activeInHierarchy, "o XR Device Simulator está ligado");
            Check(!mission.GetComponent("DesktopPlayer"), "o jogador PC (WASD) não foi criado");
            var rig = mission.playerRoot;
            Check(rig && rig.gameObject.activeInHierarchy, $"o XR Origin está ligado ({(rig ? rig.name : "nenhum")})");
            var origem = rig ? rig.GetComponent<Unity.XR.CoreUtils.XROrigin>() : null;
            Check(origem, "o jogador é um XR Origin (prefab XR Origin (XR Rig) do Starter Assets)");
            var camera = mission.playerHead ? mission.playerHead.GetComponent<Camera>() : null;
            Check(camera && camera.isActiveAndEnabled, "a câmera da cabeça está ligada");

            var aparelhos = InputSystem.devices.Select(d => d.GetType().Name).ToList();
            Info("Aparelhos de entrada: " + string.Join(", ", aparelhos));
            Check(aparelhos.Count(n => n.Contains("XRSimulatedController")) >= 2, "o simulador criou os dois controles");
            Check(aparelhos.Any(n => n.Contains("XRSimulatedHMD")), "o simulador criou a cabeça (HMD)");
            foreach (var d in InputSystem.devices.OfType<UnityEngine.InputSystem.XR.XRController>())
                Info($"{d.GetType().Name} [{string.Join(",", d.usages)}] isTracked={d.isTracked.isPressed} trackingState={d.trackingState.ReadValue()} pos={d.devicePosition.ReadValue()}");
            var sim = simulador ? simulador.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulator>(true) : null;
            if (sim)
            {
                var campo = typeof(UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulator).GetField("m_LeftControllerState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var estado = campo != null ? campo.GetValue(sim) : null;
                var rastreado = estado?.GetType().GetField("isTracked")?.GetValue(estado);
                var posicao = estado?.GetType().GetField("devicePosition")?.GetValue(estado);
                Info($"Componente XRDeviceSimulator: enabled={sim.enabled} ativo={sim.isActiveAndEnabled} • estado interno do controle esquerdo: isTracked={rastreado} pos={posicao}");
            }
            else Info("Componente XRDeviceSimulator não encontrado no objeto do simulador");
            foreach (var h in InputSystem.devices.OfType<UnityEngine.InputSystem.XR.XRHMD>())
                Info($"{h.GetType().Name} isTracked={h.isTracked.isPressed} pos={h.centerEyePosition.ReadValue()}");
            Info("editorInputBehaviorInPlayMode=" + InputSystem.settings.editorInputBehaviorInPlayMode + " • backgroundBehavior=" + InputSystem.settings.backgroundBehavior
#if ENABLE_VR
                 + " • ENABLE_VR=sim"
#else
                 + " • ENABLE_VR=NÃO"
#endif
                 + " • alvo=" + EditorUserBuildSettings.activeBuildTarget);
            Info("Modo de entrada do XRInputModalityManager: " + UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager.currentInputMode.Value
                 + $" • foco={Application.isFocused} • batch={Application.isBatchMode}");

            foreach (var lado in new[] { "Left Controller", "Right Controller" })
            {
                var controle = rig ? rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == lado) : null;
                Check(controle && controle.gameObject.activeInHierarchy, $"{lado} está ligado");
                if (!controle) continue;
                var modelos = controle.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToList();
                Check(modelos.Count > 0, $"{lado} tem modelo visível ({modelos.Count} renderers: {string.Join(", ", modelos.Take(4).Select(r => r.name))})");
                float distancia = mission.playerHead ? Vector3.Distance(controle.position, mission.playerHead.position) : -1f;
                Check(distancia > .05f && distancia < 1.5f, $"{lado} fica perto da cabeça (a {distancia:0.00} m)");
            }

            texto.AppendLine().AppendLine(falhas == 0 ? "RESULTADO: OK" : $"RESULTADO: FALHA ({falhas})");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Report, texto.ToString());
            Debug.Log("SimuladorCheck\n" + texto);

            EditorPrefs.SetBool(ManagerMission.ChaveModoSimuladorXR, SessionState.GetBool(PrefAntesKey, false));
            SessionState.SetBool(EmAndamentoKey, false);
            bool sair = SessionState.GetBool(ExitKey, false);
            EditorApplication.ExitPlaymode();
            if (sair) EditorApplication.Exit(falhas == 0 ? 0 : 1);
        }
    }
}
