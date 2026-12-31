namespace Xena.Schematron.Model;

/// <summary>A concrete <c>rule</c> (its <c>extends</c> already expanded).</summary>
internal sealed record SchRule(
    string Context,
    string? Id,
    string? Flag,
    string? Role,
    string? Subject,
    IReadOnlyList<SchLet> Lets,
    IReadOnlyList<SchAssertion> Assertions);
