namespace Xena.Schematron.Model;

/// <summary>A <c>phase</c>: the ids of its active patterns and its lets.</summary>
internal sealed record SchPhase(string Id, IReadOnlyList<string> ActivePatterns, IReadOnlyList<SchLet> Lets);
