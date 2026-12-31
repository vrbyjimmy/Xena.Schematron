using System.Xml.Linq;

namespace Xena.Schematron.Parsing;

/// <summary>The namespaces of a schematron.</summary>
internal static class SchematronNames
{
    /// <summary>ISO Schematron (ISO/IEC 19757-3).</summary>
    public static readonly XNamespace Iso = "http://purl.oclc.org/dsdl/schematron";

    /// <summary>Schematron 1.5, read as ISO Schematron.</summary>
    public static readonly XNamespace Schematron15 = "http://www.ascc.net/xml/schematron";

    /// <summary>Whether <paramref name="element"/> is the schematron element <paramref name="localName"/>.</summary>
    public static bool Is(XElement element, string localName)
    {
        return element.Name.LocalName == localName && IsSchematron(element.Name.Namespace);
    }

    /// <summary>Whether <paramref name="ns"/> is a namespace of schematron.</summary>
    public static bool IsSchematron(XNamespace ns)
    {
        return ns == Iso || ns == Schematron15;
    }
}
