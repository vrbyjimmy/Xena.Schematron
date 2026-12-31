using System.Runtime.CompilerServices;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Ops;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.Schematron.Evaluation;

/// <summary>
/// The <c>xsl:key</c>s of a schema and the XSLT function <c>key()</c> over them. The index of a key is built for a document
/// the first time <c>key()</c> asks for it, and kept as long as the document lives. Values are compared as strings (the
/// string values of the atomized <c>use</c> and of the asked values), which is what the published rule sets need.
/// </summary>
internal sealed class XsltKeys
{
    private readonly Dictionary<XdmQName, List<(XsltPattern Match, CompiledXPath Use)>> keys = [];
    private readonly ConditionalWeakTable<IXdmNode, Dictionary<XdmQName, Dictionary<string, List<(int Order, IXdmNode Node)>>>> indexes = new();

    /// <summary>Adds a compiled key (the definitions of one name are merged, as in XSLT).</summary>
    public void Add(XdmQName name, XsltPattern match, CompiledXPath use)
    {
        (this.keys.TryGetValue(name, out var list) ? list : this.keys[name] = []).Add((match, use));
    }

    /// <summary>The function <c>key($name, $values)</c> and <c>key($name, $values, $top)</c>.</summary>
    public XdmSequence Key(DynamicContext context, List<XdmSequence> arguments)
    {
        var lexical = Atomizer.GetStringValue(arguments[0].First).Trim();
        XdmQName name;
        try
        {
            name = lexical.Contains(':', StringComparison.Ordinal) ? context.StaticContext.ResolveQName(lexical) : new XdmQName(lexical);
        }
        catch (XPathException ex)
        {
            throw new XPathException("XTDE1260", $"The key name {lexical} is not a valid QName: {ex.Message}");
        }

        if (!this.keys.TryGetValue(name, out var definitions))
        {
            throw new XPathException("XTDE1260", $"The schema has no xsl:key named {lexical}.");
        }

        IXdmNode top;
        if (arguments.Count > 2)
        {
            top = arguments[2].Count == 1 && arguments[2].First is IXdmNode node ? node : throw new XPathException("XPTY0004", "The third argument of key() is not a node.");
        }
        else
        {
            top = context.ContextItem as IXdmNode ?? throw new XPathException("XTDE1270", "key() is called without a context node.");
        }

        var root = top;
        while (root.Parent is { } parent)
        {
            root = parent;
        }

        // without a third argument key() searches the whole document of the context node
        if (arguments.Count <= 2)
        {
            top = root;
        }

        var index = this.IndexOf(root, name, definitions, context);
        var found = new SortedDictionary<int, IXdmNode>();
        foreach (var value in Atomizer.Atomize(arguments[1]))
        {
            if (index.TryGetValue(Atomizer.GetStringValue(value), out var nodes))
            {
                foreach (var (order, node) in nodes)
                {
                    found.TryAdd(order, node);
                }
            }
        }

        // in document order (the order of the index), below the top node only (when it is not the root)
        var result = new List<IXdmItem>(found.Count);
        foreach (var node in found.Values)
        {
            if (ReferenceEquals(top, root) || IsAncestorOrSelf(top, node))
            {
                result.Add(node);
            }
        }

        return XdmSequence.Of(result);
    }

    private static bool IsAncestorOrSelf(IXdmNode ancestor, IXdmNode node)
    {
        for (IXdmNode? current = node; current is not null; current = current.Parent)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private Dictionary<string, List<(int Order, IXdmNode Node)>> IndexOf(IXdmNode root, XdmQName name, List<(XsltPattern Match, CompiledXPath Use)> definitions, DynamicContext context)
    {
        var byKey = this.indexes.GetValue(root, _ => []);
        lock (byKey)
        {
            if (byKey.TryGetValue(name, out var index))
            {
                return index;
            }

            index = new Dictionary<string, List<(int Order, IXdmNode Node)>>(StringComparer.Ordinal);
            var clean = context.WithoutFocusAndVariables();
            var order = 0;

            root.ForEachDescendantOrSelf(true, node =>
            {
                order++;
                foreach (var (match, use) in definitions)
                {
                    if (!match.CanMatch(node) || !match.Matches(node, clean))
                    {
                        continue;
                    }

                    foreach (var value in Atomizer.Atomize(use.Evaluate(clean.WithFocusAndCurrentItem(node))))
                    {
                        var key = Atomizer.GetStringValue(value);
                        (index.TryGetValue(key, out var nodes) ? nodes : index[key] = []).Add((order, node));
                    }
                }
            });

            byKey[name] = index;
            return index;
        }
    }
}
