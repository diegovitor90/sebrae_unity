using UnityEngine;

namespace SebraeLab.Missions
{
    /// <summary>
    /// Onde fica cada peça da trilha dentro do prédio do Sebrae Lab. Norte = +Z, leste = +X, piso em y = 0.
    /// Medidas tiradas da cena em 16/11/2026, por colisores numa grade de 0,25 m. As guinadas seguem a convenção das
    /// placas: a frente (+Z local) aponta para longe de quem lê.
    /// </summary>
    public static class PlantaDaTrilha
    {
        // ---------------------------------------------------------------- Abertura
        public static readonly Vector3 Nascimento = new Vector3(5.7f, 0f, 7.1f);
        /// <summary>Quem nasce olha para o gerente, atrás da mesa da recepção (sul-sudeste).</summary>
        public const float GuinadaDoNascimento = 156.8f;
        /// <summary>
        /// A mesa da recepção fica no lugar e no ângulo do modelo original: retângulo de 0,79 x 1,46 m girado cerca de 55°,
        /// quase paralelo ao vidro. O lado comprido de frente aponta para quem nasce (noroeste). O gerente fica centrado atrás
        /// dela, do lado do vidro, a 45 cm da borda de trás, olhando para a sala.
        /// </summary>
        public const string NomeDaMesaDoGerente = "Mesa Recepção";
        /// <summary>Centro da mesa no piso do mundo (centro do retângulo, não da caixa alinhada aos eixos).</summary>
        public static readonly Vector3 MesaDoGerente = new Vector3(6.044f, .37f, 5.842f);
        /// <summary>Modelo do prédio e onde o EnvironmentSetup pôs a raiz dele: a mesa volta para a pose que tem no modelo.</summary>
        public const string ModeloDoPredio = "Assets/Sebraelab3D/Sebrae Lab.fbx";
        public static readonly Vector3 OrigemDoModelo = new Vector3(-12.861f, 0f, 0f);
        public const float DistanciaAtrasDaMesa = .45f;
        public static readonly Vector3 Gerente = new Vector3(6.533f, 0f, 5.154f);
        public const float GuinadaDoGerente = 324.6f;
        public static readonly Vector3 IdentificacaoDoGerente = new Vector3(6.533f, 2.12f, 5.154f);
        /// <summary>Sobre a ponta sudoeste da mesa, à direita do gerente para quem olha, entre ele e o armário.</summary>
        public static readonly Vector3 CaixaDeConversa = new Vector3(5.29f, 1.48f, 4.97f);
        // Estilo da caixa de conversa, da placa do gerente e do painel de missão concluída: fundo claro, borda azul, texto escuro.
        public static readonly Color AzulDaMarca = new Color32(0x00, 0x5E, 0xB8, 255);      // #005EB8: borda, título e botão
        public static readonly Color AzulDeDestaque = new Color32(0x2F, 0x86, 0xD6, 255);   // #2F86D6: botão em foco ou apertado
        public static readonly Color AzulDoBotaoBloqueado = new Color32(0x3A, 0x4A, 0x5E, 255); // #3A4A5E: botão ainda indisponível; a letra branca a 55% fica a 4:1
        public static readonly Color FundoDaCaixa = new Color32(0xF4, 0xF6, 0xFA, 255);      // #F4F6FA
        public static readonly Color TextoDaCaixa = new Color32(0x0A, 0x21, 0x38, 255);      // #0A2138: fala, placa e mensagem
        public static readonly Color AvisoDaCaixa = new Color32(0x3A, 0x4A, 0x5C, 255);      // #3A4A5C: aviso de proximidade
        public const int BordaDaCaixa = 12;
        public const int LetraDoTitulo = 40, LetraDaFala = 46, LetraDoAviso = 30, LetraDoBotao = 36, LetraDaPlaca = 40;
        public const string NomeDoFundoDaCaixa = "Fundo";
        /// <summary>Prédio com a calçada, para a verificação de vestígios.</summary>
        public static readonly Bounds Predio = new Bounds(new Vector3(.15f, 1.5f, 0f), new Vector3(16.4f, 4f, 34.4f));
        public const string NomeDaFachada = "Parede transparente • fachada";
        /// <summary>Nome do vidro da recepção no FBX, com o espaço do fim.</summary>
        public const string NomeDaEntrada = "Entrada ";

