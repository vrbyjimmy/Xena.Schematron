using Xena.Schematron.Model;
using Xena.XPath;
using Xena.XPath.Pattern;

namespace Xena.Schematron.Compiled;

/// <summary>A rule compiled: its context an XSLT pattern.</summary>
internal sealed record CompiledRule(SchRule Model, XsltPattern Context, CompiledXPath? Subject, IReadOnlyList<CompiledLet> Lets, IReadOnlyList<CompiledAssertion> Assertions);
