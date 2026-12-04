using UnityEngine;

namespace SebraeLab.Missions
{
    /// <summary>
    /// Porta que desliza para dentro da parede ao clicar, sem maçaneta. A folha é um objeto à parte (criado em runtime, portanto
    /// não estático). Sobra 10 cm da folha à vista no vão, para o clique que fecha e para ela não sumir por inteiro.
    /// </summary>
    [DisallowMultipleComponent]
    public class PortaDeslizante : MonoBehaviour
    {
        /// <summary>Quanto a folha anda até abrir, em metros.</summary>
        public const float Curso = .9f;
        /// <summary>Tempo do curso inteiro, em segundos.</summary>
        public const float Duracao = .6f;
        /// <summary>A partir daqui conta como aberta para quem passa.</summary>
        const float LimiteDePassagem = .95f;

        Vector3 fechada, sentido = Vector3.back;
        float progresso;

        /// <summary>Estado pedido pelo último clique.</summary>
        public bool Aberta { get; private set; }
        /// <summary>Aberta e já parada no fim do curso.</summary>
        public bool Passavel => Aberta && progresso >= LimiteDePassagem;
        public float Progresso => progresso;
        /// <summary>Meio da folha com a porta fechada; é daqui que se mede a proximidade.</summary>
        public Vector3 Centro => fechada;

        public void Configurar(Vector3 centroFechada, Vector3 sentidoDeAbrir)
        {
            fechada = centroFechada;
            sentido = sentidoDeAbrir.normalized;
            transform.position = fechada;
        }

        public void Alternar() => Aberta = !Aberta;

        void Update()
        {
            float alvo = Aberta ? 1f : 0f;
            if (Mathf.Approximately(progresso, alvo)) return;
            progresso = Mathf.MoveTowards(progresso, alvo, Time.deltaTime / Duracao);
            transform.position = fechada + sentido * (Curso * Mathf.SmoothStep(0f, 1f, progresso));
        }
    }
}
