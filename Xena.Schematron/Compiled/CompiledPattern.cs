using Xena.Schematron.Model;
using Xena.XPath.Xdm;

namespace Xena.Schematron.Compiled;

/// <summary>
/// A pattern compiled, with an index of its rules by the name of the nodes they can match: a node is tested only against the
/// rules that can match a node of its name, in the order of the pattern.
/// </summary>
internal sealed class CompiledPattern
{
    private readonly int[] generalRules;
    private readonly Dictionary<XdmQName, int[]> elementRules = [];
    private readonly Dictionary<XdmQName, int[]> attributeRules = [];

    public CompiledPattern(SchPattern model, IReadOnlyList<CompiledLet> lets, IReadOnlyList<CompiledRule> rules)
    {
        this.Model = model;
        this.Lets = lets;
        this.Rules = rules;

        var general = new List<int>();
        var elements = new Dictionary<XdmQName, List<int>>();
        var attributes = new Dictionary<XdmQName, List<int>>();

        for (var i = 0; i < rules.Count; i++)
        {
            var names = rules[i].Context.FinalNames;
            if (names is null)
            {
                general.Add(i);
                continue;
            }

            foreach (var name in names.ElementNames)
            {
                (elements.TryGetValue(name, out var list) ? list : elements[name] = []).Add(i);
            }

            foreach (var name in names.AttributeNames)
            {
                (attributes.TryGetValue(name, out var list) ? list : attributes[name] = []).Add(i);
            }
        }

        this.generalRules = [.. general];
        foreach (var (name, list) in elements)
        {
            this.elementRules[name] = [.. list.Concat(general).Distinct().Order()];
        }

        foreach (var (name, list) in attributes)
        {
            this.attributeRules[name] = [.. list.Concat(general).Distinct().Order()];
        }

        // the kinds of nodes any rule can match (null: any kind)
        var kinds = new HashSet<XdmNodeKind>();
        foreach (var rule in rules)
        {
            if (rule.Context.NodeKinds is not { } ruleKinds)
            {
                kinds = null;
                break;
            }

            kinds.UnionWith(ruleKinds);
        }

        this.NodeKinds = kinds;
    }

    public SchPattern Model { get; }

    public IReadOnlyList<CompiledLet> Lets { get; }

    public IReadOnlyList<CompiledRule> Rules { get; }

    /// <summary>The kinds of nodes a rule of the pattern can match; <c>null</c> when a rule can match any.</summary>
    public HashSet<XdmNodeKind>? NodeKinds { get; }

    /// <summary>The indexes of the rules that can match <paramref name="node"/>, in the order of the pattern.</summary>
    public int[] RulesFor(IXdmNode node)
    {
        if (node.Name is { } name)
        {
            if (node.Kind == XdmNodeKind.Element && this.elementRules.TryGetValue(name, out var rules))
            {
                return rules;
            }

            if (node.Kind == XdmNodeKind.Attribute && this.attributeRules.TryGetValue(name, out rules))
            {
                return rules;
            }
        }

        return this.generalRules;
    }
}
