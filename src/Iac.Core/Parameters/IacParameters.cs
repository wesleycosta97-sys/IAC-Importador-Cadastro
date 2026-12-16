using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Iac.Core.Model;
using Iac.Core.Rules;

namespace Iac.Core.Parameters
{
    /// <summary>Registro vindo do AX. Código e descrição não são editáveis; o IAC só controla Habilitado (RF01).</summary>
    public class AxRecord
    {
        public string Code { get; set; }
        public string Description { get; set; }
        public bool Enabled { get; set; }
    }

    public class ScrapCategory
    {
        public string Category { get; set; }
        /// <summary>Nulo = categoria sem sucata.</summary>
        public decimal? Percent { get; set; }
    }

    /// <summary>Matriz depósito × operação (RN02).</summary>
    public class WarehouseMatrixEntry
    {
        public string ParentWarehouse { get; set; }
        public string ChildWarehouse { get; set; }
        /// <summary>Nulo quando o nº de operação vem do tipo de material (P04).</summary>
        public int? Operation { get; set; }
        public bool UseRawMaterialOperation { get; set; }
        public bool Finish { get; set; }
        public string DefaultLineType { get; set; }
    }

    public class RawMaterialOperation
    {
        public MaterialType MaterialType { get; set; }
        public int Operation { get; set; }
        public bool NeverScrap { get; set; }
    }

    /// <summary>Colunas do Excel gerado para cada entidade do DMF. Ajustar ao grupo de definição de dados do AX.</summary>
    public class DmfColumns
    {
        public Dictionary<string, string> Items { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, string> BomLines { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>Todas as telas de parametrização do RF01 + parâmetros de leitura e exportação.</summary>
    public class IacParameters
    {
        public List<AxRecord> Warehouses { get; set; } = new List<AxRecord>();
        public List<AxRecord> ItemModels { get; set; } = new List<AxRecord>();
        public List<AxRecord> ItemGroups { get; set; } = new List<AxRecord>();
        /// <summary>Lista fixa do AX (sem Atualizar).</summary>
        public List<AxRecord> LineTypes { get; set; } = new List<AxRecord>();
        public List<AxRecord> ScrapOperations { get; set; } = new List<AxRecord>();
        public List<ScrapCategory> ScrapByCategory { get; set; } = new List<ScrapCategory>();
        public decimal RoundDiameterLimitInches { get; set; } = 3m;
        public decimal ThickPlateLimitMm { get; set; } = 25m;
        public List<WarehouseMatrixEntry> WarehouseMatrix { get; set; } = new List<WarehouseMatrixEntry>();
        public List<RawMaterialOperation> RawMaterialOperations { get; set; } = new List<RawMaterialOperation>();

        public string RawMaterialWarehouse { get; set; } = "P04";
        public string CommercialWarehouse { get; set; } = "A01";
        public string LaborWarehouse { get; set; } = "S01";
        /// <summary>Prefixo do grupo de itens que o IAC pode criar (regra de escopo do RF01).</summary>
        public string AllowedModelPrefix { get; set; } = "03-PROD PROCESSO";
        public string AllowedItemGroup { get; set; } = "03";

        /// <summary>Termos que indicam usinagem (RF05).</summary>
        public List<string> OutsourcingKeywords { get; set; } = new List<string> { "USINAGEM", "USIN", "USI" };

        /// <summary>Padrões de leitura na descrição – a definir com TI (RF12 / RF19).</summary>
        public string DiameterPattern { get; set; } = DescriptionParser.DefaultDiameterPattern;
        public string ThicknessPattern { get; set; } = DescriptionParser.DefaultThicknessPattern;

        public string CodePrefix { get; set; } = "T0";

        public DmfColumns Dmf { get; set; } = new DmfColumns();

        // ---------------- Consultas ----------------
        public bool IsWarehouseEnabled(string code) => Warehouses.Any(w => w.Enabled && w.Code == code);
        public bool IsScrapOperation(int? op) => op.HasValue && ScrapOperations.Any(o => o.Enabled && o.Code == op.Value.ToString());
        public WarehouseMatrixEntry FindMatrix(string parent, string child) =>
            WarehouseMatrix.FirstOrDefault(m => m.ParentWarehouse == parent && m.ChildWarehouse == child);
        public RawMaterialOperation FindRawMaterialOperation(MaterialType t) =>
            RawMaterialOperations.FirstOrDefault(r => r.MaterialType == t);
        public decimal? ScrapPercentFor(string category) =>
            ScrapByCategory.FirstOrDefault(c => string.Equals(c.Category, category, System.StringComparison.OrdinalIgnoreCase))?.Percent;

        /// <summary>Habilitar registros obedecendo a regra de escopo (somente modelos/grupo 03).</summary>
        public bool CanEnableModel(string code) => code != null && code.StartsWith(AllowedModelPrefix);
        public bool CanEnableGroup(string code) => code == AllowedItemGroup;

        /// <summary>Botão Atualizar: registros novos do AX entram como não habilitados; os que sumiram saem.</summary>
        public static int Refresh(List<AxRecord> current, IEnumerable<AxRecord> fromAx)
        {
            var ax = fromAx.ToList();
            int added = 0;
            foreach (var r in ax)
            {
                var existing = current.FirstOrDefault(c => c.Code == r.Code);
                if (existing == null)
                {
                    current.Add(new AxRecord { Code = r.Code, Description = r.Description, Enabled = false });
                    added++;
                }
                else existing.Description = r.Description;
            }
            current.RemoveAll(c => ax.All(a => a.Code != c.Code));
            return added;
        }

        // ---------------- Persistência ----------------
        static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter() }
        };

        public static IacParameters Load(string path) =>
            JsonSerializer.Deserialize<IacParameters>(File.ReadAllText(path, Encoding.UTF8), Json);

        public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Json), Encoding.UTF8);

        public string ToJson() => JsonSerializer.Serialize(this, Json);
        public static IacParameters FromJson(string json) => JsonSerializer.Deserialize<IacParameters>(json, Json);
    }
}
