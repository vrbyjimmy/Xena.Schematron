using System.Globalization;
using System.Xml.Linq;

namespace Xena.Schematron;

/// <summary>The result of a validation: its failures in the order of the patterns and, within a pattern, of the document.</summary>
public sealed class SchematronResult
{
    private static readonly XNamespace Svrl = "http://purl.oclc.org/dsdl/svrl";

    // The failures of each active pattern, in the order of ActivePatterns.
    private readonly IReadOnlyList<IReadOnlyList<SchematronFailure>> byPattern;

    internal SchematronResult(SchematronSchema schema, string? phase, IReadOnlyList<string?> activePatterns, IReadOnlyList<IReadOnlyList<SchematronFailure>> failuresByPattern)
    {
        this.Schema = schema;
        this.Phase = phase;
        this.ActivePatterns = activePatterns;
        this.byPattern = failuresByPattern;
        this.Failures = failuresByPattern.SelectMany(f => f).ToList();
    }

    /// <summary>The schema of the validation.</summary>
    public SchematronSchema Schema { get; }

    /// <summary>The phase validated, <c>null</c> for every pattern.</summary>
    public string? Phase { get; }

    /// <summary>The ids of the patterns validated, in their order (<c>null</c> for a pattern without id).</summary>
    public IReadOnlyList<string?> ActivePatterns { get; }

    /// <summary>Every failed assert, successful report and evaluation error.</summary>
    public IReadOnlyList<SchematronFailure> Failures { get; }

    /// <summary>The failures of severity <see cref="SchematronSeverity.Error"/> and <see cref="SchematronSeverity.Fatal"/>.</summary>
    public IEnumerable<SchematronFailure> Errors => this.Failures.Where(f => f.Severity >= SchematronSeverity.Error);

    /// <summary>The failures of severity <see cref="SchematronSeverity.Warning"/>.</summary>
    public IEnumerable<SchematronFailure> Warnings => this.Failures.Where(f => f.Severity == SchematronSeverity.Warning);

    /// <summary>Whether the document has no failure of severity <see cref="SchematronSeverity.Error"/> or higher.</summary>
    public bool IsValid => !this.Errors.Any();

    /// <summary>
    /// The result as an SVRL report (ISO/IEC 19757-3 annex D): <c>schematron-output</c> with an <c>ns-prefix-in-attribute-values</c>
    /// for each namespace of the schema, an <c>active-pattern</c> for each pattern validated, and each failure under a
    /// <c>fired-rule</c> of its rule. Fired rules without failures are not listed. An evaluation error is a
    /// <c>failed-assert</c> of flag <c>fatal</c> whose text is the error.
    /// </summary>
    public XDocument ToSvrl()
    {
        var output = new XElement(Svrl + "schematron-output",
            new XAttribute(XNamespace.Xmlns + "svrl", Svrl.NamespaceName),
            new XAttribute("schemaVersion", "iso"));

        if (this.Schema.Title is { } title)
        {
            output.Add(new XAttribute("title", title));
        }

        if (this.Phase is { } phase)
        {
            output.Add(new XAttribute("phase", phase));
        }

        foreach (var (prefix, uri) in this.Schema.Namespaces)
        {
            output.Add(new XElement(Svrl + "ns-prefix-in-attribute-values", new XAttribute("prefix", prefix), new XAttribute("uri", uri)));
        }

        for (var index = 0; index < this.ActivePatterns.Count; index++)
        {
            var pattern = this.ActivePatterns[index];
            var active = new XElement(Svrl + "active-pattern");
            if (pattern is not null)
            {
                active.Add(new XAttribute("id", pattern), new XAttribute("name", pattern));
            }

            output.Add(active);

            // a fired-rule for each node of a rule that has failures
            (string Context, string? Rule, string Location)? last = null;
            foreach (var failure in this.byPattern[index])
            {
                var fired = (failure.RuleContext, failure.RuleId, failure.RuleLocation);
                if (last != fired)
                {
                    var element = new XElement(Svrl + "fired-rule", new XAttribute("context", failure.RuleContext));
                    if (failure.RuleId is { } ruleId)
                    {
                        element.Add(new XAttribute("id", ruleId));
                    }

                    output.Add(element);
                    last = fired;
                }

                output.Add(ToSvrl(failure));
            }
        }

        return new XDocument(output);
    }

    private static XElement ToSvrl(SchematronFailure failure)
    {
        var element = new XElement(Svrl + (failure.Kind == SchematronFailureKind.SuccessfulReport ? "successful-report" : "failed-assert"));

        if (failure.Id is { } id)
        {
            element.Add(new XAttribute("id", id));
        }

        var flag = failure.Kind == SchematronFailureKind.EvaluationError ? "fatal" : failure.Flag;
        if (flag is not null)
        {
            element.Add(new XAttribute("flag", flag));
        }

        if (failure.Role is { } role)
        {
            element.Add(new XAttribute("role", role));
        }

        element.Add(new XAttribute("test", failure.Test), new XAttribute("location", failure.Location));

        foreach (var diagnostic in failure.Diagnostics)
        {
            element.Add(new XElement(Svrl + "diagnostic-reference", new XAttribute("diagnostic", diagnostic.Id), new XElement(Svrl + "text", diagnostic.Text)));
        }

        foreach (var property in failure.Properties)
        {
            var reference = new XElement(Svrl + "property-reference", new XAttribute("property", property.Id), new XElement(Svrl + "text", property.Text));
            if (property.Role is { } propertyRole)
            {
                reference.Add(new XAttribute("role", propertyRole));
            }

            element.Add(reference);
        }

        element.Add(new XElement(Svrl + "text", failure.Kind == SchematronFailureKind.EvaluationError
            ? string.Create(CultureInfo.InvariantCulture, $"{failure.Text} [evaluation failed: {failure.Error}]")
            : failure.Text));

        return element;
    }
}
