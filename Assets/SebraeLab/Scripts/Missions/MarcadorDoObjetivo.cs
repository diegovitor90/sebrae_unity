using UnityEngine;
using UnityEngine.Rendering;

namespace SebraeLab.Missions
{
    /// <summary>
    /// Marca o alvo do passo: um losango dourado que flutua sobre ele, visível através de paredes, e uma etiqueta com a
    /// frase do passo e a distância. A etiqueta só aparece com o alvo à vista. A menos de 1,5 m, tudo encolhe e esmaece.
    /// Não é luz de verdade (cara no Quest 2): são dois materiais sem iluminação.
    /// </summary>
    [DisallowMultipleComponent]
    public class MarcadorDoObjetivo : MonoBehaviour
    {
        public const float AlturaDoLosango = .18f, Elevacao = .40f, Balanco = .04f, Ciclo = 2f, AlturaMaxima = 2.65f;
        public const float DistanciaDePerto = 1.5f, EscalaDePerto = .6f, OpacidadeDePerto = .4f, IntervaloDaVisao = .2f;
        const float VelocidadeDaTransicao = 4f, DescidaDaEtiqueta = .24f, TamanhoDoTexto = .085f, GiroDoLosango = 45f;
        static readonly int IdDaCor = Shader.PropertyToID("_Cor");
        static readonly RaycastHit[] acertos = new RaycastHit[24];
        static Mesh malhaDoLosango;

        public Transform cabeca;
        public Vector3 Ponto { get; private set; }
        public string Frase { get; private set; } = "";
        public bool EtiquetaVisivel { get; private set; }
        public float Escala { get; private set; } = 1f;
        public float Opacidade { get; private set; } = 1f;
        public Transform Losango { get; private set; }
        public Transform Etiqueta { get; private set; }

        MeshRenderer pintorDoLosango, pintorDoFundo;
        Transform fundo;
        TextMesh texto;
        MaterialPropertyBlock blocoDoLosango, blocoDoFundo;
        float proximaVisao;
        int distanciaMostrada = -1;

        // ------------------------------------------------------------------ Regras puras (testadas no editor)

        /// <summary>
        /// Altura do centro do losango: 40 cm acima do alvo, sem passar do teto do marcador. O topo (centro mais meia altura na
        /// escala atual mais o balanço) nunca passa de 2,65 m, em qualquer escala.
        /// </summary>
        public static float AlturaDoCentro(float yDoAlvo, float escala = 1f) =>
            Mathf.Min(yDoAlvo + Elevacao, AlturaMaxima - AlturaDoLosango / 2f * escala - Balanco);

        /// <summary>A menos de 1,5 m: 60%. De 3 m em diante cresce até o dobro, para a frase continuar legível de longe.</summary>
        public static float EscalaPorDistancia(float distancia) =>
            distancia < DistanciaDePerto ? EscalaDePerto : Mathf.Clamp(distancia / 3f, 1f, 2f);

        public static float OpacidadePorDistancia(float distancia) => distancia < DistanciaDePerto ? OpacidadeDePerto : 1f;

        // ------------------------------------------------------------------ Montagem

        public static MarcadorDoObjetivo Criar(Transform pai, Transform cabeca)
        {
            var dourado = Resources.Load<Material>("Acabamentos/Marcador");
            var fundoDaEtiqueta = Resources.Load<Material>("Acabamentos/MarcadorEtiqueta");
            if (!dourado || !fundoDaEtiqueta) throw new System.InvalidOperationException("Material ausente: Acabamentos/Marcador ou Acabamentos/MarcadorEtiqueta");
            var raiz = new GameObject("Marcador do objetivo");
            raiz.transform.SetParent(pai, false);
            var marcador = raiz.AddComponent<MarcadorDoObjetivo>();
            marcador.cabeca = cabeca;

            var losango = new GameObject("Losango", typeof(MeshFilter), typeof(MeshRenderer));
            losango.transform.SetParent(raiz.transform, false);
            losango.GetComponent<MeshFilter>().sharedMesh = MalhaDoLosango();
            marcador.pintorDoLosango = Configurar(losango.GetComponent<MeshRenderer>(), dourado);
            marcador.Losango = losango.transform;

            var etiqueta = new GameObject("Etiqueta").transform;
            etiqueta.SetParent(raiz.transform, false);
            marcador.Etiqueta = etiqueta;
            var fundoObjeto = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fundoObjeto.name = "Fundo";
            Destroy(fundoObjeto.GetComponent<Collider>());
            fundoObjeto.transform.SetParent(etiqueta, false);
            marcador.pintorDoFundo = Configurar(fundoObjeto.GetComponent<MeshRenderer>(), fundoDaEtiqueta);
            marcador.fundo = fundoObjeto.transform;
            fundoObjeto.transform.localPosition = new Vector3(0f, 0f, .003f); // atrás do texto, para quem lê em +Z

            var textoObjeto = new GameObject("Texto");
            textoObjeto.transform.SetParent(etiqueta, false);
            var texto = textoObjeto.AddComponent<TextMesh>();
            texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textoObjeto.GetComponent<MeshRenderer>().sharedMaterial = Placa.MaterialDoTexto(texto.font);
            texto.fontSize = 72;
            texto.characterSize = TamanhoDoTexto * .1f;
            texto.anchor = TextAnchor.MiddleCenter;
            texto.alignment = TextAlignment.Center;
            texto.color = Color.white;
            marcador.texto = texto;

            marcador.blocoDoLosango = new MaterialPropertyBlock();
            marcador.blocoDoFundo = new MaterialPropertyBlock();
            etiqueta.gameObject.SetActive(false);
            return marcador;
        }