        // ---------------------------------------------------------------- Sala 2 (Sala A do prédio)
        public static readonly Bounds Sala2 = new Bounds(new Vector3(-2.625f, 1.4f, -4.625f), new Vector3(5.75f, 2.8f, 2.35f));
        /// <summary>Centro da folha da porta deslizante, fechada, no meio do vão (z −4,45 a −3,45) e da espessura da parede (x 0,46 a 0,69).</summary>
        public static readonly Vector3 PortaDaSala2 = new Vector3(.575f, 1.04f, -3.95f);
        /// <summary>Largura de 1 m ao longo de z (o vão) e 7 cm de espessura ao longo de x (dentro da parede de 23 cm).</summary>
        public static readonly Vector3 TamanhoDaPorta = new Vector3(.07f, 2.08f, 1.0f);
        public static readonly Vector3 AreaDeConclusao = new Vector3(-2.25f, 0f, -4.75f);
        public static readonly Vector3 TamanhoDaAreaDeConclusao = new Vector3(4.5f, 2.5f, 1.8f);
        public static readonly Vector3 MesaDoEscritorio = new Vector3(-2.2f, .44f, -5.55f);
        public static readonly Vector3 Pires = new Vector3(-2.2f, .9f, -5.55f);
        /// <summary>Assento centrado na mesa (x −2,2), encosto para o norte, encaixada embaixo da mesa (que ocupa z −5,9 a −5,2).</summary>
        public static readonly Vector3 CadeiraDoEscritorio = new Vector3(-2.2f, .25f, -5.0f);
        /// <summary>Centro da janela falsa; a face da parede oeste da Sala 2 está em x −5,62.</summary>
        public static readonly Vector3 JanelaFalsaDaSala2 = new Vector3(-5.615f, 1.5f, -4.67f);
        /// <summary>Centro, no piso, da prateleira de livros decorativos, na parede sul, a oeste da mesa.</summary>
        public static readonly Vector3 PrateleiraDoEscritorio = new Vector3(-4.3f, 0f, -5.53f);
        /// <summary>Texto no plano da face da parede do corredor (x 0,69) mais a espessura da placa, centrado sobre a porta (z −3,95).</summary>
        public static readonly Vector3 PlacaSala2 = new Vector3(.71f, 2.45f, -3.95f);
        public const string NomeDosFechamentos = "Fechamentos do prédio";
        /// <summary>Oito barras verticais de 2,8 m no modelo, em (−0,86; 1,4; 0,52), entre a copa e o corredor: saem de cena.</summary>
        public const string NomeDasBarrasDaCopa = "Cube.017";
        /// <summary>
        /// A parede do corredor (x 0,46 a 0,69) tem um vão aberto até o teto na porta da Sala 2 (z −4,45 a −3,45): este bloco fecha a parte de cima da porta,
        /// de 2,06 a 2,76 m, e dá parede para a placa da SALA 2 ficar colada.
        /// </summary>
        public static readonly Bounds VergaDaPorta = new Bounds(new Vector3(.575f, 2.41f, -3.95f), new Vector3(.23f, .70f, 1.04f));
        /// <summary>O vão da antiga sala de estudos (Sala B, z −8,6 a −7,7), com a mesma espessura da parede do corredor, do chão ao teto.</summary>
        public static readonly Bounds FechamentoDaSalaB = new Bounds(new Vector3(.575f, 1.375f, -8.15f), new Vector3(.23f, 2.75f, 1.06f));
        /// <summary>Divisória da Sala 2 (retirada): bloco de x −1,117 a −0,89 e z −4,742 a −3,416 (com um dente de 7 cm até x −0,817), de 0 a 2,8 m. A caixa a envolve com folga.</summary>
        public static readonly Bounds DivisoriaDaSala2 = new Bounds(new Vector3(-.97f, 1.4f, -4.08f), new Vector3(.34f, 2.82f, 1.36f));
        /// <summary>Nome do objeto com a malha Base do prédio na cena.</summary>
        public const string NomeDaBase = "Base";
        /// <summary>Malha de colisão das paredes, gerada pelo EnvironmentSetup, e o objeto da cena que a usa.</summary>
        public const string MalhaDeColisaoDasParedes = "Assets/SebraeLab/Environment/Meshes/ArchitectureCollision.asset";
        public const string NomeDaColisaoDasParedes = "Estrutura - Colisao";
        public const int SubmalhaDasParedes = 1;
        /// <summary>Malha do piso caminhável (teletransporte), também do EnvironmentSetup, e o objeto que a usa.</summary>
        public const string MalhaDoPisoCaminhavel = "Assets/SebraeLab/Environment/Meshes/WalkableFloor.asset";
        public const string NomeDoPisoCaminhavel = "Piso - Teletransporte";
        /// <summary>Placas sobre as portas das salas, lidas por quem está no corredor olhando para oeste.</summary>
        public const float GuinadaDasPortasDoCorredor = 270f;

