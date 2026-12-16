using System.Globalization;
using System.Text.RegularExpressions;
using Iac.Core.Model;

namespace Iac.Core.Rules
{
    /// <summary>
    /// Leitura de diâmetro (RF12 / RN06) e espessura (RF19) na descrição do item.
    /// O padrão definitivo deve ser combinado com a TI; os regex ficam na parametrização.
    /// </summary>
    public static class DescriptionParser
    {
        /// <summary>Ex.: Ø4", Ø 1.1/2", Ø1 1/2", Ø3/4", Ø2,5 POL.</summary>
        public const string DefaultDiameterPattern =
            @"[ØΦ]\s*(?<v>\d+(?:[.,\s-]\d+/\d+|[.,]\d+)?|\d+/\d+)\s*(?:""|''|POL)";

        /// <summary>Ex.: #31,75MM, # 6.35 MM, ESP. 25MM.</summary>
        public const string DefaultThicknessPattern =
            @"(?:#|ESP\.?)\s*(?<v>\d+(?:[.,]\d+)?)\s*MM";

        public static decimal? DiameterInches(string description, string pattern = null)
        {
            var m = Regex.Match(description ?? "", pattern ?? DefaultDiameterPattern, RegexOptions.IgnoreCase);
            return m.Success ? ParseInches(m.Groups["v"].Value) : null;
        }

        public static decimal? ThicknessMm(string description, string pattern = null)
        {
            var m = Regex.Match(description ?? "", pattern ?? DefaultThicknessPattern, RegexOptions.IgnoreCase);
            return m.Success ? ParseDecimal(m.Groups["v"].Value) : null;
        }

        /// <summary>"4" → 4; "1.1/2" ou "1 1/2" → 1,5; "3/4" → 0,75; "2,5" → 2,5.</summary>
        public static decimal? ParseInches(string s)
        {
            s = (s ?? "").Trim();
            var mixed = Regex.Match(s, @"^(?<i>\d+)[.,\s-](?<n>\d+)/(?<d>\d+)$");
            if (mixed.Success)
                return int.Parse(mixed.Groups["i"].Value) + Fraction(mixed.Groups["n"].Value, mixed.Groups["d"].Value);
            var frac = Regex.Match(s, @"^(?<n>\d+)/(?<d>\d+)$");
            if (frac.Success) return Fraction(frac.Groups["n"].Value, frac.Groups["d"].Value);
            return ParseDecimal(s);
        }

        static decimal? Fraction(string n, string d)
        {
            var den = int.Parse(d);
            return den == 0 ? (decimal?)null : (decimal)int.Parse(n) / den;
        }

        static decimal? ParseDecimal(string s) =>
            decimal.TryParse(s.Replace(",", "."), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : (decimal?)null;
    }

    /// <summary>Classifica o tipo de material pela descrição quando o desenho não informa.</summary>
    public static class MaterialClassifier
    {
        public static MaterialType Classify(string description)
        {
            var d = (description ?? "").Trim().ToUpperInvariant();
            if (d.StartsWith("CHAPA")) return MaterialType.Plate;
            if (d.StartsWith("BARRA")) return MaterialType.Bar;
            if (d.StartsWith("TUBO")) return MaterialType.Tube;
            if (Regex.IsMatch(d, @"^(CANTONEIRA|PERFIL|VIGA|TRILHO|U\s|W\s|I\s|CHATA)")) return MaterialType.Profile;
            if (Regex.IsMatch(d, @"(NYLON|UHMW|POLIET|POLIAC|PLÁSTIC|PLASTIC|TECNIL)")) return MaterialType.Plastic;
            return MaterialType.Unknown;
        }

        public static bool IsRawMaterial(MaterialType t) =>
            t == MaterialType.Plate || t == MaterialType.Bar || t == MaterialType.Profile || t == MaterialType.Tube ||
            t == MaterialType.Plastic || t == MaterialType.CustomMade;

        public static bool IsBarTubeProfile(MaterialType t) =>
            t == MaterialType.Bar || t == MaterialType.Profile || t == MaterialType.Tube;
    }
}
