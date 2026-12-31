using System.Xml.Linq;

namespace Xena.Schematron.Model;

/// <summary>A schematron as parsed: includes, abstract patterns and abstract rules expanded.</summary>
internal sealed record SchSchema(
    string? Title,
    string? QueryBinding,
    string? DefaultPhase,
    IReadOnlyList<(string Prefix, string Uri)> Namespaces,
    IReadOnlyList<SchLet> Lets,
    IReadOnlyList<SchPhase> Phases,
    IReadOnlyList<SchPattern> Patterns,
    IReadOnlyDictionary<string, XElement> Diagnostics,
    IReadOnlyDictionary<string, XElement> Properties,
    IReadOnlyList<SchFunction> Functions,
    IReadOnlyList<SchKey> Keys);
