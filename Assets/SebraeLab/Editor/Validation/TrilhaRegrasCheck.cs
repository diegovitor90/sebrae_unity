using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using SebraeLab.Missions;

namespace SebraeLab.Editor
{
    /// <summary>
    /// Teste em EditMode das regras da trilha no prédio: onde o marcador fica e o que diz em cada estado, quando a seta aparece e
    /// se cada peça da planta fica na sala certa. Resultado em Logs/trilha-regras-check.txt.
    /// </summary>
    public static class TrilhaRegrasCheck
    {
        const string Report = "Logs/trilha-regras-check.txt";

        [MenuItem("Sebrae Lab/Verificação/Regras da trilha")]
        static void Menu() => Debug.Log("TrilhaRegrasCheck: " + (Run() == 0 ? "OK" : "FALHA") + ". Detalhes em " + Report);

        /// <summary>Para -executeMethod: fecha o Unity com 0 (ok) ou 1 (falha).</summary>
        public static void RunFromCommandLine() => EditorApplication.Exit(Run() == 0 ? 0 : 1);

        public static int Run()
        {
            var texto = new StringBuilder();
            int falhas = 0;
            void Check(bool ok, string mensagem)
            {
                if (!ok) falhas++;
                texto.AppendLine((ok ? "OK    " : "FALHA ") + mensagem);
            }
            bool Igual(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .001f;
            EstadoDaTrilha Estado(ManagerMissionState gerente, EtapaExpediente etapa) => new EstadoDaTrilha { Gerente = gerente, Etapa = etapa };
            const ManagerMissionState Concluido = ManagerMissionState.Completed;

            texto.AppendLine("== Marcador (alvo e frase)");
            bool Frase(EstadoDaTrilha e, string esperada) => GuiaDaTrilha.Alvo(e).Frase == esperada;
            Vector3 Ponto(EstadoDaTrilha e) => GuiaDaTrilha.Alvo(e).Ponto;
            Check(Igual(Ponto(Estado(ManagerMissionState.FindManager, EtapaExpediente.Sala)), PlantaDaTrilha.AlvoDoGerente)
                  && Frase(Estado(ManagerMissionState.FindManager, EtapaExpediente.Sala), "Falar com o gerente"),
                "procurando o gerente: marcador sobre a cabeça dele, 'Falar com o gerente'");
            Check(Igual(Ponto(Estado(ManagerMissionState.Dialogue, EtapaExpediente.Sala)), PlantaDaTrilha.AlvoDoGerente),
                "na conversa: o marcador continua sobre o gerente");
            Check(Igual(Ponto(Estado(ManagerMissionState.FindRoom, EtapaExpediente.Sala)), PlantaDaTrilha.AlvoDaPortaDaSala2)
                  && Frase(Estado(ManagerMissionState.FindRoom, EtapaExpediente.Sala), "Entrar na Sala 2"),
                "procurando a sala: marcador no topo da porta da Sala 2");
            Check(Igual(Ponto(Estado(Concluido, EtapaExpediente.Sala)), PlantaDaTrilha.AlvoDaPortaDaSala2),
                "sala concluída, etapa ainda Sala: marcador fica na porta");
            Check(Igual(Ponto(Estado(Concluido, EtapaExpediente.Mural)), PlantaDaTrilha.AlvoDoMural)
                  && Frase(Estado(Concluido, EtapaExpediente.Mural), "Ler o mural"),
                "mural: marcador no botão, 'Ler o mural'");
            Check(Igual(Ponto(Estado(Concluido, EtapaExpediente.Cafe)), PlantaDaTrilha.CopoDeCafe)
                  && Frase(Estado(Concluido, EtapaExpediente.Cafe), "Pegar o café"),
                "café na bancada: marcador no copo, 'Pegar o café'");
            var cafe = Estado(Concluido, EtapaExpediente.Cafe);
            cafe.CafeNaMao = true;
            Check(Igual(Ponto(cafe), PlantaDaTrilha.Pires) && Frase(cafe, "Levar o café à Sala 2"),
                "café na mão: marcador no pires, 'Levar o café à Sala 2'");

            var livro = Estado(Concluido, EtapaExpediente.Organizacao);
            livro.ProximoItem = PlantaDaTrilha.InicioDosLivros[0];
            livro.TipoDoItem = TipoDeItem.Livro;
            Check(Igual(Ponto(livro), PlantaDaTrilha.InicioDosLivros[0]) && Frase(livro, "Pegar o livro"),
                "organização, mão vazia: marcador no livro, 'Pegar o livro'");
            livro.DestinoDoItemNaMao = PlantaDaTrilha.DestinoDosLivros[0];
            Check(Igual(Ponto(livro), PlantaDaTrilha.DestinoDosLivros[0]) && Frase(livro, "Guardar o livro na estante"),
                "livro na mão: marcador na estante, 'Guardar o livro na estante'");
            var cadeira = Estado(Concluido, EtapaExpediente.Organizacao);
            cadeira.ProximoItem = PlantaDaTrilha.InicioDasCadeiras[0];
            cadeira.TipoDoItem = TipoDeItem.Cadeira;
            Check(Frase(cadeira, "Pegar a cadeira"), "cadeira a pegar: 'Pegar a cadeira'");
            cadeira.DestinoDoItemNaMao = PlantaDaTrilha.DestinoDasCadeiras[0];
            Check(Igual(Ponto(cadeira), PlantaDaTrilha.DestinoDasCadeiras[0]) && Frase(cadeira, "Levar a cadeira à mesa"),
                "cadeira na mão: marcador no lugar dela, 'Levar a cadeira à mesa'");
            var notebook = Estado(Concluido, EtapaExpediente.Organizacao);
            notebook.ProximoItem = PlantaDaTrilha.InicioDosNotebooks[0];
            notebook.TipoDoItem = TipoDeItem.Notebook;
            Check(Frase(notebook, "Pegar o notebook"), "notebook a pegar: 'Pegar o notebook'");
            notebook.DestinoDoItemNaMao = PlantaDaTrilha.DestinoDosNotebooks[0];
            Check(Frase(notebook, "Levar o notebook à mesa"), "notebook na mão: 'Levar o notebook à mesa'");
            Check(Igual(Ponto(Estado(Concluido, EtapaExpediente.Organizacao)), PlantaDaTrilha.AlvoDaPortaDaDescompressao),
                "organização sem item pendente: marcador na porta da descompressão");
            var fim = Estado(Concluido, EtapaExpediente.Descompressao);
            Check(Igual(Ponto(fim), PlantaDaTrilha.AlvoDaPortaDaDescompressao) && Frase(fim, "Entrar na descompressão"),
                "fim do expediente: marcador na porta da descompressão, 'Entrar na descompressão'");
            fim.DescompressaoLiberada = true;
            Check(Igual(Ponto(fim), PlantaDaTrilha.AlvoDaPortaDaDescompressao), "descompressão liberada: o alvo continua na porta");

            foreach (var d in new[] { PlantaDaTrilha.AlvoDoGerente, PlantaDaTrilha.AlvoDaPortaDaSala2, PlantaDaTrilha.AlvoDoMural,
                         PlantaDaTrilha.AlvoDaPortaDaDescompressao, PlantaDaTrilha.CopoDeCafe, PlantaDaTrilha.Pires })
                Check(PlantaDaTrilha.Predio.Contains(d), $"alvo em {d} fica dentro do prédio");

            var paradas = new[]
            {
                PlantaDaTrilha.ParadaDoGerente, PlantaDaTrilha.ParadaDaPortaDaSala2, PlantaDaTrilha.ParadaDoMural, PlantaDaTrilha.ParadaDaBancada,
                PlantaDaTrilha.ParadaDoPires, PlantaDaTrilha.ParadaDaPortaDosFundos, PlantaDaTrilha.ParadaDaPortaDoAnexo
            };
            foreach (var d in paradas)
                Check(d.y == 0f && PlantaDaTrilha.Predio.Contains(d + Vector3.up), $"parada em {d} fica no chão e dentro do prédio");

            texto.AppendLine().AppendLine("== Seta");
            var cabeca = Vector3.zero;
            var frente = Vector3.forward;
            Check(!GuiaDaTrilha.SetaVisivel(cabeca, frente, Quaternion.Euler(0f, 49f, 0f) * Vector3.forward * 5f), "a 49° do centro, a seta fica escondida");
            Check(GuiaDaTrilha.SetaVisivel(cabeca, frente, Quaternion.Euler(0f, 51f, 0f) * Vector3.forward * 5f), "a 51° do centro, a seta aparece");
            Check(GuiaDaTrilha.SetaVisivel(cabeca, frente, Vector3.back * 5f), "com o marcador atrás, a seta aparece");
            Check(!GuiaDaTrilha.SetaVisivel(cabeca, frente + Vector3.down * 3f, Vector3.forward * 5f + Vector3.up * 2f),
                "só o plano do chão conta: olhar para baixo não esconde o marcador da frente");
            Check(GuiaDaTrilha.AnguloHorizontal(cabeca, frente, Vector3.right * 5f) > 0f, "ângulo positivo é à direita");
            Check(GuiaDaTrilha.SetaDoHud(cabeca, frente, Vector3.right * 5f).EndsWith("→"), "HUD do PC: marcador à direita");
            Check(GuiaDaTrilha.SetaDoHud(cabeca, frente, Vector3.left * 5f).StartsWith("←"), "HUD do PC: marcador à esquerda");
            Check(GuiaDaTrilha.SetaDoHud(cabeca, frente, Vector3.back * 5f).StartsWith("↓"), "HUD do PC: marcador atrás");
            Check(GuiaDaTrilha.SetaDoHud(cabeca, frente, Vector3.forward * 5f) == "", "HUD do PC: marcador na frente, sem seta");

            texto.AppendLine().AppendLine("== Planta");
            Check(PlantaDaTrilha.Sala2.Contains(PlantaDaTrilha.MesaDoEscritorio) && PlantaDaTrilha.Sala2.Contains(PlantaDaTrilha.Pires),
                "mesa e pires dentro da Sala 2 (Sala A)");
            Check(PlantaDaTrilha.Sala2.Contains(PlantaDaTrilha.AreaDeConclusao + Vector3.up), "área de conclusão dentro da Sala 2");
            Check(PlantaDaTrilha.Copa.Contains(PlantaDaTrilha.CopoDeCafe), "copo de café na copa");
            foreach (var p in PlantaDaTrilha.InicioDosLivros) Check(PlantaDaTrilha.Fundos.Contains(p), $"livro começa nos fundos ({p})");
            foreach (var p in PlantaDaTrilha.InicioDosNotebooks) Check(PlantaDaTrilha.Fundos.Contains(p), $"notebook começa nos fundos ({p})");
            foreach (var p in PlantaDaTrilha.InicioDasCadeiras) Check(PlantaDaTrilha.Fundos.Contains(p), $"cadeira começa nos fundos ({p})");
            foreach (var p in PlantaDaTrilha.DestinoDosLivros) Check(PlantaDaTrilha.Fundos.Contains(p), $"destino de livro nos fundos ({p})");
            foreach (var p in PlantaDaTrilha.DestinoDasCadeiras) Check(PlantaDaTrilha.Fundos.Contains(p), $"destino de cadeira nos fundos ({p})");
            foreach (var p in PlantaDaTrilha.DestinoDosNotebooks) Check(PlantaDaTrilha.Fundos.Contains(p), $"destino de notebook nos fundos ({p})");
            Check(Igual(PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDosLivros[0]), new Vector3(-3.7f, 0f, -10.4f)),
                "livro 1 a pegar: a pessoa fica ao norte da mesa, em z −10,4");
            Check(Igual(PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.DestinoDosLivros[0]), new Vector3(-4.5f, 0f, -10.8f)),
                "livro na estante: a pessoa fica a 65 cm da estante, sem encostar na parede");
            Check(Igual(PlantaDaTrilha.ChaoDiante(PlantaDaTrilha.InicioDasCadeiras[0]), new Vector3(.2f, 0f, -10.0f)),
                "cadeira 1: a pessoa fica ao lado dela, em x 0,2");
            Check(Mathf.Abs(PlantaDaTrilha.PortaDosFundosParaOAnexo.x - PlantaDaTrilha.FaceInternaDosFundos) < .001f
                  && Mathf.Abs(PlantaDaTrilha.PlacaDaPortaDoAnexo.x - 3.93f) < .001f,
                "a porta da descompressão encosta na face da parede (x 3,96) e a placa fica a 3 cm dela (x 3,93)");
            Check(PlantaDaTrilha.Fundos.Contains(PlantaDaTrilha.ChegadaDosFundos + Vector3.up)
                  && PlantaDaTrilha.Fundos.Contains(PlantaDaTrilha.ParadaDaPortaDoAnexo + Vector3.up),
                "chegada e parada da porta do anexo nos fundos");
            Check(PlantaDaTrilha.Anexo.Contains(PlantaDaTrilha.ChegadaNoAnexo + Vector3.up), "chegada dentro do anexo");
            Check(Igual(PlantaDaTrilha.NaDescompressao(new Vector3(48f, 0f, 0f)), new Vector3(11.35f, 0f, -7.5f)),
                "anexo deslocado para o leste dos fundos");
            Check(Igual(PlantaDaTrilha.NaDescompressao(new Vector3(48f, 1.6f, 0f)), PlantaDaTrilha.Anexo.center),
                "os limites do anexo acompanham o deslocamento");
            var paredesDoAnexo = new Bounds(PlantaDaTrilha.Anexo.center, PlantaDaTrilha.Anexo.size + new Vector3(.14f, 0f, .14f));
            Check(paredesDoAnexo.min.x >= PlantaDaTrilha.FaceLesteDoPredio && paredesDoAnexo.max.z <= PlantaDaTrilha.InicioDoVidroDaRecepcao,
                $"as paredes do anexo não invadem o prédio nem o vidro da recepção (x mínimo {paredesDoAnexo.min.x:0.##}, z máximo {paredesDoAnexo.max.z:0.##})");
            Check(Mathf.Abs(PlantaDaTrilha.PortaDosFundosParaOAnexo.z - PlantaDaTrilha.PortaDoAnexoParaOsFundos.z) < .01f
                  && PlantaDaTrilha.PortaDoAnexoParaOsFundos.x > PlantaDaTrilha.PortaDosFundosParaOAnexo.x,
                "as duas portas ficam frente a frente, uma de cada lado da parede");
            Check(PlantaDaTrilha.GuinadaDaPortaDosFundosParaOAnexo == 270f && PlantaDaTrilha.GuinadaDaPortaDoAnexoParaOsFundos == 90f,
                "a folha de cada porta fica virada para a sala de onde se usa");
            Check(PlantaDaTrilha.GuinadaDeChegadaNoAnexo == 90f && PlantaDaTrilha.GuinadaDeChegadaDosFundos == 270f,
                "chega-se ao anexo olhando para leste e aos fundos olhando para oeste");
            Check(PlantaDaTrilha.GuinadaDaPlacaDaPortaDoAnexo == 90f && PlantaDaTrilha.GuinadaDaPlacaDeVolta == 270f,
                "placas das portas: 90° nos fundos (lida olhando para leste) e 270° no anexo (olhando para oeste)");
            var noAnexo = Estado(Concluido, EtapaExpediente.Descompressao);
            noAnexo.DescompressaoLiberada = true;
            noAnexo.NoAnexo = true;
            Check(Igual(GuiaDaTrilha.Alvo(noAnexo).Ponto, PlantaDaTrilha.AlvoDaPortaDaDescompressao),
                "no anexo, o alvo continua sendo a porta (quem apaga marcador e seta é o InternshipDay)");

