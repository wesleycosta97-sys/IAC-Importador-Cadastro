using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Iac.Core.Ax
{
    public class AxItem
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public string Drawing { get; set; }
        public string Position { get; set; }
        public string ItemGroup { get; set; }
        public string PurchaseCategory { get; set; }
        public bool Blocked { get; set; }
        public bool Active { get; set; } = true;
        public bool HasBom { get; set; }
    }

    /// <summary>Consultas ao cadastro de itens do AX usadas pelas regras (RF01, RF11, RF13, RF19, RF20, RN20, RN21).</summary>
    public interface IAxCatalog
    {
        AxItem Find(string code);
        /// <summary>Código já cadastrado para o mesmo desenho e posição (RF13 / RN20).</summary>
        AxItem FindByDrawingPosition(string drawing, string position);
        IEnumerable<AxItem> Search(string text);
        IEnumerable<string> Etcs { get; }
        /// <summary>Maior número já usado com o prefixo informado, para continuar a sequência.</summary>
        long MaxNumber(string prefix);
    }

    /// <summary>
    /// Catálogo lido de uma exportação do AX em CSV (separador ;).
    /// Cabeçalho: Codigo;Nome;Desenho;Posicao;Grupo;Categoria;Bloqueado;Ativo;TemBOM
    /// Enquanto a integração direta não existe, a TI exporta este arquivo do AX.
    /// </summary>
    public class CsvAxCatalog : IAxCatalog
    {
        readonly List<AxItem> _items;
        readonly List<string> _etcs;

        public CsvAxCatalog(IEnumerable<AxItem> items, IEnumerable<string> etcs = null)
        {
            _items = items.ToList();
            _etcs = (etcs ?? Enumerable.Empty<string>()).ToList();
        }

        public static CsvAxCatalog Load(string itemsCsv, string etcCsv = null)
        {
            var items = Csv.Read(itemsCsv).Select(r => new AxItem
            {
                Code = r.Get("Codigo"),
                Name = r.Get("Nome"),
                Drawing = r.Get("Desenho"),
                Position = r.Get("Posicao"),
                ItemGroup = r.Get("Grupo"),
                PurchaseCategory = r.Get("Categoria"),
                Blocked = Csv.Bool(r.Get("Bloqueado")),
                Active = r.Get("Ativo") == null || Csv.Bool(r.Get("Ativo")),
                HasBom = Csv.Bool(r.Get("TemBOM"))
            });
            var etcs = etcCsv != null && File.Exists(etcCsv)
                ? Csv.Read(etcCsv).Select(r => r.Get("ETC")).Where(s => !string.IsNullOrEmpty(s))
                : null;
            return new CsvAxCatalog(items, etcs);
        }

        public IEnumerable<string> Etcs => _etcs;

        public AxItem Find(string code) =>
            string.IsNullOrEmpty(code) ? null : _items.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase));

        public AxItem FindByDrawingPosition(string drawing, string position) =>
            _items.FirstOrDefault(i => i.Drawing == drawing && NormalizePosition(i.Position) == NormalizePosition(position) && i.Active);

        public IEnumerable<AxItem> Search(string text)
        {
            var t = (text ?? "").ToUpperInvariant();
            return _items.Where(i => (i.Code + " " + i.Name).ToUpperInvariant().Contains(t));
        }

        public long MaxNumber(string prefix)
        {
            long max = 0;
            foreach (var i in _items.Where(i => i.Code != null && i.Code.StartsWith(prefix)))
                if (long.TryParse(i.Code.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > max)
                    max = n;
            return max;
        }

        /// <summary>"1" e "001" são a mesma posição.</summary>
        public static string NormalizePosition(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            p = p.Trim();
            return int.TryParse(p, out var n) ? n.ToString("000") : p;
        }
    }

    /// <summary>Leitor CSV simples (separador ;, aspas opcionais, UTF-8 com ou sem BOM).</summary>
    public static class Csv
    {
        public class Row
        {
            readonly Dictionary<string, string> _v;
            public Row(Dictionary<string, string> v) { _v = v; }
            public string Get(string col) => _v.TryGetValue(col, out var s) && s.Length > 0 ? s : null;
        }

        public static List<Row> Read(string path) => Parse(File.ReadAllText(path, Encoding.UTF8));

        public static List<Row> Parse(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0).ToList();
            if (lines.Count == 0) return new List<Row>();
            var head = Split(lines[0].TrimStart('﻿'));
            return lines.Skip(1).Select(l =>
            {
                var cells = Split(l);
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < head.Count; i++) d[head[i].Trim()] = i < cells.Count ? cells[i].Trim() : "";
                return new Row(d);
            }).ToList();
        }

        static List<string> Split(string line)
        {
            var r = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ';') { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            r.Add(sb.ToString());
            return r;
        }

        public static bool Bool(string s) =>
            s != null && (s.Equals("sim", StringComparison.OrdinalIgnoreCase) || s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase) || s.Equals("s", StringComparison.OrdinalIgnoreCase));

        public static decimal? Dec(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim().Replace(" ", "");
            if (s.Contains(",")) s = s.Replace(".", "").Replace(",", ".");
            return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : (decimal?)null;
        }
    }
}
