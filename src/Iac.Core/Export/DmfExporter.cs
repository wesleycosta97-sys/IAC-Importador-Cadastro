using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using Iac.Core.Model;
using Iac.Core.Parameters;
using Iac.Core.Rules;

namespace Iac.Core.Export
{
    public class DmfFiles
    {
        public string ItemsFile { get; set; }
        public string BomFile { get; set; }
        public int NewItems { get; set; }
        public int BomLines { get; set; }
    }

    /// <summary>
    /// Gera as planilhas importadas no AX pelo DMF: itens novos (grupo 03) e linhas de BOM.
    /// Os cabeçalhos vêm de IacParameters.Dmf e devem bater com o grupo de definição de dados no AX.
    /// </summary>
    public class DmfExporter
    {
        public static readonly Dictionary<string, string> DefaultItemColumns = new Dictionary<string, string>
        {
            ["ItemId"] = "ItemId",
            ["Name"] = "Name",
            ["SearchName"] = "NameAlias",
            ["ItemModel"] = "ModelGroupId",
            ["ItemGroup"] = "ItemGroupId",
            ["Warehouse"] = "InventLocationId",
            ["Drawing"] = "Drawing",
            ["Position"] = "Position",
            ["Triangulation"] = "Triangulation"
        };

        public static readonly Dictionary<string, string> DefaultBomColumns = new Dictionary<string, string>
        {
            ["BomItemId"] = "BOMItemId",
            ["LineNum"] = "LineNum",
            ["ItemId"] = "ItemId",
            ["Drawing"] = "Drawing",
            ["Position"] = "Position",
            ["Warehouse"] = "InventLocationId",
            ["Operation"] = "OprNum",
            ["Finish"] = "EndSchedConsump",
            ["LineType"] = "BOMType",
            ["Unit"] = "UnitId",
            ["Quantity"] = "BOMQty",
            ["Width"] = "Width",
            ["Length"] = "Depth",
            ["ScrapVar"] = "ScrapVar",
            ["Etc"] = "ETC"
        };

        readonly IacParameters _p;
        public DmfExporter(IacParameters p) { _p = p; }

        public DmfFiles Export(ImportResult result, ImportContext ctx, string folder, bool warningsAccepted)
        {
            if (!result.Export.Allowed)
                throw new InvalidOperationException("Exportação bloqueada:\n" + string.Join("\n", result.Export.Blockers));
            if (result.Export.PendingWarnings.Count > 0 && !warningsAccepted)
                throw new InvalidOperationException("Há alertas amarelos não validados pelo usuário (RN11).");

            Directory.CreateDirectory(folder);
            var lines = result.InScope.ToList();
            var byId = lines.ToDictionary(l => l.Id);
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture);
            var name = string.IsNullOrEmpty(ctx.ListDrawing) ? "estrutura" : ctx.ListDrawing;

            // Itens novos: códigos 03 gerados (não reaproveitados)
            var items = lines.Where(l => l.NeedsCode03 && !l.CodeReused).Select(l => new Dictionary<string, object>
            {
                ["ItemId"] = l.Code,
                ["Name"] = l.Description,
                ["SearchName"] = Truncate(l.Description, 20),
                ["ItemModel"] = ctx.ItemModel,
                ["ItemGroup"] = ctx.ItemGroup,
                ["Warehouse"] = l.Warehouse,
                ["Drawing"] = l.Drawing,
                ["Position"] = l.Position,
                ["Triangulation"] = ctx.Triangulation ? "Sim" : "Não"
            }).ToList();

            // Linhas de BOM: cada pai com código 03 recebe seus filhos
            var bom = new List<Dictionary<string, object>>();
            foreach (var g in lines.Where(l => !l.IsRoot).GroupBy(l => l.ParentId))
            {
                var parent = byId[g.Key];
                int n = 0;
                foreach (var l in g)
                {
                    n++;
                    bom.Add(new Dictionary<string, object>
                    {
                        ["BomItemId"] = parent.Code,
                        ["LineNum"] = n,
                        ["ItemId"] = l.Code,
                        ["Drawing"] = l.Drawing,
                        ["Position"] = l.Position,
                        ["Warehouse"] = l.Warehouse,
                        ["Operation"] = l.Operation,
                        ["Finish"] = l.Finish ? "Concluir" : "",
                        ["LineType"] = l.LineType,
                        ["Unit"] = l.Unit,
                        ["Quantity"] = l.AxQuantity,
                        ["Width"] = l.Width,
                        ["Length"] = l.Length,
                        ["ScrapVar"] = l.ScrapPercent,
                        ["Etc"] = l.Etc
                    });
                }
            }

            var files = new DmfFiles
            {
                ItemsFile = Path.Combine(folder, $"IAC_Itens_{name}_{stamp}.xlsx"),
                BomFile = Path.Combine(folder, $"IAC_BOM_{name}_{stamp}.xlsx"),
                NewItems = items.Count,
                BomLines = bom.Count
            };
            Write(files.ItemsFile, "Itens", Merge(DefaultItemColumns, _p.Dmf?.Items), items);
            Write(files.BomFile, "BOM", Merge(DefaultBomColumns, _p.Dmf?.BomLines), bom);
            return files;
        }

        static Dictionary<string, string> Merge(Dictionary<string, string> defaults, Dictionary<string, string> custom)
        {
            var d = new Dictionary<string, string>(defaults);
            if (custom != null) foreach (var kv in custom) d[kv.Key] = kv.Value;
            return d;
        }

        static void Write(string path, string sheet, Dictionary<string, string> columns, List<Dictionary<string, object>> rows)
        {
            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add(sheet);
                var keys = columns.Keys.ToList();
                for (int c = 0; c < keys.Count; c++)
                {
                    ws.Cell(1, c + 1).Value = columns[keys[c]];
                    ws.Cell(1, c + 1).Style.Font.Bold = true;
                }
                for (int r = 0; r < rows.Count; r++)
                    for (int c = 0; c < keys.Count; c++)
                    {
                        rows[r].TryGetValue(keys[c], out var v);
                        var cell = ws.Cell(r + 2, c + 1);
                        switch (v)
                        {
                            case null: break;
                            case decimal dec: cell.Value = dec; break;
                            case int i: cell.Value = i; break;
                            default: cell.Value = v.ToString(); break;
                        }
                    }
                ws.Columns().AdjustToContents();
                wb.SaveAs(path);
            }
        }

        static string Truncate(string s, int n) => s == null || s.Length <= n ? s : s.Substring(0, n);
    }
}
