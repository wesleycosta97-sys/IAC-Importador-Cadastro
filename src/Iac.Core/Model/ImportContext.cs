namespace Iac.Core.Model
{
    /// <summary>Situação da BOM no AX (RN21).</summary>
    public enum BomSituation
    {
        NewItem,
        NewBomVersion,
        /// <summary>Versão existente: somente leitura, não exporta.</summary>
        ExistingBomVersion
    }

    /// <summary>Seleções do usuário no início da importação (RF01, RF16, RN21).</summary>
    public class ImportContext
    {
        public string ListDrawing { get; set; }
        /// <summary>Depósito do item pai (código 03 de nível superior).</summary>
        public string ParentWarehouse { get; set; }
        public string ItemModel { get; set; }
        public string ItemGroup { get; set; } = "03";
        public BomSituation BomSituation { get; set; } = BomSituation.NewItem;
        /// <summary>Código do item pai quando ele já existe no AX (nova versão de BOM).</summary>
        public string ExistingRootCode { get; set; }
        public bool Triangulation { get; set; }

        /// <summary>RN21: RF03, RF04, RF08, RF11, RF15 e RF20 só em item novo ou nova versão.</summary>
        public bool IsEditable => BomSituation != BomSituation.ExistingBomVersion;
    }
}
