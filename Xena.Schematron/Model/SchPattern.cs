namespace Xena.Schematron.Model;

/// <summary>A concrete <c>pattern</c> (an instance of an abstract pattern already expanded).</summary>
internal sealed record SchPattern(string? Id, string? Title, IReadOnlyList<SchLet> Lets, IReadOnlyList<SchRule> Rules);
