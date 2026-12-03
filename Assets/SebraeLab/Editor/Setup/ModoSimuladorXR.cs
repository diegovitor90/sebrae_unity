using SebraeLab.Missions;
using UnityEditor;
using UnityEngine;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Escolhe como o Play da missão roda no editor. Desmarcado (padrão): jogador PC, WASD e mouse.
    /// Marcado: rig VR com o XR Device Simulator, para ver e usar os dois controles, o raio e o gatilho.
    /// A escolha fica neste computador (EditorPrefs) e não entra na cena nem na build.
    /// </summary>
    static class ModoSimuladorXR
    {
        const string Menu = "Sebrae Lab/5 - Testar com XR Device Simulator";

        [MenuItem(Menu, priority = 105)]
        static void Alternar()
        {
            bool ligado = !EditorPrefs.GetBool(ManagerMission.ChaveModoSimuladorXR, false);
            EditorPrefs.SetBool(ManagerMission.ChaveModoSimuladorXR, ligado);
            Debug.Log(ligado
                ? "Sebrae Lab: o próximo Play da missão usa o XR Device Simulator (controles VR simulados)."
                : "Sebrae Lab: o próximo Play da missão usa o jogador PC (WASD e mouse).");
        }

        [MenuItem(Menu, true)]
        static bool Validar()
        {
            UnityEditor.Menu.SetChecked(Menu, EditorPrefs.GetBool(ManagerMission.ChaveModoSimuladorXR, false));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
