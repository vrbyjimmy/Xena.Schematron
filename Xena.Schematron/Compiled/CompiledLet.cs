using Xena.XPath;
using Xena.XPath.Xdm;

namespace Xena.Schematron.Compiled;

/// <summary>A <c>let</c> compiled.</summary>
internal sealed record CompiledLet(XdmQName Name, CompiledXPath Value);
