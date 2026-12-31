using System.Xml.Linq;

namespace Xena.Schematron;

/// <summary>Options of loading a schematron (<see cref="SchematronSchema.Load(XDocument, SchematronLoadOptions?)"/>).</summary>
public sealed class SchematronLoadOptions
{
    /// <summary>
    /// The URI the <c>href</c> of an <c>include</c> or <c>extends</c> is relative to. Default: the base URI of the document,
    /// or the path of the file it was loaded from.
    /// </summary>
    public Uri? BaseUri { get; set; }

    /// <summary>
    /// Loads the document an <c>include</c> or <c>extends</c> names (its absolute URI without the fragment). Default: local
    /// files only (<c>file:</c> URIs); any other URI is an error, so that loading a schematron never reaches the network
    /// unless you allow it here.
    /// </summary>
    public Func<Uri, XDocument>? IncludeResolver { get; set; }
}
