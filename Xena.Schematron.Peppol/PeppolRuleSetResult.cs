namespace Xena.Schematron.Peppol;

/// <summary>The results of one rule set: one result for each of its schematrons, in their order.</summary>
/// <param name="RuleSet">The rule set.</param>
/// <param name="Results">The result of each schematron of <see cref="PeppolRuleSet.Files"/>.</param>
public sealed record PeppolRuleSetResult(PeppolRuleSet RuleSet, IReadOnlyList<SchematronResult> Results)
{
    /// <summary>Every failure, in the order of the schematrons.</summary>
    public IEnumerable<SchematronFailure> Failures => this.Results.SelectMany(r => r.Failures);
}
