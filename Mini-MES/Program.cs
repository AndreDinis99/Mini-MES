// ============================================================================
// MINI-MES - Leitor de BODs
// ----------------------------------------------------------------------------
// Simula a parte do MES que recebe ordens de produção do ERP (ex.: Infor LN).
// As ordens chegam como ficheiros XML (BODs) na pasta "entrada".
// Para cada ficheiro, o programa:
//   1. Lê o XML
//   2. Valida TODOS os campos e junta todos os problemas encontrados
//   3. Move o ficheiro para "processados" (sucesso) ou "erros" (falha)
//   4. Regista tudo em logs: na consola E num ficheiro por dia (Serilog)
// ============================================================================

using System.Globalization;   // CultureInfo: para ler números sempre com "." decimal
using System.Text;            // Encoding: para a consola mostrar bem os acentos
using System.Xml;             // XmlException: o erro que o .NET dá quando o XML é inválido
using System.Xml.Linq;        // XDocument / XElement: ler e navegar em XML
using Serilog;                // Biblioteca de logging


// ----------------------------------------------------------------------------
// 1. CONFIGURAR OS LOGS (Serilog)
// ----------------------------------------------------------------------------
// Garante que "ç", "ã", "é"... aparecem bem na consola do Windows.
Console.OutputEncoding = Encoding.UTF8;

// Formato de cada linha de log. Exemplo do resultado:
//   2026-12-04 15:30:01.234 [INF] BOD abc-123: ordem SFC001234 recebida...
//   {Level:u3}   -> nível em 3 letras maiúsculas: INF, WRN, ERR, DBG
//   {Message:lj} -> a mensagem (lj = textos sem aspas à volta)
//   {Exception}  -> se houver uma exceção, mostra a stack trace por baixo
const string formatoLog =
    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

// Log.Logger é o "logger" global usado no resto do programa.
// Configuramos DOIS destinos (em Serilog chamam-se "sinks"):
Log.Logger = new LoggerConfiguration()
    // Nível mínimo geral: regista tudo a partir de Debug.
    .MinimumLevel.Debug()

    // Destino 1: a CONSOLA. Só mostra a partir de Information, para não a
    // encher com detalhes técnicos (Debug).
    .WriteTo.Console(
        outputTemplate: formatoLog,
        restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information)

    // Destino 2: um FICHEIRO de texto, com tudo (incluindo Debug).
    // RollingInterval.Day cria um ficheiro novo por dia:
    //   logs/mini-mes-20261204.txt, logs/mini-mes-20261205.txt, ...
    // Fica em bin\Debug\net10.0\logs\ (a pasta onde o programa corre).
    .WriteTo.File(
        path: Path.Combine("logs", "mini-mes-.txt"),
        rollingInterval: RollingInterval.Day,
        outputTemplate: formatoLog)

    .CreateLogger();


