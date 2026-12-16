namespace Iac.Core.Model
{
    /// <summary>Info = informativo, Yellow = alerta (RN11), Red = impeditivo (RN10).</summary>
    public enum Severity { Info, Yellow, Red }

    public class Issue
    {
        public Issue(Severity severity, string rule, string message)
        {
            Severity = severity;
            Rule = rule;
            Message = message;
        }

        public Severity Severity { get; }
        /// <summary>Requisito ou regra de origem (ex.: RF09, RN06).</summary>
        public string Rule { get; }
        public string Message { get; }

        public override string ToString() => $"[{Severity}] {Message} ({Rule})";
    }
}
