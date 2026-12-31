namespace Xena.Schematron;

/// <summary>One failed assert, successful report or evaluation error of a validation.</summary>
public sealed record SchematronFailure
{
    /// <summary>What the failure reports.</summary>
    public required SchematronFailureKind Kind { get; init; }

    /// <summary>The <c>id</c> of the assert or report (the rule id of most published rule sets), if any.</summary>
    public string? Id { get; init; }

    /// <summary>The <c>flag</c> of the assert or report, else of its rule.</summary>
    public string? Flag { get; init; }

    /// <summary>The <c>role</c> of the assert or report, else of its rule.</summary>
    public string? Role { get; init; }

    /// <summary>How serious the failure is, from <see cref="Flag"/> or <see cref="Role"/>.</summary>
    public required SchematronSeverity Severity { get; init; }

    /// <summary>The text of the assert or report, its <c>value-of</c> and <c>name</c> evaluated, whitespace collapsed.</summary>
    public required string Text { get; init; }

    /// <summary>The test of the assert or report.</summary>
    public required string Test { get; init; }

    /// <summary>
    /// Where: the path of the node of the rule (or of the <c>subject</c> of the assert or rule), as
    /// <c>/Invoice[1]/cac:InvoiceLine[2]/cbc:ID[1]</c> with the prefixes of the document.
    /// </summary>
    public required string Location { get; init; }

    /// <summary>The line of that node in the document, 0 when the document was given without line numbers.</summary>
    public int Line { get; init; }

    /// <summary>The path of the node of the rule (the <see cref="Location"/> unless a <c>subject</c> moved it).</summary>
    internal string RuleLocation { get; init; } = string.Empty;

    /// <summary>The <c>context</c> of the rule.</summary>
    public required string RuleContext { get; init; }

    /// <summary>The <c>id</c> of the rule, if any.</summary>
    public string? RuleId { get; init; }

    /// <summary>The <c>id</c> of the pattern, if any.</summary>
    public string? PatternId { get; init; }

    /// <summary>The diagnostics the assert names, evaluated.</summary>
    public IReadOnlyList<SchematronText> Diagnostics { get; init; } = [];

    /// <summary>The properties the assert names, evaluated.</summary>
    public IReadOnlyList<SchematronText> Properties { get; init; } = [];

    /// <summary>The message of the dynamic error of an <see cref="SchematronFailureKind.EvaluationError"/>.</summary>
    public string? Error { get; init; }

    /// <summary>The error code (as <c>FOAR0001</c>) of an <see cref="SchematronFailureKind.EvaluationError"/>, if known.</summary>
    public string? ErrorCode { get; init; }

    /// <inheritdoc />
    public override string ToString()
    {
        var id = string.IsNullOrEmpty(this.Id) ? string.Empty : $"[{this.Id}] ";
        return $"{this.Severity}: {id}{this.Text} ({this.Location})";
    }
}
