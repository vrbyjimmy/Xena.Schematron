using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xena.Schematron.Model;

namespace Xena.Schematron.Parsing;

/// <summary>
/// Reads a schematron into a <see cref="SchSchema"/>: first its <c>include</c>s and <c>extends href</c> are replaced by what
/// they name, the <c>extends rule</c> of each rule by the content of the abstract rule, and every instance of an abstract
/// pattern (<c>is-a</c>) by the pattern with its parameters put in; then the parts are read.
/// </summary>
internal static class SchematronParser
{
    private const int MaxIncludeDepth = 32;

    /// <summary>Parses <paramref name="document"/>.</summary>
    public static SchSchema Parse(XDocument document, SchematronLoadOptions options)
    {
        var root = document.Root ?? throw new SchematronException("The document has no root element.");
        if (!SchematronNames.Is(root, "schema"))
        {
            throw new SchematronException($"The root element {root.Name} is not a schematron schema (ISO Schematron, namespace {SchematronNames.Iso}).");
        }

        var baseUri = options.BaseUri ?? (string.IsNullOrEmpty(document.BaseUri) ? null : new Uri(document.BaseUri));
        var schema = new XElement(root);

        ExpandIncludes(schema, baseUri, options.IncludeResolver ?? LoadLocalFile, 0);
        ExpandAbstractRules(schema);
        ExpandAbstractPatterns(schema);

        return Read(schema);
    }

    private static XDocument LoadLocalFile(Uri uri)
    {
        if (!uri.IsFile)
        {
            throw new SchematronException($"The include {uri} is not a local file; give a SchematronLoadOptions.IncludeResolver to load it.");
        }

        return XDocument.Load(uri.LocalPath, LoadOptions.SetBaseUri);
    }

    // include and extends href: replaced by the element they name (include) or by its content (extends), whose own includes
    // are relative to the document it comes from.
    private static void ExpandIncludes(XElement scope, Uri? baseUri, Func<Uri, XDocument> resolver, int depth)
    {
        var includes = scope.DescendantsAndSelf()
                            .Where(e => SchematronNames.Is(e, "include") || (SchematronNames.Is(e, "extends") && e.Attribute("href") is not null))
                            .ToList();

        foreach (var include in includes)
        {
            if (depth >= MaxIncludeDepth)
            {
                throw new SchematronException($"The includes are nested more than {MaxIncludeDepth} deep (an include of itself?).");
            }

            var href = ((string?)include.Attribute("href"))?.Trim();
            if (string.IsNullOrEmpty(href))
            {
                throw new SchematronException($"An {include.Name.LocalName} has no href.");
            }

            Uri uri;
            try
            {
                uri = baseUri is null ? new Uri(href, UriKind.Absolute) : new Uri(baseUri, href);
            }
            catch (UriFormatException ex)
            {
                throw new SchematronException($"The href {href} of an {include.Name.LocalName} can not be resolved" + (baseUri is null ? " (the schema has no base URI)." : "."), ex);
            }

            var fragment = uri.Fragment.TrimStart('#');
            var documentUri = new UriBuilder(uri) { Fragment = string.Empty }.Uri;
            XDocument included;
            try
            {
                included = resolver(documentUri);
            }
            catch (SchematronException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new SchematronException($"The {include.Name.LocalName} {href} can not be loaded: {ex.Message}", ex);
            }

            var target = string.IsNullOrEmpty(fragment)
                ? included.Root
                : included.Descendants().FirstOrDefault(e => (string?)e.Attribute("id") == fragment || (string?)e.Attribute(XNamespace.Xml + "id") == fragment);
            if (target is null)
            {
                throw new SchematronException($"The {include.Name.LocalName} {href} names nothing.");
            }

            var holder = new XElement("holder", new XElement(target));
            ExpandIncludes(holder, documentUri, resolver, depth + 1);

            var replacement = SchematronNames.Is(include, "include") ? holder.Nodes().ToList() : holder.Elements().Single().Nodes().ToList();
            foreach (var node in replacement)
            {
                node.Remove();
            }

            include.ReplaceWith(replacement);
        }
    }