        // ---------------------------------------------------------------- Corredor sul e mural
        public static readonly Bounds Corredor = new Bounds(new Vector3(2.375f, 1.4f, -6.1f), new Vector3(2.75f, 2.8f, 5.5f));
        public static readonly Vector3 Mural = new Vector3(3.78f, 1.85f, -2.03f);
        public const float GuinadaDoMural = 90f;
        /// <summary>Quadro decorativo original que sai para dar lugar ao mural.</summary>
        public const string QuadroQueSai = "DecoraçãoParede";
        public static readonly Vector3 BotaoLerMural = new Vector3(3.72f, .9f, -2.03f);
        public static readonly Vector3 BotaoEntendido = new Vector3(3.72f, .9f, -3.1f);
        public static readonly Vector3 PlacaDoExpediente = new Vector3(2.4f, 2.3f, -3.1f);
        public const float GuinadaDaPlacaDoExpediente = 180f;

        // ---------------------------------------------------------------- Copa
        public static readonly Bounds Copa = new Bounds(new Vector3(-2.75f, 1.4f, -1f), new Vector3(5.5f, 2.8f, 4f));
        public static readonly Vector3 CopoDeCafe = new Vector3(-3.24f, 1.20f, -1.05f); // centro do cilindro de 20 cm: a base fica sobre o tampo (y 1,10), onde a física o assenta
        /// <summary>Centro do tampo plano da bancada (y 1,10), de onde sai o café: x −3,899..−2,573, z −1,257..−0,848.</summary>
        public static readonly Vector3 CentroDoTampoDaBancada = new Vector3(-3.236f, 1.10f, -1.0525f);
        /// <summary>Nicho da copa na parede oeste: z −2,88..−1,89, fundo em x −5,77 e face da parede em x −5,66.</summary>
        public const float FaceOesteDoNicho = -5.66f, CentroDoNichoEmZ = -2.385f, NichoZMin = -2.88f, NichoZMax = -1.89f;
        /// <summary>Geladeira no nicho: caixa de 0,624 x 0,724 m, com o fundo encostado na face da parede.</summary>
        public static readonly Bounds GeladeiraNoNicho = new Bounds(new Vector3(FaceOesteDoNicho + .312f, .861f, CentroDoNichoEmZ), new Vector3(.624f, 1.722f, .724f));
        /// <summary>Centro do cubículo novo da Sala 2 (cópia da Area de Trabalho 1) e o tamanho dele no chão: 1,555 x 1,853 m.</summary>
        public static readonly Vector3 CentroDoCubiculoNovo = new Vector3(.0175f, 0f, -1.955f);
        public static readonly Bounds CuboDoCubiculo = new Bounds(new Vector3(.0175f, 1f, -1.955f), new Vector3(1.555f, 2f, 1.853f));
        public const string SufixoDoCubiculo = " (cubículo da Sala 2)";

        // ---------------------------------------------------------------- Mesa de inovação (sobre a Mesa Grande original)
        public static readonly Vector3 Cartilha = new Vector3(3.25f, .57f, .16f);
        public static readonly Vector3 Prototipo = new Vector3(3.4f, .68f, -.58f);

