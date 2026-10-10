// 自检报告的统一单元。
// 为什么放在 Utils：原本 7 个纯逻辑文件（CabinLayout / LightingProfile / CavePassDriver /
// GroundProfile / IntroLightingProfile / SceneryLightingBlend / SceneryScroller /
// SceneryScrollMath）各自复制了一份一模一样的结构，改一处就得改七处 —— 2026-10-10 收成一份。
namespace Snowrail.Utils
{
    /// <summary>一条自检问题。Severity: "ERROR" 必须修，"WARN" 看着办，"INFO" 只是提示。</summary>
    public struct Issue
    {
        public string Severity;
        public string Message;

        public Issue(string severity, string message)
        {
            Severity = severity;
            Message = message;
        }

        public override string ToString() => $"[{Severity}] {Message}";
    }
}