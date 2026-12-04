using System.Xml.Linq;

var pastaEntrada = "entrada";
var pastaProcessados = "processados";
var pastaErros = "erros";
Directory.CreateDirectory(pastaProcessados);
Directory.CreateDirectory(pastaErros);

foreach (var ficheiro in Directory.GetFiles(pastaEntrada, "*.xml"))
{
    var nome = Path.GetFileName(ficheiro);
    try
    {
        var doc = XDocument.Load(ficheiro);
        var bodId = doc.Descendants("BODID").First().Value;
        var header = doc.Descendants("ProductionOrderHeader").First();

        var ordem = new OrdemProducao(
            Numero: header.Element("DocumentID")!.Element("ID")!.Value,
            Artigo: header.Element("ItemID")!.Element("ID")!.Value,
            Quantidade: decimal.Parse(header.Element("Quantity")!.Value),
            Unidade: header.Element("Quantity")!.Attribute("unitCode")!.Value);

        if (ordem.Quantidade <= 0)
            throw new InvalidOperationException("Quantidade tem de ser maior que zero");

        Console.WriteLine($"[INF] BOD {bodId}: ordem {ordem.Numero}, {ordem.Quantidade} {ordem.Unidade} de {ordem.Artigo}");
        File.Move(ficheiro, Path.Combine(pastaProcessados, nome), overwrite: true);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[ERR] {nome}: {ex.Message}");
        File.Move(ficheiro, Path.Combine(pastaErros, nome), overwrite: true);
    }
}

record OrdemProducao(string Numero, string Artigo, decimal Quantidade, string Unidade);