        // ---------------------------------------------------------------- Organização, nos fundos
        // A Sala de aula (Sala B do prédio, 3,7 m ao norte daqui) fica vazia. Os móveis e os seis itens ficam nos fundos.
        public static readonly Vector3 Estante = new Vector3(-5.15f, .55f, -11.15f);
        /// <summary>Tamanho antes de girar; a estante é girada 90° e o comprimento fica ao longo da parede oeste.</summary>
        public static readonly Vector3 TamanhoDaEstante = new Vector3(1.45f, 1.1f, .65f);
        public static readonly Vector3[] Mesas = { new Vector3(-3.7f, .45f, -11.85f), new Vector3(-2.05f, .45f, -11.85f) };
        public static readonly Vector3 TamanhoDaMesa = new Vector3(1.45f, .9f, .7f);
        public static readonly Vector3[] InicioDosLivros = { new Vector3(-3.7f, .94f, -11.85f), new Vector3(-2.05f, .94f, -11.85f) };
        public static readonly Vector3[] DestinoDosLivros = { new Vector3(-5.15f, 1.14f, -10.8f), new Vector3(-5.15f, 1.14f, -11.5f) };
        /// <summary>Perto da entrada dos fundos, em x 0,2; a metade leste (x de 1,3 a 3,96) fica livre para o caminho até a porta.</summary>
        public static readonly Vector3[] InicioDasCadeiras = { new Vector3(.2f, .26f, -10.0f), new Vector3(.2f, .26f, -10.6f) };
        public static readonly Vector3[] DestinoDasCadeiras = { new Vector3(-3.7f, .26f, -11.15f), new Vector3(-2.05f, .26f, -11.15f) };
        /// <summary>Na prateleira do meio da estante.</summary>
        public static readonly Vector3[] InicioDosNotebooks = { new Vector3(-5.15f, .61f, -10.8f), new Vector3(-5.15f, .61f, -11.5f) };
        public static readonly Vector3[] DestinoDosNotebooks = { new Vector3(-3.7f, .92f, -11.85f), new Vector3(-2.05f, .92f, -11.85f) };

        // ---------------------------------------------------------------- Fundos
        /// <summary>Porta de vidro original do prédio. Fica desligada na cena (o TrilhaCena a apaga): só a porta da descompressão tranca.</summary>
        public const string NomeDaPortaDeVidro = "Backroom GlassDoor";
        public static readonly Bounds Fundos = new Bounds(new Vector3(-.875f, 1.4f, -11.85f), new Vector3(9.25f, 2.8f, 5.5f));
        /// <summary>Face interna da parede leste dos fundos, onde a porta da descompressão encosta.</summary>
        public const float FaceInternaDosFundos = 3.96f;
        /// <summary>Onde a porta do anexo devolve a pessoa: 1,2 m para dentro dos fundos, diante da porta.</summary>
        public static readonly Vector3 ChegadaDosFundos = new Vector3(2.75f, 0f, -12.5f);
        public const float GuinadaDeChegadaDosFundos = 270f; // olhando para oeste, de costas para a porta

        // ---------------------------------------------------------------- Anexo da descompressão (Etapa 3)
        public const string NomeDoAnexo = "Anexo de descompressão";
        /// <summary>
        /// A sala antiga (x de 41 a 55, z de −8 a 8) vai para o leste dos fundos, sem giro: o boliche e o arco atiram
        /// para +Z, e quem joga fica na metade sul, perto da porta.
        /// </summary>
        public static readonly Vector3 DeslocamentoDaDescompressao = new Vector3(-36.65f, 0f, -7.5f);
        /// <summary>Converte uma posição da sala antiga para o anexo.</summary>
        public static Vector3 NaDescompressao(Vector3 posicaoAntiga) => posicaoAntiga + DeslocamentoDaDescompressao;
        /// <summary>
        /// Sala do anexo no mundo, entre os eixos das paredes: x de 4,35 a 18,35, z de −15,5 a 0,5. As paredes têm 14 cm, e
        /// as faces internas ficam em x 4,42 e 18,28, z −15,43 e 0,43.
        /// </summary>
        public static readonly Bounds Anexo = new Bounds(new Vector3(11.35f, 1.6f, -7.5f), new Vector3(14f, 3.2f, 16f));
        /// <summary>Face externa da parede leste do prédio, nos fundos. O anexo começa depois dela.</summary>
        public const float FaceLesteDoPredio = 4.25f;
        /// <summary>Onde começa o vidro da recepção (Entrada), ao norte do anexo.</summary>
        public const float InicioDoVidroDaRecepcao = 1.35f;
        /// <summary>Sem giro, as placas da sala continuam com a mesma guinada.</summary>
        public const float GuinadaDaDescompressao = 90f;
        /// <summary>Porta na face interna da parede leste dos fundos; a folha fica virada para dentro dos fundos.</summary>
        public static readonly Vector3 PortaDosFundosParaOAnexo = new Vector3(FaceInternaDosFundos, 0f, -12.5f);
        public const float GuinadaDaPortaDosFundosParaOAnexo = 270f;
        /// <summary>Porta na face interna da parede oeste do anexo (x local 41,07), frente a frente com a dos fundos.</summary>
        public static readonly Vector3 PortaDoAnexoParaOsFundos = NaDescompressao(new Vector3(41.07f, 0f, -5f));
        public const float GuinadaDaPortaDoAnexoParaOsFundos = 90f;
        /// <summary>1 m para dentro do anexo; em z local −5, longe do botão REARMAR BOLICHE (z local −3).</summary>
        public static readonly Vector3 ChegadaNoAnexo = NaDescompressao(new Vector3(42.1f, 0f, -5f));
        public const float GuinadaDeChegadaNoAnexo = 90f; // olhando para leste, para a pista
        public static readonly Vector3 PlacaDaPortaDoAnexo = new Vector3(3.93f, 2.45f, -12.5f);
        public const float GuinadaDaPlacaDaPortaDoAnexo = 90f; // lida por quem olha para leste
        public static readonly Vector3 PlacaDeVoltaNoAnexo = NaDescompressao(new Vector3(41.12f, 2.45f, -5f));
        public const float GuinadaDaPlacaDeVolta = 270f; // lida por quem olha para oeste

