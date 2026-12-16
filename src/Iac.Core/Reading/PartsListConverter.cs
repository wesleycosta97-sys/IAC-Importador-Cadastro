using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Iac.Core.Ax;
using Iac.Core.Model;

namespace Iac.Core.Reading
{
    /// <summary>Títulos aceitos para cada coluna da lista de peças do desenho (comparação sem acento/caixa).</summary>
    public class ColumnMapping
    {
        public List<string> Item { get; set; } = new List<string> { "ITEM", "POS", "POSIÇÃO" };
        public List<string> Quantity { get; set; } = new List<string> { "QTD", "QTDE", "QUANT", "QUANTIDADE" };
        public List<string> Description { get; set; } = new List<string> { "DENOMINAÇÃO", "DESCRIÇÃO", "DESCRICAO" };
        public List<string> Emb { get; set; } = new List<string> { "EMB", "EMBARQUE" };
        public List<string> Code { get; set; } = new List<string> { "CÓDIGO", "CODIGO", "CÓD. AX", "CODIGO AX" };
        public List<string> Unit { get; set; } = new List<string> { "UN", "UNID", "UNIDADE" };
        public List<string> Width { get; set; } = new List<string> { "LARGURA", "LARG" };
        public List<string> Length { get; set; } = new List<string> { "COMPRIMENTO", "COMP" };
        public List<string> Category { get; set; } = new List<string> { "CATEGORIA" };
        public List<string> Etc { get; set; } = new List<string> { "ETC" };
    }

    /// <summary>Linha crua de uma lista de peças (PartsList) de uma folha do desenho.</summary>
    public class RawPartsRow
    {
        public string Sheet { get; set; }
        public Dictionary<string, string> Cells { get; set; } = new Dictionary<string, string>();
        /// <summary>Arquivo do componente referenciado (ipt/iam), se houver.</summary>
        public string ReferencedFile { get; set; }
        /// <summary>O componente aparece em alguma vista deste desenho (detalhado no conjunto).</summary>
        public bool DetailedInThisDrawing { get; set; } = true;
        /// <summary>Número do desenho próprio do componente, quando ele tem detalhamento único.</summary>
        public string OwnDrawingNumber { get; set; }
    }

    /// <summary>
    /// Converte as listas de peças de todas as folhas em uma única estrutura lógica
    /// (RF06, RN12, RN18), com hierarquia pelo número do item (1 → 1.1 → 1.1.1).
    /// </summary>
    public static class PartsListConverter
    {
        public const string RootId = "r";

        /// <param name="childLoader">Para itens (#): lê o desenho filho e devolve sua estrutura (com raiz), ou null.</param>
        public static List<StructureLine> Convert(string drawingNumber, string rootDescription, IEnumerable<RawPartsRow> rows,
            ColumnMapping map, Func<RawPartsRow, List<StructureLine>> childLoader = null, List<string> warnings = null)
        {
            warnings = warnings ?? new List<string>();
            var root = new StructureLine
            {
                Id = RootId, Emb = EmbMark.G, Drawing = drawingNumber, Position = "000",
                OriginalDescription = rootDescription, Unit = "UN", Quantity = 1, Type = MaterialType.Assembly
            };
            var result = new List<StructureLine> { root };
            var seen = new HashSet<string>();

            foreach (var r in rows)
            {
                var item = Get(r, map.Item);
                if (string.IsNullOrWhiteSpace(item)) continue;
                item = item.Trim();
                if (!seen.Add(item))
                {
                    // Mesma posição em mais de uma folha: consolida (RN18)
                    continue;
                }
                var parentItem = item.Contains(".") ? item.Substring(0, item.LastIndexOf('.')) : null;
                var width = Csv.Dec(Get(r, map.Width));
                var length = Csv.Dec(Get(r, map.Length));
                var line = new StructureLine
                {
                    Id = item,
                    ParentId = parentItem ?? RootId,
                    Emb = StructureCsv.ParseEmb(Get(r, map.Emb)),
                    Drawing = drawingNumber,
                    Position = FormatPosition(item),
                    OriginalDescription = Get(r, map.Description),
                    AxCode = Get(r, map.Code),
                    PurchaseCategory = Get(r, map.Category),
                    Width = width,
                    Length = length,
                    Quantity = ParseQuantity(Get(r, map.Quantity)),
                    Unit = NormalizeUnit(Get(r, map.Unit), width, length),
                    Etc = Get(r, map.Etc),
                    SourceSheet = r.Sheet
                };
                // RF07 / RN03 – detalhamento único: desenho próprio e posição 001
                if (!r.DetailedInThisDrawing && !string.IsNullOrEmpty(r.OwnDrawingNumber))
                {
                    line.Drawing = r.OwnDrawingNumber;
                    line.DetailedInAssembly = false;
                }
                result.Add(line);

                // (#) a marcação de embarque está no desenho filho: lê o filho e pendura aqui
                if (line.Emb == EmbMark.Hash && childLoader != null)
                {
                    var child = childLoader(r);
                    if (child == null) { warnings.Add($"Item {item}: desenho filho não encontrado para (#)."); continue; }
                    foreach (var c in child.Where(c => !c.IsRoot))
                    {
                        c.Id = item + "/" + c.Id;
                        c.ParentId = c.ParentId == RootId ? item : item + "/" + c.ParentId;
                        result.Add(c);
                    }
                }
            }

            // pais inexistentes (ex.: 2.1 sem 2): pendura na raiz e avisa
            var ids = new HashSet<string>(result.Select(l => l.Id));
            foreach (var l in result.Where(l => !l.IsRoot && !ids.Contains(l.ParentId)))
            {
                warnings.Add($"Item {l.Id}: item pai {l.ParentId} não encontrado na lista – quebra de hierarquia (RF09).");
                l.ParentId = RootId;
            }
            StructureCsv.SetLevels(result);
            return result;
        }

        static string Get(RawPartsRow r, List<string> titles)
        {
            foreach (var t in titles)
            {
                var key = r.Cells.Keys.FirstOrDefault(k => Normalize(k) == Normalize(t));
                if (key != null && !string.IsNullOrWhiteSpace(r.Cells[key])) return r.Cells[key].Trim();
            }
            return null;
        }

        public static string Normalize(string s)
        {
            if (s == null) return "";
            var d = s.Trim().ToUpperInvariant().Normalize(System.Text.NormalizationForm.FormD);
            return new string(d.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        }

        /// <summary>"1" → "001"; subposições ficam como estão ("1.1").</summary>
        public static string FormatPosition(string item) =>
            int.TryParse(item, out var n) ? n.ToString("000") : item;

        static decimal ParseQuantity(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            var m = Regex.Match(s, @"\d+(?:[.,]\d+)?");
            return m.Success ? Csv.Dec(m.Value) ?? 0 : 0;
        }

        static string NormalizeUnit(string unit, decimal? width, decimal? length)
        {
            var u = (unit ?? "").Trim().ToLowerInvariant().Replace("2", "²");
            if (u == "m²" || u == "mm" || u == "m" || u == "un" || u == "h" || u == "kg") return u == "un" ? "UN" : u;
            if (width > 0 && length > 0) return "m²";
            if (length > 0) return "mm";
            return "UN";
        }
    }
}
