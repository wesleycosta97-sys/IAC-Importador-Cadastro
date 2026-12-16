// Stub mínimo da API do Autodesk Inventor (somente os membros usados pelo add-in).
// Serve para compilar o add-in em CI/Linux. No Windows, o projeto usa Autodesk.Inventor.Interop.dll real.
using System.Collections;

namespace Inventor
{
    public enum CommandTypesEnum { kQueryOnlyCmdType = 1, kFileOperationsCmdType = 2 }
    public enum ButtonDisplayEnum { kDisplayTextInLearningMode = 0, kAlwaysDisplayText = 1, kNoTextWithIcon = 2 }

    public delegate void ButtonDefinitionSink_OnExecuteEventHandler(NameValueMap Context);

    public interface NameValueMap { int Count { get; } }

    public interface ApplicationAddInServer
    {
        void Activate(ApplicationAddInSite AddInSiteObject, bool FirstTime);
        void Deactivate();
        void ExecuteCommand(int CommandID);
        object Automation { get; }
    }

    public interface ApplicationAddInSite { Application Application { get; } }

    public interface Application
    {
        CommandManager CommandManager { get; }
        UserInterfaceManager UserInterfaceManager { get; }
        Document ActiveDocument { get; }
        Documents Documents { get; }
        int MainFrameHWND { get; }
    }

    public interface CommandManager { ControlDefinitions ControlDefinitions { get; } }

    public interface ControlDefinitions
    {
        ButtonDefinition AddButtonDefinition(string DisplayName, string InternalName, CommandTypesEnum Classification,
            object ClientId = null, string DescriptionText = "", string ToolTipText = "", object StandardIcon = null,
            object LargeIcon = null, ButtonDisplayEnum ButtonDisplay = ButtonDisplayEnum.kDisplayTextInLearningMode);
    }

    public interface ButtonDefinition { event ButtonDefinitionSink_OnExecuteEventHandler OnExecute; }

    public interface UserInterfaceManager { Ribbons Ribbons { get; } }
    public interface Ribbons { Ribbon this[object Index] { get; } }
    public interface Ribbon { RibbonTabs RibbonTabs { get; } }
    public interface RibbonTabs { RibbonTab this[object Index] { get; } }
    public interface RibbonTab { RibbonPanels RibbonPanels { get; } }
    public interface RibbonPanels : IEnumerable
    {
        RibbonPanel Add(string DisplayName, string InternalName, string ClientId, string TargetPanelInternalName = "", bool InsertBeforeTargetPanel = false);
    }
    public interface RibbonPanel { string InternalName { get; } CommandControls CommandControls { get; } }
    public interface CommandControls { object AddButton(ButtonDefinition ButtonDefinition, bool UseLargeIcon = false, bool ShowText = true, string TargetControlInternalName = "", bool InsertBeforeTargetControl = false); }

    public interface Documents : IEnumerable { Document Open(string FullDocumentName, bool OpenVisible = true); }

    public interface Document
    {
        string FullFileName { get; }
        PropertySets PropertySets { get; }
        void Close(bool SkipSave = false);
    }
    public interface PropertySets { PropertySet this[object Index] { get; } }
    public interface PropertySet { Property this[object Index] { get; } }
    public interface Property { object Value { get; set; } }

    public interface DrawingDocument : Document { Sheets Sheets { get; } }
    public interface Sheets : IEnumerable { int Count { get; } Sheet this[object Index] { get; } }
    public interface Sheet { string Name { get; } PartsLists PartsLists { get; } DrawingViews DrawingViews { get; } }
    public interface PartsLists : IEnumerable { int Count { get; } }
    public interface PartsList { PartsListColumns PartsListColumns { get; } PartsListRows PartsListRows { get; } }
    public interface PartsListColumns : IEnumerable { int Count { get; } PartsListColumn this[object Index] { get; } }
    public interface PartsListColumn { string Title { get; } }
    public interface PartsListRows : IEnumerable { int Count { get; } }
    public interface PartsListRow
    {
        bool Visible { get; }
        PartsListCell this[object Index] { get; }
        DrawingBOMRowsEnumerator ReferencedRows { get; }
    }
    public interface PartsListCell { string Value { get; set; } }
    public interface DrawingBOMRowsEnumerator : IEnumerable { int Count { get; } }
    public interface DrawingBOMRow { BOMRow BOMRow { get; } }
    public interface BOMRow { ComponentDefinitionsEnumerator ComponentDefinitions { get; } }
    public interface ComponentDefinitionsEnumerator : IEnumerable { int Count { get; } ComponentDefinition this[int Index] { get; } }
    public interface ComponentDefinition { object Document { get; } }
    public interface DrawingViews : IEnumerable { int Count { get; } }
    public interface DrawingView { DocumentDescriptor ReferencedDocumentDescriptor { get; } }
    public interface DocumentDescriptor { object ReferencedDocument { get; } }

    // Existem na API real e conflitam com System.IO – declarados aqui para o CI acusar ambiguidades.
    public interface Path { }
    public interface File { }
}
