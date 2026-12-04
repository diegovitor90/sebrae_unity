using UnityEngine;

namespace SebraeLab.Missions
{
    /// <summary>Janela decorativa na parede oeste da Sala 2: moldura branca e um vidro com uma paisagem pintada, sem luz de verdade.</summary>
    public static class JanelaFalsa
    {
        public const float Largura = 1.6f, Altura = 1.1f, Moldura = .05f;

        public static Transform Criar(Transform pai)
        {
            var vidroMaterial = Resources.Load<Material>("Acabamentos/JanelaFalsa");
            var molduraMaterial = Resources.Load<Material>("Acabamentos/JanelaMoldura");
            if (!vidroMaterial || !molduraMaterial) throw new System.InvalidOperationException("Material ausente: Acabamentos/JanelaFalsa ou Acabamentos/JanelaMoldura");
            var raiz = new GameObject("Janela falsa").transform;
            raiz.SetParent(pai, false);
            raiz.SetPositionAndRotation(PlantaDaTrilha.JanelaFalsaDaSala2, Quaternion.Euler(0f, 270f, 0f)); // frente voltada para leste (para dentro da sala)
            var vidro = GameObject.CreatePrimitive(PrimitiveType.Quad);
            vidro.name = "Vidro";
            Object.Destroy(vidro.GetComponent<Collider>());
            vidro.transform.SetParent(raiz, false);
            vidro.transform.localScale = new Vector3(Largura, Altura, 1f);
            vidro.GetComponent<MeshRenderer>().sharedMaterial = vidroMaterial;
            Peca(raiz, "Moldura de cima", new Vector3(0f, (Altura + Moldura) / 2f, 0f), new Vector3(Largura + 2f * Moldura, Moldura, Moldura), molduraMaterial);
            Peca(raiz, "Moldura de baixo", new Vector3(0f, -(Altura + Moldura) / 2f, 0f), new Vector3(Largura + 2f * Moldura, Moldura, Moldura), molduraMaterial);
            Peca(raiz, "Moldura da esquerda", new Vector3(-(Largura + Moldura) / 2f, 0f, 0f), new Vector3(Moldura, Altura, Moldura), molduraMaterial);
            Peca(raiz, "Moldura da direita", new Vector3((Largura + Moldura) / 2f, 0f, 0f), new Vector3(Moldura, Altura, Moldura), molduraMaterial);
            return raiz;
        }

        static void Peca(Transform pai, string nome, Vector3 posicao, Vector3 tamanho, Material material)
        {
            var peca = GameObject.CreatePrimitive(PrimitiveType.Cube);
            peca.name = nome;
            Object.Destroy(peca.GetComponent<Collider>());
            peca.transform.SetParent(pai, false);
            peca.transform.localPosition = posicao;
            peca.transform.localScale = tamanho;
            peca.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
