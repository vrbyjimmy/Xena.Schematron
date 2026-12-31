using System.Xml.Linq;

namespace Xena.Schematron.Tests.Engine;

/// <summary>Helpers of the engine tests: a schema of a body, a validation of a document text.</summary>
internal static class Sch
{
    public const string Iso = "http://purl.oclc.org/dsdl/schematron";

    public static SchematronSchema Of(string body, string attributes = "queryBinding=\"xslt2\"")
    {
        return SchematronSchema.Parse($"<schema xmlns=\"{Iso}\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" {attributes}>{body}</schema>");
    }

    public static SchematronResult Validate(this SchematronSchema schema, string xml, SchematronValidationOptions? options = null)
    {
        return schema.Validate(XDocument.Parse(xml), options);
    }

    public static string Ids(this SchematronResult result)
    {
        return string.Join(" ", result.Failures.Select(f => f.Id));
    }
}
