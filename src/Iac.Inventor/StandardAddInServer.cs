using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Inventor;

namespace Iac.Inventor
{
    /// <summary>Ponto de entrada do add-in no Inventor: cria o painel "IAC" na aba Ferramentas.</summary>
    [Guid("6B3E7C1A-2F4D-4E8B-9A51-3C7D0E2B9F41")]
    [ComVisible(true)]
    public class StandardAddInServer : ApplicationAddInServer
    {
        const string ClientId = "{6B3E7C1A-2F4D-4E8B-9A51-3C7D0E2B9F41}";
        global::Inventor.Application _app;
        ButtonDefinition _btnImport;
        ButtonDefinition _btnParams;

        public void Activate(ApplicationAddInSite addInSiteObject, bool firstTime)
        {
            _app = addInSiteObject.Application;
            var defs = _app.CommandManager.ControlDefinitions;

            _btnImport = defs.AddButtonDefinition("Importador\nde Cadastro", "Iac.Importar", CommandTypesEnum.kQueryOnlyCmdType,
                ClientId, "Gera códigos 03 e a estrutura para o AX a partir do desenho ativo.", "IAC – Importador de Cadastro");
            _btnImport.OnExecute += OnImport;

            _btnParams = defs.AddButtonDefinition("Parametrização", "Iac.Parametros", CommandTypesEnum.kQueryOnlyCmdType,
                ClientId, "Depósitos, modelos, sucata e matriz depósito × operação (RF01).", "IAC – Parametrização");
            _btnParams.OnExecute += OnParams;

            AddToRibbon("Drawing");
        }

        void AddToRibbon(string ribbonName)
        {
            try
            {
                var tab = _app.UserInterfaceManager.Ribbons[ribbonName].RibbonTabs["id_TabTools"];
                RibbonPanel panel = null;
                foreach (RibbonPanel p in tab.RibbonPanels)
                    if (p.InternalName == "Iac.Painel") panel = p;
                if (panel == null) panel = tab.RibbonPanels.Add("IAC", "Iac.Painel", ClientId);
                panel.CommandControls.AddButton(_btnImport, true);
                panel.CommandControls.AddButton(_btnParams, false);
            }
            catch (Exception ex)
            {
                MessageBox.Show("IAC: não foi possível criar o painel na faixa de opções.\n" + ex.Message, "IAC");
            }
        }

        void OnImport(NameValueMap context)
        {
            try
            {
                if (!(_app.ActiveDocument is DrawingDocument dwg))
                {
                    MessageBox.Show("Abra o desenho (.idw/.dwg) do conjunto antes de executar o Importador de Cadastro.", "IAC",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var settings = IacSettings.LoadOrCreate();
                var reader = new InventorDrawingReader(_app, settings.Columns);
                var read = reader.Read(dwg);
                using (var form = new MainForm(settings, read))
                    form.ShowDialog(new WindowWrapper((IntPtr)_app.MainFrameHWND));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro no Importador de Cadastro:\n" + ex, "IAC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OnParams(NameValueMap context)
        {
            try
            {
                var settings = IacSettings.LoadOrCreate();
                using (var form = new ParametersForm(settings))
                    form.ShowDialog(new WindowWrapper((IntPtr)_app.MainFrameHWND));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "IAC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void Deactivate()
        {
            if (_btnImport != null) Marshal.ReleaseComObject(_btnImport);
            if (_btnParams != null) Marshal.ReleaseComObject(_btnParams);
            _btnImport = _btnParams = null;
            _app = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        public void ExecuteCommand(int commandID) { }

        public object Automation => null;
    }

    /// <summary>Usa a janela principal do Inventor como dona dos formulários.</summary>
    class WindowWrapper : IWin32Window
    {
        public WindowWrapper(IntPtr handle) { Handle = handle; }
        public IntPtr Handle { get; }
    }
}