// ----------------------------------------------------------------------------
// 2. PROGRAMA PRINCIPAL
// ----------------------------------------------------------------------------
// O try/finally exterior garante que, aconteça o que acontecer, os logs são
// todos escritos no ficheiro antes de o programa terminar (Log.CloseAndFlush).
try
{
    var pastaEntrada     = "entrada";       // onde chegam os BODs (simula o ION)
    var pastaProcessados = "processados";   // BODs tratados com sucesso
    var pastaErros       = "erros";         // BODs rejeitados

    Directory.CreateDirectory(pastaEntrada);
    Directory.CreateDirectory(pastaProcessados);
    Directory.CreateDirectory(pastaErros);

    // Repara na forma de escrever logs no Serilog: em vez de juntar o texto
    // com $"...", usamos {NomeDaPropriedade} e passamos os valores à parte.
    // Isto chama-se LOG ESTRUTURADO: o valor fica guardado como um campo
    // (ex.: Pasta = "C:\..."), que ferramentas como o Seq conseguem pesquisar.
    Log.Information("Mini-MES iniciado. A ler BODs de {Pasta}", Path.GetFullPath(pastaEntrada));

    var ficheiros = Directory.GetFiles(pastaEntrada, "*.xml");

    // Warning (WRN): não é um erro, mas é estranho e vale a pena registar.
    if (ficheiros.Length == 0)
        Log.Warning("Nenhum BOD encontrado na pasta {Pasta}", pastaEntrada);

    // Contadores para o resumo no fim.
    var totalProcessados = 0;
    var totalRejeitados  = 0;

    foreach (var ficheiro in ficheiros)
    {
        var nome = Path.GetFileName(ficheiro);

        // Debug (DBG): detalhe técnico. Só aparece no ficheiro de log.
        Log.Debug("A processar {Ficheiro}", nome);

        // Lista onde vamos juntar TODOS os problemas do ficheiro.
        // Assim, se faltarem 2 campos, o log diz os 2 de uma vez.
        var erros = new List<string>();

        // Dados para dar contexto aos logs. Começam vazios (null) e são
        // preenchidos se for possível lê-los, mesmo que o BOD tenha erros.
        string? bodId       = null;
        string? numeroOrdem = null;

        try
        {
            // --- 2.1 Ler o XML ---------------------------------------------------
            var doc = LeitorBod.CarregarXml(ficheiro, erros);

            if (doc is not null)
            {
                // --- 2.2 Contexto para os logs -------------------------------------
                // "?." = "se o da esquerda for null, pára e devolve null"
                // (em vez de rebentar com NullReferenceException).
                bodId       = doc.Descendants("BODID").FirstOrDefault()?.Value;
                numeroOrdem = doc.Descendants("ProductionOrderHeader").FirstOrDefault()
                                 ?.Element("DocumentID")?.Element("ID")?.Value;

                // --- 2.3 Ler e validar a ordem --------------------------------------
                // Devolve a ordem se estiver tudo bem, ou null se houver erros.
                // Os problemas encontrados ficam na lista "erros".
                var ordem = LeitorBod.LerOrdem(doc, erros);

                if (ordem is not null)
                {
                    // --- 2.4 Sucesso ----------------------------------------------
                    Log.Information(
                        "BOD {BodId}: ordem {NumeroOrdem} recebida, {Quantidade} {Unidade} de {Artigo}",
                        bodId, ordem.Numero, ordem.Quantidade, ordem.Unidade, ordem.Artigo);

                    File.Move(ficheiro, Path.Combine(pastaProcessados, nome), overwrite: true);
                    totalProcessados++;
                    continue;   // salta para o próximo ficheiro
                }
            }

            // --- 2.5 BOD rejeitado (erros de validação) ------------------------------
            // Se chegámos aqui, houve erros. string.Join junta a lista num só
            // texto, separado por "; ".
            Log.Error(
                "{Ficheiro} rejeitado (BOD {BodId}, ordem {NumeroOrdem}): {Motivos}",
                nome, bodId ?? "desconhecido", numeroOrdem ?? "desconhecida", string.Join("; ", erros));
            // "??" = "se o da esquerda for null, usa o da direita".

            File.Move(ficheiro, Path.Combine(pastaErros, nome), overwrite: true);
            totalRejeitados++;
        }
        catch (Exception ex)
        {
            // --- 2.6 Erro INESPERADO ----------------------------------------------
            // Os problemas previstos (campos em falta, XML inválido...) são
            // tratados em cima sem exceções. Se chegarmos aqui, é algo que não
            // previmos (ex.: ficheiro bloqueado, sem permissões, disco cheio).
            // Passamos o "ex" ao Serilog para o log incluir a stack trace completa.
            Log.Error(ex, "Erro inesperado ao processar {Ficheiro} (BOD {BodId})",
                nome, bodId ?? "desconhecido");

            // Tentamos mover para "erros". Se até isso falhar, o ficheiro fica
            // na pasta de entrada e voltará a ser tentado na próxima execução.
            try { File.Move(ficheiro, Path.Combine(pastaErros, nome), overwrite: true); }
            catch (Exception exMover) { Log.Error(exMover, "Não foi possível mover {Ficheiro} para {Pasta}", nome, pastaErros); }

            totalRejeitados++;
        }
    }

    // --- 2.7 Resumo final ---------------------------------------------------------
    Log.Information("Processamento concluído: {Processados} processados, {Rejeitados} rejeitados",
        totalProcessados, totalRejeitados);
}
finally
{
    // Escreve no ficheiro tudo o que ainda estiver em memória e fecha-o.
    Log.CloseAndFlush();
}