            texto.AppendLine().AppendLine("== Textos");
            var caminhoAntigo = new[] { @"\bpraça\b", @"\bgaleria\b", @"\bala\b", @"marcas azuis", @"marcações azuis", @"\bcoworking\b" };
            foreach (var arquivo in new[]
            {
                "Assets/SebraeLab/Scripts/Missions/InternshipDay.cs",
                "Assets/SebraeLab/Scripts/Missions/ManagerMission.cs",
                "Assets/SebraeLab/Scripts/Missions/MissionManager.cs",
            })
            {
                var literais = Regex.Matches(File.ReadAllText(arquivo), "\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(m => m.Groups[1].Value);
                var achados = literais.Where(l => caminhoAntigo.Any(p => Regex.IsMatch(l, p, RegexOptions.IgnoreCase))).ToList();
                Check(achados.Count == 0, $"{Path.GetFileName(arquivo)}: nenhum texto fala do caminho antigo ({string.Join(" | ", achados.Take(3))})");
            }
            var textoVelho = new[] { @"luz dourada", @"\ba luz\b", @"siga a luz", @"maçaneta amarela", @"mesmo número", @"mire na marca" };
            foreach (var arquivo in new[]
            {
                "Assets/SebraeLab/Scripts/Missions/InternshipDay.cs",
                "Assets/SebraeLab/Scripts/Missions/ManagerMission.cs",
                "Assets/SebraeLab/Scripts/Missions/GuiaDaTrilha.cs",
            })
            {
                var literais = Regex.Matches(File.ReadAllText(arquivo), "\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Select(m => m.Groups[1].Value);
                var achados = literais.Where(l => textoVelho.Any(p => Regex.IsMatch(l, p, RegexOptions.IgnoreCase))).ToList();
                Check(achados.Count == 0, $"{Path.GetFileName(arquivo)}: nenhum texto fala de luz, maçaneta amarela ou marca ({string.Join(" | ", achados.Take(3))})");
            }

            texto.AppendLine().AppendLine(falhas == 0 ? "RESULTADO: OK" : $"RESULTADO: FALHA ({falhas})");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Report, texto.ToString());
            return falhas;
        }
    }
}
