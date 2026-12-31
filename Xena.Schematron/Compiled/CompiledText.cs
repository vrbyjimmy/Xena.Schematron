using System.Text;
using System.Xml.Linq;
using Xena.Schematron.Parsing;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Xdm;

namespace Xena.Schematron.Compiled;

/// <summary>
/// The text of an assert, report, diagnostic or property: its literal text, its <c>value-of</c> (the string values of the
/// result joined by a space) and its <c>name</c> (the name of the node of the rule, or of the first node of its
/// <c>path</c>). The text of other elements in it (<c>emph</c>, <c>dir</c>, <c>span</c>, foreign elements) is kept.
/// </summary>
internal sealed class CompiledText
{
    private readonly List<object> parts = [];

    /// <summary>Compiles the content of <paramref name="element"/>.</summary>
    public CompiledText(XElement element, StaticContext context, string where)
    {
        this.Add(element, context, where);
    }

    private void Add(XElement element, StaticContext context, string where)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    this.parts.Add(text.Value);
                    break;

                case XElement child when SchematronNames.Is(child, "value-of"):
                {
                    var select = ((string?)child.Attribute("select"))?.Trim();
                    if (string.IsNullOrEmpty(select))
                    {
                        throw new SchematronException($"A value-of of {where} has no select.");
                    }

                    this.parts.Add(new ValueOf(Compile(select, context, $"the value-of {select} of {where}")));
                    break;
                }

                case XElement child when SchematronNames.Is(child, "name"):
                {
                    var path = ((string?)child.Attribute("path"))?.Trim();
                    this.parts.Add(new NameOf(string.IsNullOrEmpty(path) ? null : Compile(path, context, $"the name path {path} of {where}")));
                    break;
                }

                case XElement child:
                    this.Add(child, context, where);
                    break;
            }
        }
    }

    private static CompiledXPath Compile(string expression, StaticContext context, string what)
    {
        try
        {
            return XPathCompiler.Compile(expression, context);
        }
        catch (XPathException ex)
        {
            throw new SchematronException($"{what} does not compile: {ex.Message}", ex);
        }
    }

    /// <summary>The text on the node of <paramref name="context"/>, whitespace collapsed. An expression that fails gives its error.</summary>
    public string Render(DynamicContext context)
    {
        var text = new StringBuilder();

        foreach (var part in this.parts)
        {
            switch (part)
            {
                case string literal:
                    text.Append(literal);
                    break;

                case ValueOf valueOf:
                    try
                    {
                        text.Append(string.Join(" ", valueOf.Select.Evaluate(context).Select(Atomizer.GetStringValue)));
                    }
                    catch (XPathException ex)
                    {
                        text.Append("[value-of failed: ").Append(ex.Message).Append(']');
                    }

                    break;

                case NameOf nameOf:
                    try
                    {
                        var node = nameOf.Path is null
                            ? context.ContextItem as IXdmNode
                            : nameOf.Path.Evaluate(context).OfType<IXdmNode>().FirstOrDefault();
                        text.Append(node?.Name is { } name ? (string.IsNullOrEmpty(name.Prefix) ? name.LocalName : name.Prefix + ":" + name.LocalName) : string.Empty);
                    }
                    catch (XPathException ex)
                    {
                        text.Append("[name failed: ").Append(ex.Message).Append(']');
                    }

                    break;
            }
        }

        return SchematronParser.Collapse(text.ToString());
    }

    private sealed record ValueOf(CompiledXPath Select);

    private sealed record NameOf(CompiledXPath? Path);
}
