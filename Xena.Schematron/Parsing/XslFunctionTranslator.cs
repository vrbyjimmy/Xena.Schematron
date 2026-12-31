using System.Text;
using System.Xml.Linq;

namespace Xena.Schematron.Parsing;

/// <summary>
/// Turns the body of an <c>xsl:function</c> into one XPath 3.1 expression over its parameters, so that the XPath engine
/// evaluates it as an XSLT 2.0 / 3.0 processor would:
/// <list type="bullet">
/// <item><c>xsl:variable</c> becomes <c>let $name := … return</c>, its value converted to its type <c>as</c> by the function
/// conversion rules, as XSLT converts it;</item>
/// <item><c>xsl:sequence</c> and <c>xsl:value-of</c> are their <c>select</c> (or content), <c>xsl:if</c> and <c>xsl:choose</c>
/// conditionals, <c>xsl:text</c> and literal text a string, and the instructions of a sequence constructor the items of one
/// sequence; a text node they would make is an <c>xs:untypedAtomic</c> of its value, converted to the declared type as a
/// text node is;</item>
/// <item>the temporary tree of an <c>xsl:variable</c> with content and no <c>as</c> is its string value (an
/// <c>xs:untypedAtomic</c>): the schematron rules use such variables as strings, and a path into one fails when evaluated.</item>
/// </list>
/// Any other instruction is refused with a <see cref="SchematronException"/>: a schematron that uses one fails to load rather
/// than being evaluated wrongly.
/// </summary>
internal static class XslFunctionTranslator
{
    /// <summary>The namespace of XSLT.</summary>
    public static readonly XNamespace Xsl = "http://www.w3.org/1999/XSL/Transform";

    /// <summary>The XPath expression of the body of <paramref name="function"/> (its instructions after the <c>xsl:param</c>s).</summary>
    public static string Translate(XElement function)
    {
        ArgumentNullException.ThrowIfNull(function);

        var name = (string?)function.Attribute("name") ?? "?";
        var instructions = Instructions(function, name).Where(n => !(n is XElement e && IsXsl(e, "param"))).ToList();

        return Sequence(instructions, 0, name);
    }

    private static bool IsXsl(XElement element, string localName)
    {
        return element.Name.Namespace == Xsl && element.Name.LocalName == localName;
    }

    // The nodes of a sequence constructor: elements and literal text (whitespace-only text is stripped from a stylesheet).
    private static List<XNode> Instructions(XElement parent, string function)
    {
        return parent.Nodes()
                     .Where(n => n is XElement || (n is XText t && !string.IsNullOrWhiteSpace(t.Value)))
                     .ToList();
    }

    // The instructions from index on: a variable scopes over the instructions after it, the others are items of one sequence.
    private static string Sequence(List<XNode> instructions, int index, string function)
    {
        if (index >= instructions.Count)
        {
            return "()";
        }

        if (instructions[index] is XElement variable && IsXsl(variable, "variable"))
        {
            var name = ((string?)variable.Attribute("name") ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                throw Error("an xsl:variable without a name", function);
            }

            var value = Converted(VariableValue(variable, function), (string?)variable.Attribute("as"));

            return $"let ${name} := ({value}) return ({Sequence(instructions, index + 1, function)})";
        }

        var item = Instruction(instructions[index], function);

        return index + 1 >= instructions.Count ? item : $"({item}, {Sequence(instructions, index + 1, function)})";
    }

