using System.Globalization;
using System.Text;
using Xena.XPath.Xdm;

namespace Xena.Schematron.Evaluation;

/// <summary>The path of a node for <see cref="SchematronFailure.Location"/>: <c>/Invoice[1]/cac:InvoiceLine[2]/@schemeID</c>.</summary>
internal static class NodePath
{
    public static string Of(IXdmNode node)
    {
        var steps = new List<string>();

        for (var current = node; current is not null && current.Kind != XdmNodeKind.Document; current = current.Parent)
        {
            steps.Add(Step(current));
        }

        if (steps.Count == 0)
        {
            return "/";
        }

        steps.Reverse();
        return "/" + string.Join("/", steps);
    }

    private static string Step(IXdmNode node)
    {
        var name = node.Name;
        var lexical = name is null ? string.Empty : name.LexicalName;

        switch (node.Kind)
        {
            case XdmNodeKind.Attribute:
                return "@" + lexical;
            case XdmNodeKind.Element:
                return lexical + "[" + Position(node, n => n.Kind == XdmNodeKind.Element && name!.Equals(n.Name)).ToString(CultureInfo.InvariantCulture) + "]";
            case XdmNodeKind.Text:
                return "text()[" + Position(node, n => n.Kind == XdmNodeKind.Text).ToString(CultureInfo.InvariantCulture) + "]";
            case XdmNodeKind.Comment:
                return "comment()[" + Position(node, n => n.Kind == XdmNodeKind.Comment).ToString(CultureInfo.InvariantCulture) + "]";
            case XdmNodeKind.ProcessingInstruction:
                return "processing-instruction(" + lexical + ")[" + Position(node, n => n.Kind == XdmNodeKind.ProcessingInstruction && Equals(name, n.Name)).ToString(CultureInfo.InvariantCulture) + "]";
            default:
                return new StringBuilder(node.Kind.ToString()).Append("()").ToString();
        }
    }

    private static int Position(IXdmNode node, Func<IXdmNode, bool> same)
    {
        if (node.Parent is not { } parent)
        {
            return 1;
        }

        var position = 1;
        foreach (var sibling in parent.GetAllChildren())
        {
            if (ReferenceEquals(sibling, node))
            {
                break;
            }

            if (same(sibling))
            {
                position++;
            }
        }

        return position;
    }
}
