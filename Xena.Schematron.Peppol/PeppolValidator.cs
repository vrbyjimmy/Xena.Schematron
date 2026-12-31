using System.Xml.Linq;

namespace Xena.Schematron.Peppol;

/// <summary>
/// Validates a Peppol document against the rule set it is for (<see cref="PeppolRules.Detect"/>). A document in a Peppol
/// Business Message Envelope (SBDH) is validated against the envelope rules, and the document inside it against its own.
/// </summary>
public static class PeppolValidator
{
    /// <summary>Validates <paramref name="document"/>.</summary>
    /// <param name="document">The document, or the envelope with the document inside.</param>
    /// <param name="on">The day whose releases apply (today when <c>null</c>).</param>
    /// <param name="options">The options of the validation.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    /// <exception cref="InvalidOperationException">No bundled rule set fits the document.</exception>
    public static PeppolValidationResult Validate(XDocument document, DateOnly? on = null, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        return ValidateAsync(document, on, options, cancellationToken).GetAwaiter().GetResult();
    }

    /// <inheritdoc cref="Validate"/>
    public static async Task<PeppolValidationResult> ValidateAsync(XDocument document, DateOnly? on = null, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var results = new List<PeppolRuleSetResult>();

        var payload = document;
        if (PeppolRules.IsEnvelope(document))
        {
            results.AddRange((await PeppolRules.Envelope(on).ValidateAsync(document, options, cancellationToken).ConfigureAwait(false)).RuleSets);

            // the document is the element after the header
            var inner = document.Root!.Elements().FirstOrDefault(e => e.Name.LocalName != "StandardBusinessDocumentHeader")
                        ?? throw new InvalidOperationException("The envelope holds no document.");
            payload = new XDocument(Detached(inner));
        }

        var ruleSet = PeppolRules.Detect(payload, on)
                      ?? throw new InvalidOperationException($"No bundled Peppol rule set is for the document {payload.Root?.Name} (CustomizationID missing or unknown).");

        results.AddRange((await ruleSet.ValidateAsync(payload, options, cancellationToken).ConfigureAwait(false)).RuleSets);
        return new PeppolValidationResult(results);
    }

    // The element as a document of its own, with the namespaces declared on its ancestors declared on it.
    private static XElement Detached(XElement element)
    {
        var copy = new XElement(element);
        foreach (var ancestor in element.Ancestors())
        {
            foreach (var declaration in ancestor.Attributes().Where(a => a.IsNamespaceDeclaration))
            {
                if (copy.Attribute(declaration.Name) is null)
                {
                    copy.Add(new XAttribute(declaration.Name, declaration.Value));
                }
            }
        }

        return copy;
    }
}