    // extends rule="id": replaced by the content of the abstract rule (its title left out), itself expanded.
    private static void ExpandAbstractRules(XElement schema)
    {
        var abstractRules = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var rule in schema.Descendants().Where(e => SchematronNames.Is(e, "rule") && IsTrue(e.Attribute("abstract"))))
        {
            var id = ((string?)rule.Attribute("id"))?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                throw new SchematronException("An abstract rule has no id.");
            }

            if (!abstractRules.TryAdd(id, rule))
            {
                throw new SchematronException($"Two abstract rules have the id {id}.");
            }
        }

        foreach (var extends in schema.Descendants().Where(e => SchematronNames.Is(e, "extends") && e.Attribute("rule") is not null).ToList())
        {
            extends.ReplaceWith(ContentOfAbstractRule(((string?)extends.Attribute("rule"))!.Trim(), abstractRules, []));
        }

        foreach (var rule in abstractRules.Values)
        {
            rule.Remove();
        }

        // an ISO 2016 "rules" element holds only abstract rules
        foreach (var rules in schema.Descendants().Where(e => SchematronNames.Is(e, "rules")).ToList())
        {
            rules.Remove();
        }
    }

    private static List<XNode> ContentOfAbstractRule(string id, Dictionary<string, XElement> abstractRules, HashSet<string> visiting)
    {
        if (!abstractRules.TryGetValue(id, out var rule))
        {
            throw new SchematronException($"A rule extends the abstract rule {id}, which the schema does not have.");
        }

        if (!visiting.Add(id))
        {
            throw new SchematronException($"The abstract rule {id} extends itself.");
        }

        var content = new List<XNode>();
        foreach (var node in rule.Nodes())
        {
            if (node is XElement element && SchematronNames.Is(element, "extends") && element.Attribute("rule") is not null)
            {
                content.AddRange(ContentOfAbstractRule(((string?)element.Attribute("rule"))!.Trim(), abstractRules, visiting));
            }
            else if (!(node is XElement title && SchematronNames.Is(title, "title")))
            {
                content.Add(node is XElement e ? new XElement(e) : node is XText t ? new XText(t) : node);
            }
        }

        visiting.Remove(id);
        return content;
    }

    // pattern is-a="id": replaced by a copy of the abstract pattern whose attribute values have each $parameter replaced by its value.
    private static void ExpandAbstractPatterns(XElement schema)
    {
        var abstractPatterns = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var pattern in schema.Elements().Where(e => SchematronNames.Is(e, "pattern") && IsTrue(e.Attribute("abstract"))))
        {
            var id = ((string?)pattern.Attribute("id"))?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                throw new SchematronException("An abstract pattern has no id.");
            }

            if (!abstractPatterns.TryAdd(id, pattern))
            {
                throw new SchematronException($"Two abstract patterns have the id {id}.");
            }
        }

        foreach (var instance in schema.Elements().Where(e => SchematronNames.Is(e, "pattern") && e.Attribute("is-a") is not null).ToList())
        {
            var isA = ((string?)instance.Attribute("is-a"))!.Trim();
            if (!abstractPatterns.TryGetValue(isA, out var pattern))
            {
                throw new SchematronException($"A pattern is an instance of the abstract pattern {isA}, which the schema does not have.");
            }

            var parameters = instance.Elements()
                                     .Where(e => SchematronNames.Is(e, "param"))
                                     .Select(e => (Name: ((string?)e.Attribute("name") ?? string.Empty).Trim(), Value: (string?)e.Attribute("value") ?? string.Empty))
                                     .Where(p => p.Name.Length > 0)
                                     .OrderByDescending(p => p.Name.Length)
                                     .ToList();

            var concrete = new XElement(instance.Name, instance.Attributes().Where(a => a.Name.LocalName != "is-a"));
            foreach (var node in pattern.Nodes())
            {
                if (node is XElement element)
                {
                    if (SchematronNames.Is(element, "param"))
                    {
                        continue;
                    }

                    var copy = new XElement(element);
                    foreach (var attribute in copy.DescendantsAndSelf().SelectMany(e => e.Attributes()))
                    {
                        attribute.Value = Substitute(attribute.Value, parameters);
                    }

                    concrete.Add(copy);
                }
            }

            instance.ReplaceWith(concrete);
        }

        foreach (var pattern in abstractPatterns.Values)
        {
            pattern.Remove();
        }
    }

    private static string Substitute(string value, List<(string Name, string Value)> parameters)
    {
        foreach (var (name, replacement) in parameters)
        {
            value = Regex.Replace(value, @"\$" + Regex.Escape(name) + @"(?![\w.\-])", _ => replacement, RegexOptions.CultureInvariant);
        }

        return value;
    }

    private static bool IsTrue(XAttribute? attribute)
    {
        return attribute is not null && (attribute.Value.Trim() == "true" || attribute.Value.Trim() == "1");
    }

    private static string? Text(XAttribute? attribute)
    {
        var value = attribute?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static IReadOnlyList<string> Ids(XAttribute? attribute)
    {
        return attribute is null ? [] : attribute.Value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }

    private static SchSchema Read(XElement schema)
    {
        var namespaces = schema.Elements()
                               .Where(e => SchematronNames.Is(e, "ns"))
                               .Select(e => (Prefix: ((string?)e.Attribute("prefix") ?? string.Empty).Trim(), Uri: ((string?)e.Attribute("uri") ?? string.Empty).Trim()))
                               .ToList();

        foreach (var element in schema.Elements().Where(e => e.Name.Namespace == XslFunctionTranslator.Xsl))
        {
            if (element.Name.LocalName is "include" or "import" or "template" or "import-schema")
            {
                throw new SchematronException($"The schema contains an xsl:{element.Name.LocalName}, which is not supported (only xsl:function, xsl:key and global xsl:variable / xsl:param).");
            }
        }

        var lets = schema.Elements()
                         .Where(e => SchematronNames.Is(e, "let") || (e.Name.Namespace == XslFunctionTranslator.Xsl && e.Name.LocalName is "variable" or "param"))
                         .Select(ReadLet)
                         .ToList();

        var phases = schema.Elements()
                           .Where(e => SchematronNames.Is(e, "phase"))
                           .Select(e => new SchPhase(
                               Text(e.Attribute("id")) ?? throw new SchematronException("A phase has no id."),
                               e.Elements().Where(a => SchematronNames.Is(a, "active")).Select(a => Text(a.Attribute("pattern")) ?? throw new SchematronException("An active has no pattern.")).ToList(),
                               e.Elements().Where(l => SchematronNames.Is(l, "let")).Select(ReadLet).ToList()))
                           .ToList();

        var patterns = schema.Elements().Where(e => SchematronNames.Is(e, "pattern")).Select(ReadPattern).ToList();

        var diagnostics = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var diagnostic in schema.Elements().Where(e => SchematronNames.Is(e, "diagnostics")).Elements().Where(e => SchematronNames.Is(e, "diagnostic")))
        {
            diagnostics[Text(diagnostic.Attribute("id")) ?? throw new SchematronException("A diagnostic has no id.")] = diagnostic;
        }

        var properties = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var property in schema.Elements().Where(e => SchematronNames.Is(e, "properties")).Elements().Where(e => SchematronNames.Is(e, "property")))
        {
            properties[Text(property.Attribute("id")) ?? throw new SchematronException("A property has no id.")] = property;
        }

        var functions = schema.Elements()
                              .Where(e => e.Name == XslFunctionTranslator.Xsl + "function")
                              .Select(f => new SchFunction(
                                  Text(f.Attribute("name")) ?? throw new SchematronException("An xsl:function has no name."),
                                  f.Elements(XslFunctionTranslator.Xsl + "param")
                                   .Select(p => (Text(p.Attribute("name")) ?? throw new SchematronException("A parameter of an xsl:function has no name."), Text(p.Attribute("as"))))
                                   .ToList(),
                                  Text(f.Attribute("as")),
                                  XslFunctionTranslator.Translate(f)))
                              .ToList();

        var keys = schema.Elements()
                         .Where(e => e.Name == XslFunctionTranslator.Xsl + "key")
                         .Select(k => new SchKey(
                             Text(k.Attribute("name")) ?? throw new SchematronException("An xsl:key has no name."),
                             Text(k.Attribute("match")) ?? throw new SchematronException("An xsl:key has no match."),
                             Text(k.Attribute("use")) ?? throw new SchematronException("An xsl:key without use is not supported.")))
                         .ToList();

        foreach (var assertion in patterns.SelectMany(p => p.Rules).SelectMany(r => r.Assertions))
        {
            foreach (var id in assertion.DiagnosticIds.Where(id => !diagnostics.ContainsKey(id)))
            {
                throw new SchematronException($"The assert {assertion.Id ?? assertion.Test} names the diagnostic {id}, which the schema does not have.");
            }

            foreach (var id in assertion.PropertyIds.Where(id => !properties.ContainsKey(id)))
            {
                throw new SchematronException($"The assert {assertion.Id ?? assertion.Test} names the property {id}, which the schema does not have.");
            }
        }

        return new SchSchema(
            schema.Elements().Where(e => SchematronNames.Is(e, "title")).Select(e => Collapse(e.Value)).FirstOrDefault(),
            Text(schema.Attribute("queryBinding")),
            Text(schema.Attribute("defaultPhase")),
            namespaces,
            lets,
            phases,
            patterns,
            diagnostics,
            properties,
            functions,
            keys);
    }

    private static SchLet ReadLet(XElement let)
    {
        var name = Text(let.Attribute("name")) ?? throw new SchematronException("A let has no name.");
        var value = Text(let.Attribute(let.Name.Namespace == XslFunctionTranslator.Xsl ? "select" : "value"));

        if (value is null)
        {
            if (let.Name.Namespace == XslFunctionTranslator.Xsl && !let.HasElements)
            {
                // an xsl:variable of literal text, or of nothing
                value = "'" + let.Value.Replace("'", "''", StringComparison.Ordinal) + "'";
            }
            else
            {
                throw new SchematronException($"The let {name} has no value attribute (a value given as content is not supported).");
            }
        }

        if (let.Name.Namespace == XslFunctionTranslator.Xsl)
        {
            value = XslFunctionTranslator.Converted(value, Text(let.Attribute("as")));
        }

        return new SchLet(name, value);
    }

    private static SchPattern ReadPattern(XElement pattern)
    {
        var rules = pattern.Elements().Where(e => SchematronNames.Is(e, "rule")).Select(ReadRule).ToList();

        return new SchPattern(
            Text(pattern.Attribute("id")),
            pattern.Elements().Where(e => SchematronNames.Is(e, "title")).Select(e => Collapse(e.Value)).FirstOrDefault(),
            pattern.Elements().Where(e => SchematronNames.Is(e, "let")).Select(ReadLet).ToList(),
            rules);
    }

    private static SchRule ReadRule(XElement rule)
    {
        var context = Text(rule.Attribute("context")) ?? throw new SchematronException("A rule has no context.");

        var assertions = rule.Elements()
                             .Where(e => SchematronNames.Is(e, "assert") || SchematronNames.Is(e, "report"))
                             .Select(e => new SchAssertion(
                                 SchematronNames.Is(e, "report"),
                                 Text(e.Attribute("id")),
                                 Text(e.Attribute("test")) ?? throw new SchematronException($"An {e.Name.LocalName} of the rule {context} has no test."),
                                 Text(e.Attribute("flag")),
                                 Text(e.Attribute("role")),
                                 Text(e.Attribute("subject")),
                                 Ids(e.Attribute("diagnostics")),
                                 Ids(e.Attribute("properties")),
                                 e))
                             .ToList();

        return new SchRule(
            context,
            Text(rule.Attribute("id")),
            Text(rule.Attribute("flag")),
            Text(rule.Attribute("role")),
            Text(rule.Attribute("subject")),
            rule.Elements().Where(e => SchematronNames.Is(e, "let")).Select(ReadLet).ToList(),
            assertions);
    }

    /// <summary>The text with every run of whitespace made one space, trimmed.</summary>
    public static string Collapse(string text)
    {
        return Regex.Replace(text, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }
}