        static MeshRenderer Configurar(MeshRenderer pintor, Material material)
        {
            pintor.sharedMaterial = material;
            pintor.shadowCastingMode = ShadowCastingMode.Off;
            pintor.receiveShadows = false;
            pintor.lightProbeUsage = LightProbeUsage.Off;
            return pintor;
        }

        /// <summary>Octaedro de AlturaDoLosango de altura (de −meia a +meia) e 14 cm de largura no meio.</summary>
        static Mesh MalhaDoLosango()
        {
            if (malhaDoLosango) return malhaDoLosango;
            float h = AlturaDoLosango / 2f, l = .07f;
            var v = new[]
            {
                new Vector3(0, h, 0), new Vector3(0, -h, 0),
                new Vector3(l, 0, 0), new Vector3(0, 0, l), new Vector3(-l, 0, 0), new Vector3(0, 0, -l)
            };
            var t = new[] { 0,3,2, 0,4,3, 0,5,4, 0,2,5, 1,2,3, 1,3,4, 1,4,5, 1,5,2 };
            malhaDoLosango = new Mesh { name = "Losango do marcador", vertices = v, triangles = t };
            malhaDoLosango.RecalculateBounds();
            return malhaDoLosango;
        }

        // ------------------------------------------------------------------ Alvo

        public void Definir(AlvoDoMarcador alvo)
        {
            Ponto = alvo.Ponto;
            if (alvo.Frase != Frase)
            {
                Frase = alvo.Frase;
                distanciaMostrada = -1; // força reescrever o texto
            }
        }

        // ------------------------------------------------------------------ Quadro a quadro

        void LateUpdate()
        {
            if (!cabeca) return;
            var olhos = cabeca.position;
            float distancia = Vector2.Distance(new Vector2(olhos.x, olhos.z), new Vector2(Ponto.x, Ponto.z));
            float escalaAlvo = EscalaPorDistancia(distancia), opacidadeAlvo = OpacidadePorDistancia(distancia);
            Escala = Mathf.MoveTowards(Escala, escalaAlvo, VelocidadeDaTransicao * Time.deltaTime);
            Opacidade = Mathf.MoveTowards(Opacidade, opacidadeAlvo, VelocidadeDaTransicao * Time.deltaTime);

            float balanco = Balanco * Mathf.Sin(Time.time * 2f * Mathf.PI / Ciclo);
            float y = AlturaDoCentro(Ponto.y, Escala) + balanco; // Escala já é a suavizada: o losango desce junto com o crescimento, sem degrau
            var centro = new Vector3(Ponto.x, y, Ponto.z);
            Losango.position = centro;
            Losango.rotation = Quaternion.Euler(0f, Time.time * GiroDoLosango, 0f);
            Losango.localScale = Vector3.one * Escala;

            // A etiqueta fica abaixo do losango e de frente para a cabeça (só em torno do eixo vertical).
            Etiqueta.position = centro + Vector3.down * (DescidaDaEtiqueta * Escala);
            var longe = Etiqueta.position - olhos;
            longe.y = 0f;
            if (longe.sqrMagnitude > 1e-4f) Etiqueta.rotation = Quaternion.LookRotation(longe);
            Etiqueta.localScale = Vector3.one * Escala;

            if (Time.time >= proximaVisao)
            {
                proximaVisao = Time.time + IntervaloDaVisao;
                bool visivel = TemVisao(olhos, centro);
                if (visivel != EtiquetaVisivel) { EtiquetaVisivel = visivel; Etiqueta.gameObject.SetActive(visivel); distanciaMostrada = -1; }
            }
            if (EtiquetaVisivel)
            {
                int metros = Mathf.RoundToInt(distancia);
                if (metros != distanciaMostrada)
                {
                    distanciaMostrada = metros;
                    texto.text = Frase + "  ·  " + metros + " m";
                    var caixa = texto.GetComponent<MeshRenderer>().localBounds;
                    fundo.localScale = new Vector3(caixa.size.x + .08f, caixa.size.y + .05f, 1f);
                    fundo.localPosition = new Vector3(caixa.center.x, caixa.center.y, .003f);
                }
                texto.color = new Color(1f, 1f, 1f, Opacidade);
            }
            var cor = new Color(1f, .68f, .14f, Opacidade);
            blocoDoLosango.SetColor(IdDaCor, cor);
            pintorDoLosango.SetPropertyBlock(blocoDoLosango);
            if (EtiquetaVisivel)
            {
                blocoDoFundo.SetColor(IdDaCor, new Color(.04f, .13f, .22f, .92f * Opacidade));
                pintorDoFundo.SetPropertyBlock(blocoDoFundo);
            }
        }

        /// <summary>Raio da cabeça até 25 cm antes do losango; só colisores sólidos, fixos e fora de quem joga contam como obstáculo.</summary>
        bool TemVisao(Vector3 olhos, Vector3 centro)
        {
            var direcao = centro - olhos;
            float comprimento = direcao.magnitude - .25f;
            if (comprimento <= 0f) return true;
            int n = Physics.RaycastNonAlloc(olhos, direcao / (comprimento + .25f), acertos, comprimento, ~0, QueryTriggerInteraction.Ignore);
            var dono = cabeca.root;
            for (int i = 0; i < n; i++)
            {
                var colisor = acertos[i].collider;
                var t = colisor.transform;
                if (t.IsChildOf(dono) || t == dono) continue;
                if (colisor.attachedRigidbody) continue; // item na mão ou solto: não é parede
                // O alvo pode estar dentro de um móvel (notebook na estante): as tábuas a menos de 50 cm dele, no plano do chão, não escondem a etiqueta.
                var dx = acertos[i].point.x - centro.x; var dz = acertos[i].point.z - centro.z;
                if (dx * dx + dz * dz < .25f) continue;
                return false;
            }
            return true;
        }
    }
}
