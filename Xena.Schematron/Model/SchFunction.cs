namespace Xena.Schematron.Model;

/// <summary>An <c>xsl:function</c> of the schema, its body turned into one XPath expression.</summary>
internal sealed record SchFunction(string Name, IReadOnlyList<(string Name, string? Type)> Parameters, string? ResultType, string Body);
