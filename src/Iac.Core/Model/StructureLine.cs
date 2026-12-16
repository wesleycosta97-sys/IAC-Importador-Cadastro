using System.Collections.Generic;
using System.Linq;

namespace Iac.Core.Model
{
    /// <summary>Marcação do campo EMB na legenda do desenho (glossário / RN01).</summary>
    public enum EmbMark
    {
        None,
        /// <summary>(G) Grupo montado / item de embarque.</summary>
        G,
        /// <summary>(PI) Peça individual / item de embarque.</summary>
        PI,
        /// <summary>(#) Marcação de embarque está no desenho filho.</summary>
        Hash,
        /// <summary>( - ) Marcação de embarque está no nível acima.</summary>
        Dash,
        /// <summary>(IC) Item de campo / item comercial.</summary>
        IC
    }

    public enum MaterialType
    {
        Unknown,
        Assembly,
        Part,
        Plate,
        Bar,
        Profile,
        Tube,
        Plastic,
        CustomMade,
        Commercial,
        Linked,
        Labor,
        /// <summary>Nível incluído manualmente (RF03).</summary>
        Level
    }

    /// <summary>Uma linha da estrutura lida do desenho e enriquecida pelas regras do IAC.</summary>
    public class StructureLine
    {
        // ---------- Dados lidos do desenho ----------
        public string Id { get; set; }
        public string ParentId { get; set; }
        public int Level { get; set; }
        public EmbMark Emb { get; set; }
        public string Drawing { get; set; }
        public string Position { get; set; }
        public string OriginalDescription { get; set; }
        /// <summary>Código do AX informado na legenda (matéria-prima, item comercial ou código vinculado).</summary>
        public string AxCode { get; set; }
        public MaterialType Type { get; set; }
        public string PurchaseCategory { get; set; }
        public string Unit { get; set; }
        public decimal? Width { get; set; }
        public decimal? Length { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>Folha de origem (RF06 / RN12), apenas informativo.</summary>
        public string SourceSheet { get; set; }
        /// <summary>False quando a peça tem detalhamento único (desenho próprio) – RF07 / RN03.</summary>
        public bool DetailedInAssembly { get; set; } = true;

        // ---------- Decisões do usuário ----------
        public bool InScope { get; set; } = true;
        public string Etc { get; set; }
        /// <summary>Para (-): o usuário decide se cria código 03 (RN01).</summary>
        public bool CreateCode03 { get; set; }
        /// <summary>Ignora código existente no AX e gera novo (RF13).</summary>
        public bool ForceNewCode { get; set; }
        public bool WarningsValidated { get; set; }
        public string WarehouseOverride { get; set; }
        public string LineTypeOverride { get; set; }
        /// <summary>Linha incluída manualmente (RF03 / RF04).</summary>
        public bool AddedManually { get; set; }
        /// <summary>Chapa &gt; 25 mm resolvida pelo usuário (RF19).</summary>
        public bool ThickPlateResolved { get; set; }
        /// <summary>Desenho/posição editados à mão (RF08): as regras automáticas de posição não sobrescrevem.</summary>
        public bool ManualDrawingPosition { get; set; }
        /// <summary>Código 03 gerado numa execução anterior (mantém o mesmo número ao reprocessar).</summary>
        public string GeneratedCode { get; set; }

        // ---------- Resultado das regras ----------
        public bool NeedsCode03 { get; internal set; }
        public string Code { get; internal set; }
        public bool CodeReused { get; internal set; }
        public string Description { get; internal set; }
        public string Warehouse { get; internal set; }
        public int? Operation { get; internal set; }
        public bool Finish { get; internal set; }
        public string LineType { get; internal set; }
        public decimal? ScrapPercent { get; internal set; }
        public string ScrapNote { get; internal set; }
        public bool OutOfScope { get; internal set; }
        public List<Issue> Issues { get; } = new List<Issue>();

        /// <summary>Com ETC preenchida a linha passa a ser tratada como IC (RF14).</summary>
        public EmbMark EffectiveEmb => string.IsNullOrEmpty(Etc) ? Emb : EmbMark.IC;

        public bool IsRoot => string.IsNullOrEmpty(ParentId);
        public bool HasErrors => Issues.Any(i => i.Severity == Severity.Red);
        public bool HasWarnings => Issues.Any(i => i.Severity == Severity.Yellow);

        /// <summary>Cor da linha na grade (RN10 / RN11).</summary>
        public Severity RowColor =>
            HasErrors ? Severity.Red : (HasWarnings && !WarningsValidated ? Severity.Yellow : Severity.Info);

        /// <summary>Quantidade no AX: m² = largura × comprimento; mm/m = comprimento × qtd.</summary>
        public decimal AxQuantity
        {
            get
            {
                switch (Unit)
                {
                    case "m²":
                    case "m2":
                        return (Width ?? 0) * (Length ?? 0) / 1_000_000m * Quantity;
                    case "mm":
                    case "m":
                        return (Length ?? 0) * Quantity;
                    default:
                        return Quantity;
                }
            }
        }

        /// <summary>Cópia dos dados lidos e das decisões do usuário (sem os resultados das regras).</summary>
        public StructureLine Clone() => new StructureLine
        {
            Id = Id, ParentId = ParentId, Level = Level, Emb = Emb, Drawing = Drawing, Position = Position,
            OriginalDescription = OriginalDescription, AxCode = AxCode, Type = Type, PurchaseCategory = PurchaseCategory,
            Unit = Unit, Width = Width, Length = Length, Quantity = Quantity, SourceSheet = SourceSheet,
            DetailedInAssembly = DetailedInAssembly, InScope = InScope, Etc = Etc, CreateCode03 = CreateCode03,
            ForceNewCode = ForceNewCode, WarningsValidated = WarningsValidated, WarehouseOverride = WarehouseOverride,
            LineTypeOverride = LineTypeOverride, AddedManually = AddedManually, ThickPlateResolved = ThickPlateResolved,
            ManualDrawingPosition = ManualDrawingPosition, GeneratedCode = GeneratedCode
        };

        public override string ToString() => $"{Id} {Code} {OriginalDescription}";
    }
}
