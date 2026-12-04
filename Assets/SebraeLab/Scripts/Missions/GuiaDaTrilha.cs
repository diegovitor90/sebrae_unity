using UnityEngine;

namespace SebraeLab.Missions
{
    public enum TipoDeItem { Livro, Cadeira, Notebook }

    /// <summary>O que a sinalização precisa saber da trilha para decidir onde pôr o marcador e o que ele diz.</summary>
    public struct EstadoDaTrilha
    {
        public ManagerMissionState Gerente;
        public EtapaExpediente Etapa;
        public bool CafeNaMao;
        /// <summary>Lugar do item da organização que está na mão; nulo com a mão vazia.</summary>
        public Vector3? DestinoDoItemNaMao;
        /// <summary>Próximo item da organização a pegar; nulo fora da organização.</summary>
        public Vector3? ProximoItem;
        /// <summary>Tipo do item da mão ou, com a mão vazia, do próximo a pegar.</summary>
        public TipoDeItem TipoDoItem;
        public bool DescompressaoLiberada;
        /// <summary>A cabeça está dentro do anexo: a trilha acabou, e o InternshipDay apaga o marcador e a seta.</summary>
        public bool NoAnexo;
    }

    /// <summary>Onde o marcador fica (o ponto do alvo; ele flutua acima) e a frase que ele diz.</summary>
    public struct AlvoDoMarcador
    {
        public Vector3 Ponto;
        public string Frase;
    }

    /// <summary>Regras puras da sinalização: alvo e frase do marcador, e quando a seta aparece. Sem estado; testadas no editor.</summary>
    public static class GuiaDaTrilha
    {
        /// <summary>Acima deste ângulo, no plano do chão, o marcador está fora da vista e a seta aparece.</summary>
        public const float AnguloDaSeta = 50f;
        /// <summary>Acima deste ângulo, o HUD do PC diz que o marcador está atrás.</summary>
        public const float AnguloDeTras = 135f;

        public static AlvoDoMarcador Alvo(EstadoDaTrilha e)
        {
            switch (e.Gerente)
            {
                case ManagerMissionState.FindManager:
                case ManagerMissionState.Dialogue:
                    return new AlvoDoMarcador { Ponto = PlantaDaTrilha.AlvoDoGerente, Frase = "Falar com o gerente" };
                case ManagerMissionState.FindRoom:
                    return PortaDaSala2();
            }
            switch (e.Etapa)
            {
                case EtapaExpediente.Sala: return PortaDaSala2();
                case EtapaExpediente.Mural:
                    return new AlvoDoMarcador { Ponto = PlantaDaTrilha.AlvoDoMural, Frase = "Ler o mural" };
                case EtapaExpediente.Cafe:
                    return e.CafeNaMao
                        ? new AlvoDoMarcador { Ponto = PlantaDaTrilha.Pires, Frase = "Levar o café à Sala 2" }
                        : new AlvoDoMarcador { Ponto = PlantaDaTrilha.CopoDeCafe, Frase = "Pegar o café" };
                case EtapaExpediente.Organizacao:
                    if (e.DestinoDoItemNaMao.HasValue)
                        return new AlvoDoMarcador { Ponto = e.DestinoDoItemNaMao.Value, Frase = FraseDeEntrega(e.TipoDoItem) };
                    if (e.ProximoItem.HasValue)
                        return new AlvoDoMarcador { Ponto = e.ProximoItem.Value, Frase = FraseDePegar(e.TipoDoItem) };
                    return PortaDaDescompressao();
                default:
                    return PortaDaDescompressao();
            }
        }

        static AlvoDoMarcador PortaDaSala2() => new AlvoDoMarcador { Ponto = PlantaDaTrilha.AlvoDaPortaDaSala2, Frase = "Entrar na Sala 2" };
        static AlvoDoMarcador PortaDaDescompressao() => new AlvoDoMarcador { Ponto = PlantaDaTrilha.AlvoDaPortaDaDescompressao, Frase = "Entrar na descompressão" };

        static string FraseDePegar(TipoDeItem tipo) =>
            tipo == TipoDeItem.Livro ? "Pegar o livro" : tipo == TipoDeItem.Cadeira ? "Pegar a cadeira" : "Pegar o notebook";

        static string FraseDeEntrega(TipoDeItem tipo) =>
            tipo == TipoDeItem.Livro ? "Guardar o livro na estante" : tipo == TipoDeItem.Cadeira ? "Levar a cadeira à mesa" : "Levar o notebook à mesa";

        /// <summary>Ângulo com sinal, no plano do chão, de onde a cabeça olha até o alvo. Positivo é à direita.</summary>
        public static float AnguloHorizontal(Vector3 cabeca, Vector3 frente, Vector3 alvo)
        {
            frente.y = 0f;
            var direcao = alvo - cabeca;
            direcao.y = 0f;
            if (frente.sqrMagnitude < 1e-6f || direcao.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(frente, direcao, Vector3.up);
        }

        public static bool SetaVisivel(Vector3 cabeca, Vector3 frente, Vector3 alvo) =>
            Mathf.Abs(AnguloHorizontal(cabeca, frente, alvo)) > AnguloDaSeta;

        /// <summary>Seta de texto do HUD do PC; vazia quando o marcador está na vista.</summary>
        public static string SetaDoHud(Vector3 cabeca, Vector3 frente, Vector3 alvo)
        {
            float angulo = AnguloHorizontal(cabeca, frente, alvo);
            if (Mathf.Abs(angulo) <= AnguloDaSeta) return "";
            if (Mathf.Abs(angulo) > AnguloDeTras) return "↓   O marcador está atrás de você";
            return angulo > 0f ? "O marcador está à direita   →" : "←   O marcador está à esquerda";
        }
    }
}