    private static string Instruction(XNode node, string function)
    {
        if (node is XText text)
        {
            return TextNode(StringLiteral(text.Value));
        }

        var instruction = (XElement)node;

        if (instruction.Name.Namespace != Xsl)
        {
            throw Error($"the literal result element {instruction.Name.LocalName}", function);
        }

        switch (instruction.Name.LocalName)
        {
            case "sequence":
                return $"({SelectOrContent(instruction, function)})";

            case "value-of":
            {
                // a text node of the string values, joined by the separator (a space by default for select, nothing for content)
                var separator = (string?)instruction.Attribute("separator") ?? (instruction.Attribute("select") is null ? string.Empty : " ");
                return TextNode($"string-join(for $item in ({SelectOrContent(instruction, function)}) return string($item), {StringLiteral(separator)})");
            }

            case "text":
                return TextNode(StringLiteral(instruction.Value));

            case "if":
                return $"(if ({Test(instruction, function)}) then ({Sequence(Instructions(instruction, function), 0, function)}) else ())";

            case "choose":
            {
                var result = new StringBuilder("(");
                foreach (var branch in instruction.Elements())
                {
                    if (IsXsl(branch, "when"))
                    {
                        result.Append("if (").Append(Test(branch, function)).Append(") then (")
                              .Append(Sequence(Instructions(branch, function), 0, function)).Append(") else ");
                    }
                    else if (IsXsl(branch, "otherwise"))
                    {
                        return result.Append('(').Append(Sequence(Instructions(branch, function), 0, function)).Append("))").ToString();
                    }
                    else
                    {
                        throw Error($"the instruction {branch.Name.LocalName} in xsl:choose", function);
                    }
                }

                return result.Append("())").ToString();
            }

            default:
                throw Error($"the instruction xsl:{instruction.Name.LocalName}", function);
        }
    }

    // The value of an xsl:variable: its select, its content, or nothing (a zero-length string).
    private static string VariableValue(XElement variable, string function)
    {
        var select = ((string?)variable.Attribute("select"))?.Trim();
        if (!string.IsNullOrEmpty(select))
        {
            return select;
        }

        var content = Instructions(variable, function);
        if (content.Count == 0)
        {
            return variable.Attribute("as") is null ? "''" : "()";
        }

        // Content of text only (xsl:value-of, xsl:text, literal text) is one text node: its pieces joined by nothing.
        if (variable.Attribute("as") is null && content.All(IsText))
        {
            return "xs:untypedAtomic(" + string.Join(" || ", content.Select(n => $"string({Instruction(n, function)})")) + ")";
        }

        var value = Sequence(content, 0, function);

        // Without "as" XSLT builds a temporary tree of the content: its value here is the string of that tree, adjacent
        // atomic values joined by a space, nodes by nothing.
        return variable.Attribute("as") is not null
            ? value
            : "let $items := (" + value + ") return xs:untypedAtomic(string-join(for $i in 1 to count($items) return "
              + "(if ($i gt 1 and not($items[$i] instance of node()) and not($items[$i - 1] instance of node())) then ' ' else '') "
              + "|| string($items[$i]), ''))";
    }

    // A text node that XSLT would make: its value is untyped, so that it converts to the type the result is declared as.
    private static string TextNode(string value)
    {
        return $"xs:untypedAtomic({value})";
    }

    private static bool IsText(XNode node)
    {
        return node is XText || (node is XElement e && e.Name.Namespace == Xsl && e.Name.LocalName is "value-of" or "text");
    }

    /// <summary>
    /// <paramref name="value"/> converted to <paramref name="type"/> by the function conversion rules (as XSLT converts the
    /// value of a variable or the result of a function), <paramref name="value"/> itself when no type is given.
    /// </summary>
    public static string Converted(string value, string? type)
    {
        type = type?.Trim();
        return string.IsNullOrEmpty(type) ? value : $"(function($value as {type}) as {type} {{ $value }})(({value}))";
    }

    private static string SelectOrContent(XElement instruction, string function)
    {
        var select = ((string?)instruction.Attribute("select"))?.Trim();
        if (!string.IsNullOrEmpty(select))
        {
            return select;
        }

        return Sequence(Instructions(instruction, function), 0, function);
    }

    private static string Test(XElement instruction, string function)
    {
        var test = ((string?)instruction.Attribute("test"))?.Trim();
        return string.IsNullOrEmpty(test) ? throw Error($"an xsl:{instruction.Name.LocalName} without a test", function) : test;
    }

    private static string StringLiteral(string text)
    {
        return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    private static SchematronException Error(string what, string function)
    {
        return new SchematronException(
            $"The xsl:function {function} uses {what}, which is not supported (only xsl:param, xsl:variable, xsl:sequence, xsl:value-of, xsl:text, xsl:if and xsl:choose).");
    }
}
