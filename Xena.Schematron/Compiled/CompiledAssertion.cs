using Xena.Schematron.Model;
using Xena.XPath;

namespace Xena.Schematron.Compiled;

/// <summary>An assert or report compiled.</summary>
internal sealed record CompiledAssertion(
    SchAssertion Model,
    CompiledXPath Test,
    CompiledText Message,
    CompiledXPath? Subject,
    string? Flag,
    string? Role,
    SchematronSeverity Severity,
    IReadOnlyList<(string Id, CompiledText Text)> Diagnostics,
    IReadOnlyList<(string Id, string? Role, CompiledText Text)> Properties);