// ============================================================================
// 3. LEITURA E VALIDAÇÃO DO BOD
// ============================================================================
// Separámos esta lógica numa classe própria para o código principal ficar
// mais fácil de ler. "static" = não é preciso criar um objeto para a usar:
// chama-se diretamente LeitorBod.LerOrdem(...).
static class LeitorBod
{
    // Carrega o ficheiro XML. Devolve null (e acrescenta um erro à lista) se o ficheiro estiver vazio ou o XML for inválido.
    public static XDocument? CarregarXml(string ficheiro, List<string> erros)
    {
        // Um ficheiro com 0 bytes daria o erro pouco claro "Root element is missing". Verificamos antes, para dar uma mensagem melhor.
        if (new FileInfo(ficheiro).Length == 0)
        {
            erros.Add("Ficheiro vazio");
            return null;
        }

        try
        {
            return XDocument.Load(ficheiro);
        }
        catch (XmlException ex)
        {
            // A XmlException diz em que linha e posição está o problema.
            // Mostramos isso em português, e a mensagem original do .NET a seguir.
            erros.Add($"XML mal formado na linha {ex.LineNumber}, posição {ex.LinePosition} ({ex.Message})");
            return null;
        }
    }

    // Lê a ordem de produção do BOD e valida todos os campos.
    // Devolve a ordem se estiver tudo certo, ou null se houver algum erro.
    public static OrdemProducao? LerOrdem(XDocument doc, List<string> erros)
    {
        // --- Identificador da mensagem ---
        var bodId = doc.Descendants("BODID").FirstOrDefault()?.Value;
        ValidarObrigatorio(bodId, "BODID", erros);

        // --- Bloco principal da ordem ---
        // Se nem este bloco existir, não vale a pena continuar.
        var header = doc.Descendants("ProductionOrderHeader").FirstOrDefault();
        if (header is null)
        {
            erros.Add("Bloco obrigatório em falta: ProductionOrderHeader");
            return null;
        }

        // --- Campos de texto ---
        // Com "?." cada passo devolve null se o elemento não existir, em vez
        // de rebentar. Depois, ValidarObrigatorio regista o erro com o NOME
        // do campo, que é o que faltava nas mensagens antigas.
        var numero  = header.Element("DocumentID")?.Element("ID")?.Value;
        var artigo  = header.Element("ItemID")?.Element("ID")?.Value;
        var qtdTexto = header.Element("Quantity")?.Value;
        var unidade = header.Element("Quantity")?.Attribute("unitCode")?.Value;

        ValidarObrigatorio(numero,   "DocumentID/ID (número da ordem)", erros);
        ValidarObrigatorio(artigo,   "ItemID/ID (artigo)", erros);
        ValidarObrigatorio(qtdTexto, "Quantity (quantidade)", erros);
        ValidarObrigatorio(unidade,  "atributo unitCode de Quantity (unidade)", erros);

        // --- Quantidade: tem de ser um número e maior que zero ---
        decimal quantidade = 0;
        if (!string.IsNullOrWhiteSpace(qtdTexto))
        {
            // TryParse tenta converter e devolve true/false, SEM lançar
            // exceção (ao contrário de decimal.Parse).
            //
            // CultureInfo.InvariantCulture: os BODs usam sempre "." como
            // separador decimal (ex.: "5000.5"). Sem isto, o .NET usaria as
            // definições regionais do Windows, e em Portugal o separador
            // decimal é a vírgula, o que podia ler os valores mal.
            var ehNumero = decimal.TryParse(
                qtdTexto,
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out quantidade);

            if (!ehNumero)
                erros.Add($"Quantidade inválida: '{qtdTexto}' não é um número");
            else if (quantidade <= 0)
                erros.Add($"Quantidade tem de ser maior que zero (recebido: {quantidade})");
        }

        // Se houve algum erro, a ordem não é válida.
        if (erros.Count > 0)
            return null;

        // Aqui já sabemos que nenhum campo é null, por isso usamos "!".
        return new OrdemProducao(numero!, artigo!, quantidade, unidade!);
    }

    // Se o valor estiver em falta (null) ou vazio, acrescenta um erro à lista.
    private static void ValidarObrigatorio(string? valor, string nomeCampo, List<string> erros)
    {
        if (string.IsNullOrWhiteSpace(valor))
            erros.Add($"Campo obrigatório em falta: {nomeCampo}");
    }
}


// ============================================================================
// 4. MODELO DE DADOS
// ============================================================================
// A ordem de produção tal como o MES a guarda, com os nomes do MES (Numero, Artigo...) e não os do XML (DocumentID, ItemID...).
record OrdemProducao(string Numero, string Artigo, decimal Quantidade, string Unidade);
