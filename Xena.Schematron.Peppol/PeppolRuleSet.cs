using System.Reflection;
using System.Xml.Linq;

namespace Xena.Schematron.Peppol;

/// <summary>
/// One official rule set: the schematron files a document of one transaction of one release is validated against, in order
/// (for Billing: the EN 16931 rules, then the Peppol rules). The schematrons are compiled the first time they are used and
/// kept; a rule set may validate from several threads at once.
/// </summary>
public sealed class PeppolRuleSet
{
    private readonly Lazy<IReadOnlyList<SchematronSchema>> schemas;

    internal PeppolRuleSet(
        string id,
        string name,
        PeppolArea area,
        string transaction,
        string version,
        DateOnly? validFrom,
        IReadOnlyList<string> files,
        IReadOnlyList<string> customizationIds)
    {
        this.Id = id;
        this.Name = name;
        this.Area = area;
        this.Transaction = transaction;
        this.Version = version;
        this.ValidFrom = validFrom;
        this.Files = files;
        this.CustomizationIds = customizationIds;
        this.schemas = new Lazy<IReadOnlyList<SchematronSchema>>(() => this.Files.Select(Load).ToList(), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>The id, as <c>billing-3.1.0</c> or <c>post-award-t01-3.0.17</c>.</summary>
    public string Id { get; }

    /// <summary>The name, as <c>Peppol BIS Billing 3.0 (UBL)</c>.</summary>
    public string Name { get; }

    /// <summary>The family of the rule set.</summary>
    public PeppolArea Area { get; }

    /// <summary>The transaction: <c>T01</c>… for post-award, logistics and pre-award, <c>UBL</c> or <c>CII</c> for the others.</summary>
    public string Transaction { get; }

    /// <summary>The version of the release (of the transaction, of the CEN rules for <see cref="PeppolArea.EN16931"/>).</summary>
    public string Version { get; }

    /// <summary>
    /// The day the release is mandatory to use from ("Mandatory to use from" of its release notes); <c>null</c> when only one
    /// release is bundled, or for the EN 16931 rules, which have no such day.
    /// </summary>
    public DateOnly? ValidFrom { get; }

    /// <summary>The embedded schematron files, in the order they are evaluated (as <c>billing/3.1.0/PEPPOL-EN16931-UBL.sch</c>).</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>The specification identifiers (<c>cbc:CustomizationID</c>) of the documents the rule set is for; empty for <see cref="PeppolArea.Envelope"/>.</summary>
    public IReadOnlyList<string> CustomizationIds { get; }

    /// <summary>The compiled schematrons of <see cref="Files"/>.</summary>
    public IReadOnlyList<SchematronSchema> Schemas => this.schemas.Value;

    /// <summary>Opens an embedded file of <see cref="Files"/> (the official schematron as published).</summary>
    public Stream OpenFile(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return typeof(PeppolRuleSet).Assembly.GetManifestResourceStream(ResourceName(file))
               ?? throw new ArgumentException($"The file {file} is not embedded.", nameof(file));
    }

    /// <summary>Validates a document against every schematron of the rule set.</summary>
    public PeppolValidationResult Validate(XDocument document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        return this.ValidateAsync(document, options, cancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>Validates a document against every schematron of the rule set.</summary>
    public async Task<PeppolValidationResult> ValidateAsync(XDocument document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var node = Xena.XPath.Xdm.XdmParser.Parse(document);
        var results = new List<SchematronResult>();
        foreach (var schema in this.Schemas)
        {
            results.Add(await schema.ValidateAsync(node, options, cancellationToken).ConfigureAwait(false));
        }

        return new PeppolValidationResult([new PeppolRuleSetResult(this, results)]);
    }

    /// <inheritdoc />
    public override string ToString() => $"{this.Name} {this.Version} ({this.Id})";

    private static SchematronSchema Load(string file)
    {
        using var stream = typeof(PeppolRuleSet).Assembly.GetManifestResourceStream(ResourceName(file))
                           ?? throw new InvalidOperationException($"The rule file {file} is not embedded.");
        return SchematronSchema.Load(stream);
    }

    // The resource names are Rules/<path> with the directory separator of the machine that built the assembly.
    private static string ResourceName(string file)
    {
        var names = ResourceNames.Value;
        return names.TryGetValue(file.Replace('\\', '/'), out var name) ? name : file;
    }

    private static readonly Lazy<Dictionary<string, string>> ResourceNames = new(() =>
        typeof(PeppolRuleSet).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("Rules", StringComparison.Ordinal))
            .ToDictionary(n => n.Substring("Rules/".Length).Replace('\\', '/'), n => n, StringComparer.Ordinal));
}
