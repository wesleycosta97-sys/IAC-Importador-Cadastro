using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Iac.Core.Model;
using Iac.Core.Reading;
using Inventor;
using IOPath = System.IO.Path;

namespace Iac.Inventor
{
    public class DrawingReadResult
    {
        public string DrawingNumber { get; set; }
        public string Description { get; set; }
        public int SheetCount { get; set; }
        public List<StructureLine> Lines { get; set; }
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Lê as listas de peças (PartsList) de TODAS as folhas do desenho (RF06 / RN12 / RN18),
    /// identifica detalhamento único (RF07) e abre os desenhos filhos dos itens (#).
    /// </summary>
    public class InventorDrawingReader
    {
        const int MaxDepth = 8;
        readonly global::Inventor.Application _app;
        readonly ColumnMapping _map;

        public InventorDrawingReader(global::Inventor.Application app, ColumnMapping map)
        {
            _app = app;
            _map = map;
        }

        public DrawingReadResult Read(DrawingDocument dwg) => Read(dwg, 0);

        DrawingReadResult Read(DrawingDocument dwg, int depth)
        {
            var result = new DrawingReadResult
            {
                DrawingNumber = DrawingNumber(dwg),
                Description = Property(dwg, "Design Tracking Properties", "Description") ?? IOPath.GetFileNameWithoutExtension(dwg.FullFileName),
                SheetCount = dwg.Sheets.Count
            };

            var viewDocs = DocumentsInViews(dwg);
            var rows = new List<RawPartsRow>();
            foreach (Sheet sheet in dwg.Sheets)
            {
                foreach (PartsList pl in sheet.PartsLists)
                {
                    var titles = new List<string>();
                    for (int c = 1; c <= pl.PartsListColumns.Count; c++) titles.Add(pl.PartsListColumns[c].Title);

                    foreach (PartsListRow row in pl.PartsListRows)
                    {
                        if (!row.Visible) continue;
                        var raw = new RawPartsRow { Sheet = sheet.Name };
                        for (int c = 1; c <= titles.Count; c++) raw.Cells[titles[c - 1]] = row[c].Value;

                        var refDoc = ReferencedDocument(row);
                        if (refDoc != null)
                        {
                            raw.ReferencedFile = refDoc.FullFileName;
                            raw.DetailedInThisDrawing = viewDocs.Contains(refDoc.FullFileName);
                            var own = FindOwnDrawing(refDoc.FullFileName);
                            if (own != null) raw.OwnDrawingNumber = IOPath.GetFileNameWithoutExtension(own);
                        }
                        rows.Add(raw);
                    }
                }
            }
            if (rows.Count == 0) result.Warnings.Add("Nenhuma lista de peças encontrada nas folhas do desenho.");

            result.Lines = PartsListConverter.Convert(result.DrawingNumber, result.Description, rows, _map,
                r => depth < MaxDepth ? ReadChild(r, depth, result.Warnings) : null, result.Warnings);
            return result;
        }

        /// <summary>(#): abre o desenho do componente (mesmo nome, .idw/.dwg) e lê sua estrutura.</summary>
        List<StructureLine> ReadChild(RawPartsRow r, int depth, List<string> warnings)
        {
            var path = r.ReferencedFile == null ? null : FindOwnDrawing(r.ReferencedFile);
            if (path == null) return null;
            Document doc = null;
            bool openedHere = false;
            try
            {
                foreach (Document d in _app.Documents)
                    if (string.Equals(d.FullFileName, path, StringComparison.OrdinalIgnoreCase)) doc = d;
                if (doc == null) { doc = _app.Documents.Open(path, false); openedHere = true; }
                if (!(doc is DrawingDocument child)) return null;
                var res = Read(child, depth + 1);
                warnings.AddRange(res.Warnings.Select(w => $"[{res.DrawingNumber}] {w}"));
                return res.Lines;
            }
            catch (Exception ex)
            {
                warnings.Add($"Não foi possível ler o desenho filho {path}: {ex.Message}");
                return null;
            }
            finally
            {
                if (openedHere && doc != null) doc.Close(true);
            }
        }

        static Document ReferencedDocument(PartsListRow row)
        {
            try
            {
                foreach (DrawingBOMRow dr in row.ReferencedRows)
                {
                    var defs = dr.BOMRow.ComponentDefinitions;
                    if (defs.Count > 0) return (Document)defs[1].Document;
                }
            }
            catch { /* linhas virtuais / personalizadas não têm referência */ }
            return null;
        }

        static HashSet<string> DocumentsInViews(DrawingDocument dwg)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Sheet s in dwg.Sheets)
                foreach (DrawingView v in s.DrawingViews)
                {
                    try
                    {
                        if (v.ReferencedDocumentDescriptor?.ReferencedDocument is Document d) set.Add(d.FullFileName);
                    }
                    catch { }
                }
            return set;
        }

        /// <summary>Desenho próprio: arquivo .idw ou .dwg com o mesmo nome do componente, na mesma pasta.</summary>
        static string FindOwnDrawing(string componentFile)
        {
            var dir = IOPath.GetDirectoryName(componentFile);
            var name = IOPath.GetFileNameWithoutExtension(componentFile);
            foreach (var ext in new[] { ".idw", ".dwg" })
            {
                var p = IOPath.Combine(dir ?? "", name + ext);
                if (System.IO.File.Exists(p)) return p;
            }
            return null;
        }

        string DrawingNumber(DrawingDocument dwg)
        {
            var settings = IacSettings.LoadOrCreate();
            if (settings.DrawingNumberSource == "PartNumber")
            {
                var pn = Property(dwg, "Design Tracking Properties", "Part Number");
                if (!string.IsNullOrWhiteSpace(pn)) return pn.Trim();
            }
            return IOPath.GetFileNameWithoutExtension(dwg.FullFileName);
        }

        static string Property(Document doc, string set, string name)
        {
            try { return doc.PropertySets[set][name].Value?.ToString(); }
            catch { return null; }
        }
    }
}
