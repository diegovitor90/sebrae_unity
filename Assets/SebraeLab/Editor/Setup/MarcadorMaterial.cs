using UnityEditor;
using UnityEngine;

namespace SebraeLab.Editor
{
    /// <summary>Cria ou atualiza os materiais do marcador em Assets/SebraeLab/Resources/Acabamentos.</summary>
    public static class MarcadorMaterial
    {
        const string Pasta = "Assets/SebraeLab/Resources/Acabamentos/";
        static readonly Color Dourado = new Color(1f, .68f, .14f);
        static readonly Color AzulMarinho = new Color(.04f, .13f, .22f);

        [MenuItem("Sebrae Lab/Trilha/Criar materiais do marcador")]
        public static void Criar()
        {
            var shader = Shader.Find("SebraeLab/Marcador");
            if (!shader) throw new System.InvalidOperationException("Shader ausente: SebraeLab/Marcador");
            // Losango: por cima de tudo, sem escrever profundidade.
            Gravar("Marcador", shader, Dourado, 8f, 0f, 4000);
            // Fundo da etiqueta: testa profundidade e escreve, antes do texto (fila 2450, anterior ao texto das placas).
            Gravar("MarcadorEtiqueta", shader, new Color(AzulMarinho.r, AzulMarinho.g, AzulMarinho.b, .92f), 4f, 1f, 2450);
            AssetDatabase.SaveAssets();
        }

        static void Gravar(string nome, Shader shader, Color cor, float teste, float escrita, int fila)
        {
            var caminho = Pasta + nome + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            bool novo = !material;
            if (novo) material = new Material(shader);
            else material.shader = shader;
            material.SetColor("_Cor", cor);
            material.SetFloat("_TesteDeProfundidade", teste);
            material.SetFloat("_EscritaDeProfundidade", escrita);
            material.renderQueue = fila;
            if (novo) AssetDatabase.CreateAsset(material, caminho);
            else EditorUtility.SetDirty(material);
            Debug.Log("Material do marcador: " + caminho);
        }

        public static void CriarPelaLinhaDeComando()
        {
            try { Criar(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError(e); EditorApplication.Exit(1); }
        }
    }
}
