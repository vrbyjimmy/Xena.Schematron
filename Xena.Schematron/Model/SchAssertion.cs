using System.Xml.Linq;

namespace Xena.Schematron.Model;

/// <summary>An <c>assert</c> or a <c>report</c>; <see cref="Content"/> is the element itself, its text the message.</summary>
internal sealed record SchAssertion(
    bool IsReport,
    string? Id,
    string Test,
    string? Flag,
    string? Role,
    string? Subject,
    IReadOnlyList<string> DiagnosticIds,
    IReadOnlyList<string> PropertyIds,
    XElement Content);
