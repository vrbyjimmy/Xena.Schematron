namespace Xena.Schematron.Model;

/// <summary>A <c>let</c>: a variable of the schema, a phase, a pattern or a rule.</summary>
internal sealed record SchLet(string Name, string Value);
