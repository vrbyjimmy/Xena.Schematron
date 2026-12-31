namespace Xena.Schematron.Peppol;

/// <summary>
/// The result of validating a Peppol document: the results of each rule set it was validated against (for a document in a
/// Business Message Envelope, the envelope rules first, then those of the document inside).
/// </summary>
public sealed class PeppolValidationResult
{
    internal PeppolValidationResult(IReadOnlyList<PeppolRuleSetResult> ruleSets)
    {
        this.RuleSets = ruleSets;
    }

    /// <summary>The rule sets and their results.</summary>
    public IReadOnlyList<PeppolRuleSetResult> RuleSets { get; }

    /// <summary>Every failure.</summary>
    public IEnumerable<SchematronFailure> Failures => this.RuleSets.SelectMany(r => r.Failures);

    /// <summary>The failures of severity error or fatal (in Peppol: <c>flag="fatal"</c>), which make the document invalid.</summary>
    public IEnumerable<SchematronFailure> Errors => this.Failures.Where(f => f.Severity >= SchematronSeverity.Error);

    /// <summary>The warnings.</summary>
    public IEnumerable<SchematronFailure> Warnings => this.Failures.Where(f => f.Severity == SchematronSeverity.Warning);

    /// <summary>Whether no rule set found an error.</summary>
    public bool IsValid => !this.Errors.Any();
}