        // ---------------------------------------------------------------- Paradas (no chão, onde a pessoa para) e alvos do marcador
        /// <summary>Quanto o item solto pode ficar longe do lugar e ainda encaixar sozinho.</summary>
        public const float DistanciaDeEncaixe = .6f;
        public static readonly Vector3 ParadaDoGerente = new Vector3(5.497f, 0f, 6.612f); // diante da mesa, no eixo do gerente, a 1,8 m dele: dentro dos 4 m de conversationDistance
        public static readonly Vector3 ParadaDaPortaDaSala2 = new Vector3(1.4f, 0f, -4f);
        public static readonly Vector3 ParadaDoMural = new Vector3(2.6f, 0f, -2.03f);
        public static readonly Vector3 ParadaDaBancada = new Vector3(-3.24f, 0f, -1.9f);
        public static readonly Vector3 ParadaDoPires = new Vector3(-2.2f, 0f, -4.45f);
        public static readonly Vector3 ParadaDaPortaDosFundos = new Vector3(1.79f, 0f, -8.3f);
        public static readonly Vector3 ParadaDaPortaDoAnexo = new Vector3(2.9f, 0f, -12.5f);

        // ---------------------------------------------------------------- Alvos do marcador (o marcador flutua 40 cm acima do y de cada um)
        public static readonly Vector3 AlvoDoGerente = new Vector3(6.533f, 2.2f, 5.154f);
        public static readonly Vector3 AlvoDaPortaDaSala2 = new Vector3(.575f, 2.1f, -3.95f);
        public static readonly Vector3 AlvoDoMural = new Vector3(3.72f, 1.15f, -2.03f);
        public static readonly Vector3 AlvoDaPortaDaDescompressao = new Vector3(3.9f, 2.15f, -12.5f);

        /// <summary>
        /// Onde a pessoa fica para pegar ou entregar algo em <paramref name="ponto"/> nos fundos: ao norte dos móveis (z a partir de
        /// −10,4, ou o próprio z do ponto se for mais ao norte) e a 65 cm da estante, sem encostar na parede oeste. Para os livros
        /// da estante (x a oeste de −4,5) a pessoa fica ao lado dela, a partir de z −10,8, antes da quina da mesa.
        /// </summary>
        public static Vector3 ChaoDiante(Vector3 ponto) =>
            new Vector3(Mathf.Max(ponto.x, -4.5f), 0f, Mathf.Max(ponto.z, ponto.x < -4.5f ? -10.8f : -10.4f));

        // ---------------------------------------------------------------- Caminhada (grade de 20 cm, quatro direções)
        public const float LimiteDoTrecho = 18f;
        public const float LimiteDaCaminhada = 110f;
    }
}
