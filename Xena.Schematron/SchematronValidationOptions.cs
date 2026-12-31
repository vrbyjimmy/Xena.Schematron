using Xena.XPath.Value;

namespace Xena.Schematron;

/// <summary>Options of one validation (<see cref="SchematronSchema.Validate(System.Xml.Linq.XDocument, SchematronValidationOptions?, CancellationToken)"/>).</summary>
public sealed class SchematronValidationOptions
{
    /// <summary>
    /// The phase to validate: the id of a <c>phase</c>, <c>#ALL</c> for every pattern, <c>#DEFAULT</c> or <c>null</c> for the
    /// <c>defaultPhase</c> of the schema (every pattern when it has none). A phase the schema does not have is an error.
    /// </summary>
    public string? Phase { get; set; }

    /// <summary>
    /// How many patterns are evaluated at once, each on a thread of its own (1 = one after another). The failures come in the
    /// same order whatever the value. Default: half the processors, at least 1.
    /// </summary>
    public int MaxDegreeOfParallelism { get; set; } = Math.Max(1, Environment.ProcessorCount / 2);

    /// <summary>
    /// The stack of each thread that evaluates patterns, in bytes. The recursive functions of some rule sets and deeply
    /// nested documents need more than a thread of the pool has. Default: 16 MB.
    /// </summary>
    public int ThreadStackSize { get; set; } = 16 * 1024 * 1024;

    /// <summary>
    /// The most evaluation steps one pattern may take (see <c>DynamicContext.SetMaxSteps</c> of Xena.XPath); above it the
    /// validation ends in an <see cref="InvalidOperationException"/>. 0 = no limit (the default). Set it for schematrons
    /// you do not trust.
    /// </summary>
    public long MaxSteps { get; set; }

    /// <summary>
    /// Values of the lets of the schema by name, which replace those the schema computes (as the parameters of a stylesheet).
    /// Only a <c>let</c> of the schema (or of the phase) can be given a value: another name is an <see cref="ArgumentException"/>.
    /// </summary>
    public IDictionary<string, XdmSequence> Parameters { get; } = new Dictionary<string, XdmSequence>(StringComparer.Ordinal);

    /// <summary>The value of <c>current-dateTime()</c> during the validation; the time it starts when <c>null</c>.</summary>
    public DateTimeOffset? CurrentDateTime { get; set; }
}
