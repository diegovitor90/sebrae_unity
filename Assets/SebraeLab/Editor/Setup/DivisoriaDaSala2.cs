using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using SebraeLab.Missions;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Gera cópias da malha visível do prédio, da malha de colisão das paredes e da malha do piso sem a divisória da Sala 2 e
    /// tapa o que ela deixa para trás: o trecho da parede norte e o chão sob o bloco. O FBX não é tocado: as cópias vão para
    /// Assets/SebraeLab/Environment/Meshes e a cena passa a apontar para elas. Pode ser rodado de novo: as malhas são
    /// regravadas a partir das originais.
    /// </summary>
    public static class DivisoriaDaSala2
    {
        public const string PastaDasMalhas = "Assets/SebraeLab/Environment/Meshes/";
        public const string SufixoDaCopia = "_SemDivisoria";

        // Medidas lidas na malha em 04/12/2026 (mundo, em metros). A divisória é um bloco de x −1,117 a −0,89 e z −4,742 a −3,416;
        // um dente de 7 cm (−0,89 a −0,817) fecha a ponta sul e o piso azulejo entra por ele. A parede norte tem a face voltada
        // para o sul em z −3,416 a oeste do bloco e em z −3,453 a leste, um degrau de 3,7 cm que fica escondido sob a divisória.
        const float XOeste = -1.117f, XLeste = -.817f, ZSul = -4.742f, ZNorteLeste = -3.453f, ZNorteOeste = -3.416f, Altura = 2.8f;

        /// <summary>Retângulo no mundo; <see cref="Normal"/> é o lado visível. A ordem dos cantos não importa: o sentido do triângulo sai da normal.</summary>
        public sealed class Remendo
        {
            public Vector3[] Cantos;
            public Vector3 Normal;
            public int Submalha;
        }

        /// <summary>Faces da parede norte que a divisória escondia: o trecho entre o bloco e a parede, mais o degrau de 3,7 cm.</summary>
        public static List<Remendo> RemendosDaParede(int submalha) => new List<Remendo>
        {
            new Remendo { Submalha = submalha, Normal = Vector3.back, Cantos = new[]
            {
                new Vector3(XOeste, 0f, ZNorteLeste), new Vector3(XLeste, 0f, ZNorteLeste),
                new Vector3(XLeste, Altura, ZNorteLeste), new Vector3(XOeste, Altura, ZNorteLeste),
            } },
            new Remendo { Submalha = submalha, Normal = Vector3.left, Cantos = new[]
            {
                new Vector3(XOeste, 0f, ZNorteLeste), new Vector3(XOeste, 0f, ZNorteOeste),
                new Vector3(XOeste, Altura, ZNorteOeste), new Vector3(XOeste, Altura, ZNorteLeste),
            } },
        };

        /// <summary>Chão sob o bloco (o piso tem recorte ali) e sob o dente, que sai junto com a caixa.</summary>
        public static List<Remendo> RemendosDoPiso(int submalha) => new List<Remendo>
        {
            new Remendo { Submalha = submalha, Normal = Vector3.up, Cantos = new[]
            {
                new Vector3(XOeste, 0f, ZSul), new Vector3(XLeste, 0f, ZSul),
                new Vector3(XLeste, 0f, ZNorteLeste), new Vector3(XOeste, 0f, ZNorteLeste),
            } },
        };

        /// <summary>
        /// Aponta a malha visível, a colisão das paredes e a malha do piso para cópias sem a divisória. Parte sempre
        /// das originais (FBX, ArchitectureCollision.asset, WalkableFloor.asset), nunca das cópias já geradas.
        /// </summary>
        public static void Aplicar(MeshFilter baseVisivel, MeshCollider colisaoDasParedes, MeshCollider pisoCaminhavel)
        {
            var caixa = PlantaDaTrilha.DivisoriaDaSala2;

            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(PlantaDaTrilha.ModeloDoPredio);
            var baseOriginal = modelo ? modelo.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.sharedMesh && m.name == PlantaDaTrilha.NomeDaBase)?.sharedMesh : null;
            if (!baseOriginal) throw new InvalidOperationException("Malha Base ausente no modelo do prédio.");
            var colisaoOriginal = AssetDatabase.LoadAssetAtPath<Mesh>(PlantaDaTrilha.MalhaDeColisaoDasParedes);
            if (!colisaoOriginal) throw new InvalidOperationException("Malha de colisão ausente: " + PlantaDaTrilha.MalhaDeColisaoDasParedes);

            var remendosDaBase = RemendosDaParede(PlantaDaTrilha.SubmalhaDasParedes);
            remendosDaBase.AddRange(RemendosDoPiso(PlantaDaTrilha.SubmalhaDasParedes));
            var semBase = SemADivisoria(baseOriginal, baseVisivel.transform, caixa, remendosDaBase);
            var semColisao = SemADivisoria(colisaoOriginal, colisaoDasParedes.transform, caixa, RemendosDaParede(0));
            var gravadaBase = Gravar(semBase, "Base"); // Gravar destrói a cópia quando o asset já existe: dali em diante vale só a gravada
            baseVisivel.sharedMesh = gravadaBase;
            EditorUtility.SetDirty(baseVisivel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(baseVisivel);
            var gravadaColisao = Gravar(semColisao, "ArchitectureCollision");
            colisaoDasParedes.sharedMesh = gravadaColisao;
            EditorUtility.SetDirty(colisaoDasParedes);
            PrefabUtility.RecordPrefabInstancePropertyModifications(colisaoDasParedes);
            Debug.Log($"Divisória da Sala 2 retirada: Base {Triangulos(baseOriginal)} -> {Triangulos(gravadaBase)} triângulos, colisão {Triangulos(colisaoOriginal)} -> {Triangulos(gravadaColisao)}.");

            if (!pisoCaminhavel) throw new ArgumentNullException(nameof(pisoCaminhavel), "Sem o piso caminhável o chão sob a divisória fica sem colisão.");
            var pisoOriginal = AssetDatabase.LoadAssetAtPath<Mesh>(PlantaDaTrilha.MalhaDoPisoCaminhavel);
            if (!pisoOriginal) throw new InvalidOperationException("Malha do piso ausente: " + PlantaDaTrilha.MalhaDoPisoCaminhavel);
            var semPiso = SemADivisoria(pisoOriginal, pisoCaminhavel.transform, caixa, RemendosDoPiso(0));
            var gravadoPiso = Gravar(semPiso, "WalkableFloor");
            pisoCaminhavel.sharedMesh = gravadoPiso;
            EditorUtility.SetDirty(pisoCaminhavel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pisoCaminhavel);
            Debug.Log($"Piso sob a divisória refeito: {Triangulos(pisoOriginal)} -> {Triangulos(gravadoPiso)} triângulos.");
        }

        static int Triangulos(Mesh m) => m.triangles.Length / 3;

        /// <summary>
        /// Devolve uma cópia da malha (no espaço local do dono) sem os triângulos com todos os vértices dentro da caixa do mundo,
        /// mais os retângulos de <paramref name="remendos"/>. Normais, tangentes e UV dos remendos saem do triângulo vizinho que
        /// está no mesmo plano, para a textura seguir sem emenda.
        /// </summary>
        public static Mesh SemADivisoria(Mesh original, Transform dono, Bounds caixa, IList<Remendo> remendos)
        {
            var copia = new Mesh { name = original.name + SufixoDaCopia, indexFormat = original.indexFormat };
            var vertices = new List<Vector3>(original.vertices);
            var normais = new List<Vector3>(original.normals);
            var tangentes = new List<Vector4>(original.tangents);
            var uvs = new List<Vector2>(); original.GetUVs(0, uvs);
            bool temNormais = normais.Count == vertices.Count, temTangentes = tangentes.Count == vertices.Count, temUv = uvs.Count == vertices.Count;
            var triangulos = new List<List<int>>();
            for (int s = 0; s < original.subMeshCount; s++)
            {
                var dados = original.GetTriangles(s);
                var mantidos = new List<int>(dados.Length);
                for (int i = 0; i < dados.Length; i += 3)
                {
                    bool dentro = true;
                    for (int k = 0; k < 3 && dentro; k++) dentro = caixa.Contains(dono.TransformPoint(vertices[dados[i + k]]));
                    if (dentro) continue;
                    mantidos.Add(dados[i]); mantidos.Add(dados[i + 1]); mantidos.Add(dados[i + 2]);
                }
                triangulos.Add(mantidos);
            }

            foreach (var remendo in remendos)
            {
                int b = vertices.Count;
                var normalLocal = dono.InverseTransformDirection(remendo.Normal).normalized;
                var referencia = temUv ? AcharReferencia(original, dono, remendo) : null;
                foreach (var canto in remendo.Cantos)
                {
                    vertices.Add(dono.InverseTransformPoint(canto));
                    if (temNormais) normais.Add(normalLocal);
                    if (temUv) uvs.Add(referencia != null ? referencia.Uv(canto) : Vector2.zero);
                    if (temTangentes) tangentes.Add(referencia != null ? referencia.Tangente : new Vector4(1f, 0f, 0f, -1f));
                }
                var lista = triangulos[remendo.Submalha];
                // O sentido vem da normal: a Unity vê como frente o lado de onde o triângulo parece horário, e
                // cross(b - a, c - a) aponta para esse lado nas malhas do projeto (o EnvironmentSetup classifica o piso assim).
                var mundo = remendo.Cantos;
                foreach (var t in new[] { new[] { 0, 2, 1 }, new[] { 0, 3, 2 } })
                {
                    var lado = Vector3.Cross(mundo[t[1]] - mundo[t[0]], mundo[t[2]] - mundo[t[0]]);
                    if (Vector3.Dot(lado, remendo.Normal) < 0f) (t[1], t[2]) = (t[2], t[1]);
                    lista.Add(b + t[0]); lista.Add(b + t[1]); lista.Add(b + t[2]);
                }
            }

            copia.SetVertices(vertices);
            if (temNormais) copia.SetNormals(normais);
            if (temTangentes) copia.SetTangents(tangentes);
            if (temUv) copia.SetUVs(0, uvs);
            copia.subMeshCount = triangulos.Count;
            for (int s = 0; s < triangulos.Count; s++) copia.SetTriangles(triangulos[s], s);
            copia.RecalculateBounds();
            return copia;
        }

        sealed class Referencia
        {
            public Vector3 P0, E1, E2;
            public Vector2 Uv0, DUv1, DUv2;
            public Vector4 Tangente;

            /// <summary>UV afim do ponto (que está no plano do triângulo de referência).</summary>
            public Vector2 Uv(Vector3 p)
            {
                var d = p - P0;
                float g11 = Vector3.Dot(E1, E1), g12 = Vector3.Dot(E1, E2), g22 = Vector3.Dot(E2, E2);
                float det = g11 * g22 - g12 * g12;
                if (Mathf.Abs(det) < 1e-12f) return Uv0;
                float a = Vector3.Dot(d, E1), c = Vector3.Dot(d, E2);
                float s = (a * g22 - c * g12) / det, t = (c * g11 - a * g12) / det;
                return Uv0 + s * DUv1 + t * DUv2;
            }
        }

        /// <summary>Triângulo da malha original no mesmo plano e voltado para o mesmo lado do remendo, o mais perto dele.</summary>
        static Referencia AcharReferencia(Mesh original, Transform dono, Remendo remendo)
        {
            var vertices = original.vertices;
            var tangentes = original.tangents;
            var uvs = new List<Vector2>(); original.GetUVs(0, uvs);
            var centro = remendo.Cantos.Aggregate(Vector3.zero, (a, c) => a + c) / remendo.Cantos.Length;
            Referencia melhor = null;
            float menor = float.MaxValue;
            var dados = original.GetTriangles(remendo.Submalha);
            for (int i = 0; i < dados.Length; i += 3)
            {
                var p0 = dono.TransformPoint(vertices[dados[i]]);
                var p1 = dono.TransformPoint(vertices[dados[i + 1]]);
                var p2 = dono.TransformPoint(vertices[dados[i + 2]]);
                var cruz = Vector3.Cross(p1 - p0, p2 - p0);
                if (cruz.magnitude < 1e-4f) continue;
                var n = cruz.normalized;
                if (Vector3.Dot(n, remendo.Normal) < .99f || Mathf.Abs(Vector3.Dot(n, p0 - remendo.Cantos[0])) > .01f) continue;
                float distancia = Vector3.Distance((p0 + p1 + p2) / 3f, centro);
                if (distancia >= menor) continue;
                menor = distancia;
                melhor = new Referencia
                {
                    P0 = p0, E1 = p1 - p0, E2 = p2 - p0, Uv0 = uvs[dados[i]],
                    DUv1 = uvs[dados[i + 1]] - uvs[dados[i]], DUv2 = uvs[dados[i + 2]] - uvs[dados[i]],
                    Tangente = tangentes.Length == vertices.Length ? tangentes[dados[i]] : new Vector4(1f, 0f, 0f, -1f),
                };
            }
            return melhor;
        }

        /// <summary>Caminho da malha gerada para a original de nome <paramref name="nome"/>.</summary>
        public static string Caminho(string nome) => PastaDasMalhas + nome + SufixoDaCopia + ".asset";

        public static Mesh Gravar(Mesh nova, string nome)
        {
            nova.name = nome + SufixoDaCopia;
            var caminho = Caminho(nome);
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            if (existente)
            {
                EditorUtility.CopySerialized(nova, existente);
                UnityEngine.Object.DestroyImmediate(nova);
                EditorUtility.SetDirty(existente);
                AssetDatabase.SaveAssets();
                return existente;
            }
            AssetDatabase.CreateAsset(nova, caminho);
            AssetDatabase.SaveAssets();
            return nova;
        }
    }
}
