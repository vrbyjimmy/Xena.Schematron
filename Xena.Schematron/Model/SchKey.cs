namespace Xena.Schematron.Model;

/// <summary>An <c>xsl:key</c> of the schema.</summary>
internal sealed record SchKey(string Name, string Match, string Use);
