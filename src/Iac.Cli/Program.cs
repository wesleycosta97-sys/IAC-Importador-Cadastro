using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Iac.Core.Ax;
using Iac.Core.Export;
using Iac.Core.Model;
using Iac.Core.Parameters;
using Iac.Core.Rules;

namespace Iac.Cli
{
    /// <summary>Executa o IAC sem o Inventor: lê a estrutura em CSV, aplica as regras e gera as planilhas DMF.</summary>
    public static class Program
    {
        const string Usage = @"IAC – Importador de Cadastro (linha de comando)

  iac parametros <arquivo.json>
      Cria o arquivo de parametrização com os valores iniciais da especificação.

  iac processar --estrutura <estrutura.csv> --ax <itens_ax.csv> [--etc <etc.csv>]
                [--parametros <arquivo.json>] --deposito <E01> --modelo <03-PROD PROCESSO-...>
                [--bom novo|nova|existente] [--codigo-pai <T0...>] [--triangulacao]
                [--saida <pasta>] [--aceitar-alertas]
      Processa a estrutura, mostra o resultado das validações e, se não houver
      linhas vermelhas, gera as planilhas de itens e BOM para o DMF.";

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                if (args.Length == 0) { Console.WriteLine(Usage); return 1; }
                switch (args[0])
                {
                    case "parametros":
                        if (args.Length < 2) { Console.WriteLine(Usage); return 1; }
                        DefaultParameters.Create().Save(args[1]);
                        Console.WriteLine($"Parametrização criada em {args[1]}");
                        return 0;
                    case "processar":
                        return Processar(ParseOptions(args.Skip(1).ToArray()));
                    default:
                        Console.WriteLine(Usage);
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Erro: " + ex.Message);
                return 2;
            }
        }

        static Dictionary<string, string> ParseOptions(string[] a)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].StartsWith("--")) continue;
                var k = a[i].Substring(2);
                if (i + 1 < a.Length && !a[i + 1].StartsWith("--")) d[k] = a[++i];
                else d[k] = "true";
            }
            return d;
        }

        static string Req(Dictionary<string, string> o, string k) =>
            o.TryGetValue(k, out var v) ? v : throw new ArgumentException($"Informe --{k}");

        static int Processar(Dictionary<string, string> o)
        {
            var p = o.TryGetValue("parametros", out var pf) ? IacParameters.Load(pf) : DefaultParameters.Create();
            var ax = CsvAxCatalog.Load(Req(o, "ax"), o.TryGetValue("etc", out var e) ? e : null);
            var lines = StructureCsv.Load(Req(o, "estrutura"));
            var ctx = new ImportContext
            {
                ListDrawing = lines.FirstOrDefault(l => l.IsRoot)?.Drawing,
                ParentWarehouse = Req(o, "deposito"),
                ItemModel = Req(o, "modelo"),
                ItemGroup = o.TryGetValue("grupo", out var g) ? g : "03",
                Triangulation = o.ContainsKey("triangulacao"),
                BomSituation = (o.TryGetValue("bom", out var b) ? b : "novo") switch
                {
                    "nova" => BomSituation.NewBomVersion,
                    "existente" => BomSituation.ExistingBomVersion,
                    _ => BomSituation.NewItem
                },
                ExistingRootCode = o.TryGetValue("codigo-pai", out var c) ? c : null
            };

            var result = new ImportProcessor(p, ax).Process(lines, ctx);
            Print(result);

            if (!result.Export.Allowed)
            {
                Console.WriteLine();
                Console.WriteLine($"EXPORTAÇÃO BLOQUEADA – {result.Export.Blockers.Count} impeditivo(s):");
                foreach (var x in result.Export.Blockers) Console.WriteLine("  ✖ " + x);
                return 3;
            }
            if (result.Export.PendingWarnings.Count > 0 && !o.ContainsKey("aceitar-alertas"))
            {
                Console.WriteLine();
                Console.WriteLine("Alertas a validar (use --aceitar-alertas para confirmar a validação – RN11):");
                foreach (var x in result.Export.PendingWarnings) Console.WriteLine("  ⚠ " + x);
                return 4;
            }
            var files = new DmfExporter(p).Export(result, ctx, o.TryGetValue("saida", out var s) ? s : "saida", true);
            Console.WriteLine();
            Console.WriteLine($"✔ Planilhas DMF geradas: {files.NewItems} item(ns) novo(s), {files.BomLines} linha(s) de BOM");
            Console.WriteLine("  " + files.ItemsFile);
            Console.WriteLine("  " + files.BomFile);
            return 0;
        }

        static void Print(ImportResult r)
        {
            Console.WriteLine($"{"Item",-8} {"EMB",-4} {"Código",-10} {"Descrição",-46} {"Desenho",-9} {"Pos",-4} {"Dep",-4} {"Op",4} {"Concl",-6} {"Tipo linha",-10} {"Qtd AX",10} {"Suc%",5} Status");
            Console.WriteLine(new string('-', 150));
            foreach (var l in r.Lines)
            {
                var st = l.OutOfScope ? "FORA" : l.RowColor == Severity.Red ? "VERMELHO" : l.RowColor == Severity.Yellow ? "AMARELO" : "OK";
                var ind = new string(' ', l.Level * 2);
                Console.WriteLine($"{Cut(ind + (l.IsRoot ? "Pai" : l.Id), 8),-8} {Emb(l.EffectiveEmb),-4} {l.Code,-10} {Cut(l.Description, 46),-46} {l.Drawing,-9} {l.Position,-4} {l.Warehouse,-4} {l.Operation,4} {(l.Finish ? "Sim" : ""),-6} {l.LineType,-10} {l.AxQuantity,10:0.###} {l.ScrapPercent,5:0.#} {st}");
                foreach (var i in l.Issues)
                    Console.WriteLine($"         {(i.Severity == Severity.Red ? "✖" : i.Severity == Severity.Yellow ? "⚠" : "ℹ")} {i.Message} ({i.Rule})");
            }
            Console.WriteLine(new string('-', 150));
            Console.WriteLine($"{r.InScope.Count()} linhas · {r.RedCount} vermelho · {r.YellowCount} amarelo");
        }

        static string Emb(EmbMark e) => e switch { EmbMark.Hash => "#", EmbMark.Dash => "-", EmbMark.None => "", _ => e.ToString() };
        static string Cut(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + "…";
    }
}
