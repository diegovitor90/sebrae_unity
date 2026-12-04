using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SebraeLab.Missions
{
    public enum ManagerMissionState { FindManager, Dialogue, FindRoom, Completed }

    public class ManagerMission : MonoBehaviour
    {
        [Header("Referências da missão")]
        public Transform playerHead;
        public Transform playerRoot;
        public Transform manager;
        public MissionRoomZone room;
        public float conversationDistance = 4f;
        [Header("Interface no mundo")]
        public Text objectiveText;
        public Text dialogueText;
        public Text actionText;
        public Text proximityText;
        public Button conversationButton;
        public GameObject routeMarkers;
        public GameObject roomMarker;
        public GameObject completionPanel;
        public UnityEvent onCompleted = new UnityEvent();
        [TextArea(3, 6)]
        public string[] dialogue = {
            "Olá! Bem-vindo ao Sebrae Lab. Sou o gerente do espaço. Vamos começar seu primeiro dia?",
            "Aqui você encontra espaços de trabalho, troca de ideias e aprendizado. Seu primeiro desafio é conhecer sua sala.",
            "Sua sala é a Sala 2, no corredor do fundo do prédio. Siga o marcador dourado até a porta e abra-a: clique nela no PC; no Quest, aponte e aperte o botão lateral do controle."
        };

        public ManagerMissionState State { get; private set; }
        public int DialogueIndex { get; private set; }
        public int CompletionCount { get; private set; }
        float nextCheck;

        public InternshipDay day { get; private set; }
        /// <summary>
        /// Chave do EditorPrefs do modo de teste com o XR Device Simulator (menu Sebrae Lab → 5). Desligado, o Play no
        /// editor usa o jogador PC (WASD e mouse), que desliga o rig VR e o simulador; ligado, mantém o rig VR e liga
        /// o simulador, para testar os controles, o raio e o gatilho como no Quest.
        /// </summary>
        public const string ChaveModoSimuladorXR = "SebraeLab.ModoSimuladorXR";
        public const string NomeDoSimulador = "Simulador PC - excluido da build";

        void Start() {
#if UNITY_EDITOR
            if (UnityEditor.EditorPrefs.GetBool(ChaveModoSimuladorXR, false)) LigarSimuladorXR();
            else gameObject.AddComponent<DesktopPlayer>().Initialize(this);
#elif UNITY_STANDALONE
            gameObject.AddComponent<DesktopPlayer>().Initialize(this);
#endif
            // Retorno de hover e clique no botão do painel. Configurado na cena pelo Inspector, é respeitado.
            if (conversationButton && !conversationButton.GetComponent<MissionButton>())
                conversationButton.gameObject.AddComponent<MissionButton>();
            day =gameObject.AddComponent<InternshipDay>(); day.Initialize(this); dialogue[dialogue.Length-1]="Sua sala é a Sala 2, no corredor do fundo do prédio. Siga o marcador dourado até a porta e abra-a: clique nela no PC; no Quest, aponte e aperte o botão lateral do controle."; RestartMission(); }
#if UNITY_EDITOR
        void LigarSimuladorXR()
        {
            GameObject simulador = null;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == NomeDoSimulador) { simulador = t.gameObject; break; }
            if (!simulador)
            {
                Debug.LogError("SEBRAE_SIMULADOR ausente na cena: rode Sebrae Lab → Missao 01 → 1 - Montar missao do gerente. Usando o jogador PC.");
                gameObject.AddComponent<DesktopPlayer>().Initialize(this);
                return;
            }
            // Por padrão o Input System desliga aparelhos sem suporte a segundo plano quando o editor perde o foco
            // (Alt+Tab, outra janela), e os controles simulados somem. Só neste modo, no editor e em memória, o foco é
            // ignorado e todo input vai para o jogo (o simulador lê teclado e mouse mesmo com outra janela do editor
            // selecionada). A build do Quest não passa por aqui. Conferido por Verificação → Controles do Quest 2.
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (playerRoot) playerRoot.gameObject.SetActive(true);
            simulador.SetActive(true);
            Debug.Log("SEBRAE_SIMULADOR ligado: rig VR com XR Device Simulator.");
        }
#endif

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if (UnityEngine.InputSystem.Keyboard.current?.fKey.wasPressedThisFrame == true && !(TryGetComponent<DesktopPlayer>(out var pc) && pc.UseAimedStation()))
                Interact();
#endif
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .1f;
            EvaluatePlayer();
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        void OnGUI()
        {
            if (!playerHead || !playerHead.TryGetComponent<Camera>(out var camera) || !camera.enabled) return;
            if (State == ManagerMissionState.FindRoom || State == ManagerMissionState.Completed)
            {
                var hint=day.RoomHint();
                if(hint!=null) GUI.Box(new Rect((Screen.width-340)/2,Screen.height-58,340,36),hint);
                return;
            }
            float width = Mathf.Min(Screen.width - 20, 540);
            var box = new Rect((Screen.width - width) / 2, Screen.height - 112, width, 100);
            GUILayout.BeginArea(box, GUI.skin.box);
            if (!CanConverse())
                GUILayout.Label("Primeiro dia • Aproxime-se do gerente com W, A, S e D.");
            else
            {
                GUILayout.Label(State == ManagerMissionState.Dialogue ? dialogue[DialogueIndex] : "Gerente do espaço");
                if (GUILayout.Button("[F]  " + actionText.text, GUILayout.Height(32)))
                    Interact();
            }
            GUILayout.EndArea();
        }
#endif
        public bool CanConverse()
        {
            if (!playerHead || !manager) return false;
            var target = manager.position + Vector3.up * 1.35f;
            var delta = playerHead.position - target;
            if (new Vector2(delta.x, delta.z).sqrMagnitude > conversationDistance * conversationDistance || Mathf.Abs(delta.y) > 1.5f) return false;
            foreach (var hit in Physics.RaycastAll(playerHead.position, target - playerHead.position, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(manager) || hit.transform == manager) continue;
                if (playerRoot && (hit.transform.IsChildOf(playerRoot) || hit.transform == playerRoot)) continue;
                return false;
            }
            return true;
        }

        public bool TryBeginConversation()
        {
            if (State != ManagerMissionState.FindManager || !CanConverse()) return false;
            State = ManagerMissionState.Dialogue;
            DialogueIndex = 0;
            RefreshUI();
            Debug.Log("SEBRAE_MISSION_DIALOGUE_STARTED");
            return true;
        }

        public void Interact()
        {
            if (State == ManagerMissionState.FindManager) TryBeginConversation();
            else if (State == ManagerMissionState.Dialogue) TryAdvanceDialogue();
            else if(day) day.UseRoom();
        }

        public bool TryAdvanceDialogue()
        {
            if (State != ManagerMissionState.Dialogue || !CanConverse()) return false;
            if (DialogueIndex < dialogue.Length - 1) DialogueIndex++;
            else
            {
                State = ManagerMissionState.FindRoom;
                Debug.Log("SEBRAE_MISSION_ROOM_ACCEPTED");
            }
            RefreshUI();
            return true;
        }

        public void EvaluatePlayer()
        {
            if (State == ManagerMissionState.FindRoom && playerHead && room && day && day.DoorOpen && room.Contains(playerHead.position))
            {
                State = ManagerMissionState.Completed;
                CompletionCount++;
                RefreshUI();
                onCompleted.Invoke();
                Debug.Log("SEBRAE_MISSION_COMPLETED");
            }
            if (conversationButton)
                conversationButton.interactable = (State == ManagerMissionState.FindManager || State == ManagerMissionState.Dialogue) && CanConverse();
            if (proximityText)
                proximityText.text = State == ManagerMissionState.FindManager || State == ManagerMissionState.Dialogue
                    ? (CanConverse() ? "Aponte para o botão e aperte o gatilho." : "Aproxime-se do gerente para conversar.")
                    : "";
        }

        public void RestartMission()
        {
            State = ManagerMissionState.FindManager;
            DialogueIndex = 0;
            CompletionCount = 0;
            RefreshUI();
            EvaluatePlayer();
        }

        void RefreshUI()
        {
            if (routeMarkers) routeMarkers.SetActive(State == ManagerMissionState.FindRoom);
            if (roomMarker) roomMarker.SetActive(State == ManagerMissionState.FindRoom || State == ManagerMissionState.Completed);
            if (completionPanel) completionPanel.SetActive(false);
            if (conversationButton) conversationButton.gameObject.SetActive(State == ManagerMissionState.FindManager || State == ManagerMissionState.Dialogue);
            switch (State)
            {
                case ManagerMissionState.FindManager:
                    if (objectiveText) objectiveText.text = "MISSÃO 01 | BUSQUE O GERENTE";
                    if (dialogueText) dialogueText.text = "Bem-vindo ao seu primeiro dia! Encontre o gerente e converse com ele para receber sua missão.";
                    if (actionText) actionText.text = "CONVERSAR";
                    break;
                case ManagerMissionState.Dialogue:
                    if (objectiveText) objectiveText.text = "CONVERSA COM O GERENTE";
                    if (dialogueText) dialogueText.text = dialogue[DialogueIndex];
                    if (actionText) actionText.text = DialogueIndex == dialogue.Length - 1 ? "ACEITAR MISSÃO" : "CONTINUAR";
                    break;
                case ManagerMissionState.FindRoom:
                    if (objectiveText) objectiveText.text = "OBJETIVO | ENCONTRE SUA SALA";
                    if (dialogueText) dialogueText.text = "Siga o marcador dourado até a Sala 2. Abra a porta (clique no PC; no Quest, aponte e aperte o botão lateral) e entre.";
                    break;
                case ManagerMissionState.Completed:
                    if (objectiveText) objectiveText.text = "MISSÃO CONCLUÍDA";
                    if (dialogueText) dialogueText.text = "Saia da sala e leia o Mural do Conhecimento, na parede em frente.";
                    break;
            }
        }
    }
}
