using System;
using System.Collections.Generic;
using System.Linq;
using Iac.Core.Ax;

namespace Iac.Core.Model
{
    /// <summary>
    /// Estrutura em CSV (separador ;), útil para testes e para importar sem o Inventor.
    /// Cabeçalho: Id;Pai;EMB;Desenho;Posicao;Descricao;CodigoAX;Tipo;Categoria;Unidade;Largura;Comprimento;Quantidade;ETC;DetalhamentoUnico;Folha
    /// </summary>
    public static class StructureCsv
    {
        public static List<StructureLine> Load(string path) => Parse(System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8));

        public static List<StructureLine> Parse(string text)
        {
            var rows = Csv.Parse(text);
            var lines = rows.Select(r => new StructureLine
            {
                Id = r.Get("Id"),
                ParentId = r.Get("Pai"),
                Emb = ParseEmb(r.Get("EMB")),
                Drawing = r.Get("Desenho"),
                Position = r.Get("Posicao"),
                OriginalDescription = r.Get("Descricao"),
                AxCode = r.Get("CodigoAX"),
                Type = ParseType(r.Get("Tipo")),
                PurchaseCategory = r.Get("Categoria"),
                Unit = r.Get("Unidade") ?? "UN",
                Width = Csv.Dec(r.Get("Largura")),
                Length = Csv.Dec(r.Get("Comprimento")),
                Quantity = Csv.Dec(r.Get("Quantidade")) ?? 0,
                Etc = r.Get("ETC"),
                DetailedInAssembly = !Csv.Bool(r.Get("DetalhamentoUnico")),
                SourceSheet = r.Get("Folha")
            }).ToList();
            SetLevels(lines);
            return lines;
        }

        public static void SetLevels(List<StructureLine> lines)
        {
            var byId = lines.ToDictionary(l => l.Id);
            foreach (var l in lines)
            {
                int n = 0;
                for (var p = l.ParentId; p != null && byId.ContainsKey(p); p = byId[p].ParentId) n++;
                l.Level = n;
            }
        }

        public static EmbMark ParseEmb(string s)
        {
            switch ((s ?? "").Trim().Trim('(', ')').Trim().ToUpperInvariant())
            {
                case "G": return EmbMark.G;
                case "PI": return EmbMark.PI;
                case "#": return EmbMark.Hash;
                case "-": return EmbMark.Dash;
                case "IC": return EmbMark.IC;
                default: return EmbMark.None;
            }
        }

        public static MaterialType ParseType(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return MaterialType.Unknown;
            switch (s.Trim().ToLowerInvariant())
            {
                case "chapa": return MaterialType.Plate;
                case "barra": return MaterialType.Bar;
                case "perfil": case "cantoneira": return MaterialType.Profile;
                case "tubo": return MaterialType.Tube;
                case "plastico": case "plástico": return MaterialType.Plastic;
                case "sobmedida": case "sob medida": return MaterialType.CustomMade;
                case "comercial": return MaterialType.Commercial;
                case "conjunto": return MaterialType.Assembly;
                case "peca": case "peça": return MaterialType.Part;
                case "vinculado": return MaterialType.Linked;
                case "maoobra": case "mão de obra": return MaterialType.Labor;
                default: return Enum.TryParse<MaterialType>(s, true, out var t) ? t : MaterialType.Unknown;
            }
        }
    }
}
