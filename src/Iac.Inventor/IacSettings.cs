using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Iac.Core.Parameters;
using Iac.Core.Reading;

namespace Iac.Inventor
{
    /// <summary>
    /// Configuração local do add-in (%APPDATA%\IAC\iac-settings.json).
    /// Os caminhos podem apontar para uma pasta de rede compartilhada pelo PCP.
    /// </summary>
    public class IacSettings
    {
        /// <summary>Parametrização do RF01 (JSON). Compartilhar em rede para todos usarem a mesma.</summary>
        public string ParametersPath { get; set; }
        /// <summary>Exportação de itens do AX (CSV ;) – ver README.</summary>
        public string AxItemsCsv { get; set; }
        /// <summary>Exportação de ETCs do AX (TMSA/Gerenciamento de estoque e de depósito/Comum/ETC).</summary>
        public string AxEtcCsv { get; set; }
        /// <summary>Exportações do AX para o botão Atualizar das telas de parametrização.</summary>
        public string AxWarehousesCsv { get; set; }
        public string AxItemModelsCsv { get; set; }
        public string AxItemGroupsCsv { get; set; }
        /// <summary>Pasta onde as planilhas DMF são gravadas.</summary>
        public string OutputFolder { get; set; }
        /// <summary>Número do desenho: "Arquivo" (nome do .idw) ou "PartNumber" (iProperty).</summary>
        public string DrawingNumberSource { get; set; } = "Arquivo";
        public ColumnMapping Columns { get; set; } = new ColumnMapping();

        static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IAC");
        static string FilePath => Path.Combine(Folder, "iac-settings.json");
        static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

        public static IacSettings LoadOrCreate()
        {
            Directory.CreateDirectory(Folder);
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<IacSettings>(File.ReadAllText(FilePath, Encoding.UTF8), Json);

            var s = new IacSettings
            {
                ParametersPath = Path.Combine(Folder, "parametros.json"),
                AxItemsCsv = Path.Combine(Folder, "itens_ax.csv"),
                AxEtcCsv = Path.Combine(Folder, "etc_ax.csv"),
                AxWarehousesCsv = Path.Combine(Folder, "depositos_ax.csv"),
                AxItemModelsCsv = Path.Combine(Folder, "modelos_ax.csv"),
                AxItemGroupsCsv = Path.Combine(Folder, "grupos_ax.csv"),
                OutputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "IAC", "DMF")
            };
            s.Save();
            return s;
        }

        public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json), Encoding.UTF8);

        public IacParameters LoadParameters()
        {
            if (!File.Exists(ParametersPath)) DefaultParameters.Create().Save(ParametersPath);
            return IacParameters.Load(ParametersPath);
        }
    }
}
