using System.IO;
using UnityEditor;
using UnityEngine;

namespace SebraeLab.Editor
{
    /// <summary>Gera a textura da janela falsa (céu claro em degradê e prédios ao longe) e os materiais dela. Pode ser rodado de novo.</summary>
    public static class JanelaFalsaMaterial
    {
        const string Textura = "Assets/SebraeLab/Art/Textures/JanelaFalsa.png";
        const string Pasta = "Assets/SebraeLab/Resources/Acabamentos/";

        [MenuItem("Sebrae Lab/Trilha/Criar janela falsa")]
        public static void Criar()
        {
            const int largura = 256, altura = 160;
            var imagem = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
            var topo = new Color(.55f, .75f, .95f);
            var horizonte = new Color(.86f, .93f, 1f);
            for (int y = 0; y < altura; y++)
                for (int x = 0; x < largura; x++)
                    imagem.SetPixel(x, y, Color.Lerp(horizonte, topo, Mathf.Pow(y / (float)(altura - 1), .8f)));
            // Prédios ao longe, azul-acinzentados, em duas camadas; semente fixa para o PNG não mudar a cada geração.
            var azar = new System.Random(20261204);
            PintarPredios(imagem, azar, 18, 70, new Color(.62f, .70f, .80f), largura);
            PintarPredios(imagem, azar, 10, 46, new Color(.50f, .58f, .70f), largura);
            imagem.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Textura));
            File.WriteAllBytes(Textura, imagem.EncodeToPNG());
            Object.DestroyImmediate(imagem);
            AssetDatabase.ImportAsset(Textura, ImportAssetOptions.ForceSynchronousImport);
            var importador = (TextureImporter)AssetImporter.GetAtPath(Textura);
            importador.mipmapEnabled = false;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.filterMode = FilterMode.Bilinear;
            importador.SaveAndReimport();
            var textura = AssetDatabase.LoadAssetAtPath<Texture2D>(Textura);
            Gravar("JanelaFalsa", "Unlit/Texture", m => m.mainTexture = textura);
            Gravar("JanelaMoldura", "Unlit/Color", m => m.SetColor("_Color", Color.white));
            AssetDatabase.SaveAssets();
        }

        static void PintarPredios(Texture2D imagem, System.Random azar, int largura, int alturaMaxima, Color cor, int total)
        {
            for (int x = 0; x < total; x += largura)
            {
                int altura = 24 + azar.Next(alturaMaxima - 24);
                for (int dx = 0; dx < largura - 2 && x + dx < total; dx++)
                    for (int y = 0; y < altura; y++) imagem.SetPixel(x + dx, y, cor);
            }
        }

        static void Gravar(string nome, string shaderNome, System.Action<Material> ajustar)
        {
            var shader = Shader.Find(shaderNome);
            if (!shader) throw new System.InvalidOperationException("Shader ausente: " + shaderNome);
            var caminho = Pasta + nome + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            bool novo = !material;
            if (novo) material = new Material(shader);
            else material.shader = shader;
            ajustar(material);
            if (novo) AssetDatabase.CreateAsset(material, caminho);
            else EditorUtility.SetDirty(material);
        }

        public static void CriarPelaLinhaDeComando()
        {
            try { Criar(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError(e); EditorApplication.Exit(1); }
        }
    }
}
