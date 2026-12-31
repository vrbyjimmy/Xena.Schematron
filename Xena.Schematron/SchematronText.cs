namespace Xena.Schematron;

/// <summary>A diagnostic or a property of a failure: its id and its text, evaluated on the node of the failure.</summary>
/// <param name="Id">The id of the <c>diagnostic</c> or <c>property</c>.</param>
/// <param name="Text">The text, its <c>value-of</c> and <c>name</c> evaluated, whitespace collapsed.</param>
/// <param name="Role">The <c>role</c> of a property, if any.</param>
public sealed record SchematronText(string Id, string Text, string? Role = null);
