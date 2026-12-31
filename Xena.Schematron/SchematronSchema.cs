using System.Xml;
using System.Xml.Linq;
using Xena.Schematron.Compiled;
using Xena.Schematron.Evaluation;
using Xena.Schematron.Model;
using Xena.Schematron.Parsing;
using Xena.XPath;
using Xena.XPath.Context;
using Xena.XPath.Fn;
using Xena.XPath.Pattern;
using Xena.XPath.Value;
using Xena.XPath.Xdm;

namespace Xena.Schematron;

/// <summary>
/// A schematron, loaded and compiled once; it validates any number of documents, from several threads at once.
/// <para>
/// It is evaluated directly on the XPath 3.1 engine Xena.XPath, the way the XSLT of the ISO skeleton evaluates it: every
/// pattern visits each node of the document in document order, and a node is checked by the first rule of the pattern whose
/// context (an XSLT pattern) matches it. The lets of the schema and of the phase are evaluated on the document node, those of
/// a pattern too, those of a rule on its node, each only when an expression uses it, so that a let whose value is an error
/// fails only what uses it. The <c>xsl:function</c>s of the schema are functions of the engine, their <c>xsl:key</c>s serve
/// <c>key()</c>, and <c>current()</c> is the node of the rule.
/// </para>
/// </summary>
public sealed class SchematronSchema
{
    private static readonly HashSet<string> QueryBindings = new(StringComparer.OrdinalIgnoreCase)
    {
        "xslt", "xslt2", "xslt3", "xpath", "xpath2", "xpath3", "xpath31",
    };

    private readonly SchSchema model;
    private readonly StaticContext staticContext;
    private readonly IReadOnlyList<CompiledLet> lets;
    private readonly Dictionary<string, IReadOnlyList<CompiledLet>> phaseLets = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<CompiledPattern> patterns;
    private readonly IReadOnlyList<CompiledLet> patternLets;

    private SchematronSchema(SchSchema model)
    {
        this.model = model;

        if (model.QueryBinding is { } binding && !QueryBindings.Contains(binding))
        {
            throw new SchematronException($"The query binding {binding} is not supported (xslt, xslt2, xslt3, xpath, xpath2, xpath3, xpath31).");
        }

        var library = FunctionLibrary.Default.CreateChild();

        // current() of XSLT: the node of the rule (in a rule context, the node being matched)
        library.Register(XdmConstants.NsFn, "current", "() as item()", FnContext.XsltCurrent, true);

        var keys = new XsltKeys();
        if (model.Keys.Count > 0)
        {
            library.Register(XdmConstants.NsFn, "key", "(xs:string, xs:anyAtomicType*) as node()*", keys.Key, true);
            library.Register(XdmConstants.NsFn, "key", "(xs:string, xs:anyAtomicType*, node()) as node()*", keys.Key, true);
        }

        var namespaces = NewStaticContext(model, library, []);
        // the lets of the schema, of the phases and of the patterns are global variables, as the ISO skeleton makes them
        var globalNames = model.Lets.Concat(model.Phases.SelectMany(p => p.Lets)).Concat(model.Patterns.SelectMany(p => p.Lets))
                               .Select(l => LetName(l.Name, namespaces)).Distinct().ToList();
        var allNames = globalNames
                       .Concat(model.Patterns.SelectMany(p => p.Lets.Concat(p.Rules.SelectMany(r => r.Lets))).Select(l => LetName(l.Name, namespaces)))
                       .Distinct()
                       .ToList();

        this.staticContext = NewStaticContext(model, library, allNames);

        RegisterFunctions(model, library, globalNames);

        foreach (var key in model.Keys)
        {
            keys.Add(
                LetName(key.Name, namespaces),
                CompilePattern(key.Match, $"the match of the xsl:key {key.Name}"),
                this.Compile(key.Use, $"the use of the xsl:key {key.Name}"));
        }

        library.Freeze();

        this.lets = this.CompileLets(model.Lets, "the schema");
        foreach (var phase in model.Phases)
        {
            foreach (var active in phase.ActivePatterns.Where(a => model.Patterns.All(p => p.Id != a)))
            {
                throw new SchematronException($"The phase {phase.Id} activates the pattern {active}, which the schema does not have.");
            }

            this.phaseLets[phase.Id] = this.CompileLets(phase.Lets, $"the phase {phase.Id}");
        }

        if (model.DefaultPhase is { } defaultPhase && defaultPhase != "#ALL" && model.Phases.All(p => p.Id != defaultPhase))
        {
            throw new SchematronException($"The default phase {defaultPhase} is not a phase of the schema.");
        }

        this.patterns = model.Patterns.Select(this.CompilePattern).ToList();
        this.patternLets = this.patterns.SelectMany(p => p.Lets).ToList();

        XsltPattern CompilePattern(string pattern, string what)
        {
            try
            {
                return XsltPatternParser.Parse(pattern, this.staticContext);
            }
            catch (XPathException ex)
            {
                throw new SchematronException($"{what} ({pattern}) does not compile: {ex.Message}", ex);
            }
        }
    }

    /// <summary>The title of the schema.</summary>
    public string? Title => this.model.Title;

    /// <summary>The <c>queryBinding</c> of the schema.</summary>
    public string? QueryBinding => this.model.QueryBinding;

    /// <summary>The <c>defaultPhase</c> of the schema.</summary>
    public string? DefaultPhase => this.model.DefaultPhase;

    /// <summary>The ids of the phases.</summary>
    public IReadOnlyList<string> Phases => this.model.Phases.Select(p => p.Id).ToList();

    /// <summary>The ids of the patterns in their order (<c>null</c> for a pattern without id).</summary>
    public IReadOnlyList<string?> Patterns => this.model.Patterns.Select(p => p.Id).ToList();

    /// <summary>The namespaces the schema declares (<c>ns</c>).</summary>
    public IReadOnlyList<(string Prefix, string Uri)> Namespaces => this.model.Namespaces;

    /// <summary>The ids of the asserts and reports, in the order of the schema (each once).</summary>
    public IReadOnlyList<string> AssertionIds => this.model.Patterns.SelectMany(p => p.Rules).SelectMany(r => r.Assertions)
                                                     .Select(a => a.Id).OfType<string>().Distinct().ToList();

    /// <summary>Loads a schematron. Its includes are relative to <see cref="SchematronLoadOptions.BaseUri"/> or the base URI of the document.</summary>
    /// <exception cref="SchematronException">The schematron can not be loaded or compiled.</exception>
    public static SchematronSchema Load(XDocument schematron, SchematronLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(schematron);
        return new SchematronSchema(SchematronParser.Parse(schematron, options ?? new SchematronLoadOptions()));
    }

    /// <summary>Loads a schematron from a stream.</summary>
    /// <exception cref="SchematronException">The schematron can not be loaded or compiled.</exception>
    public static SchematronSchema Load(Stream schematron, SchematronLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(schematron);
        return Load(ReadXml(() => XDocument.Load(schematron)), options);
    }

    /// <summary>Loads a schematron from a file; its includes are relative to the file.</summary>
    /// <exception cref="SchematronException">The schematron can not be loaded or compiled.</exception>
    public static SchematronSchema LoadFile(string path, SchematronLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        var full = Path.GetFullPath(path);
        options ??= new SchematronLoadOptions();
        options.BaseUri ??= new Uri(full);
        return Load(ReadXml(() => XDocument.Load(full, LoadOptions.SetBaseUri)), options);
    }

    /// <summary>Loads a schematron from its text.</summary>
    /// <exception cref="SchematronException">The schematron can not be loaded or compiled.</exception>
    public static SchematronSchema Parse(string schematron, SchematronLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(schematron);
        return Load(ReadXml(() => XDocument.Parse(schematron)), options);
    }

    private static XDocument ReadXml(Func<XDocument> read)
    {
        try
        {
            return read();
        }
        catch (XmlException ex)
        {
            throw new SchematronException($"The schematron is not well-formed XML: {ex.Message}", ex);
        }
    }

    /// <summary>Validates a document.</summary>
    /// <exception cref="ArgumentException">The phase is not a phase of the schema, or a parameter is not a let of it.</exception>
    /// <exception cref="InvalidOperationException">A pattern took more steps than <see cref="SchematronValidationOptions.MaxSteps"/>.</exception>
    /// <exception cref="OperationCanceledException">The validation was cancelled.</exception>
    public SchematronResult Validate(XDocument document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return this.ValidateAsync(XdmParser.Parse(document), options, cancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>Validates a document of Xena.XPath (the document node, or the element to validate as the root).</summary>
    /// <inheritdoc cref="Validate(XDocument, SchematronValidationOptions?, CancellationToken)"/>
    public SchematronResult Validate(IXdmNode document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        return this.ValidateAsync(document, options, cancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>Validates the XML of a stream; the failures carry their line numbers.</summary>
    /// <exception cref="XmlException">The XML is not well-formed.</exception>
    /// <inheritdoc cref="Validate(XDocument, SchematronValidationOptions?, CancellationToken)"/>
    public SchematronResult Validate(Stream document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return this.ValidateAsync(XdmParser.Parse(document, recordLocations: true), options, cancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>Validates a document.</summary>
    /// <inheritdoc cref="Validate(XDocument, SchematronValidationOptions?, CancellationToken)"/>
    public Task<SchematronResult> ValidateAsync(XDocument document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return this.ValidateAsync(XdmParser.Parse(document), options, cancellationToken);
    }

    /// <summary>Validates the XML of a stream; the failures carry their line numbers.</summary>
    /// <inheritdoc cref="Validate(Stream, SchematronValidationOptions?, CancellationToken)"/>
    public Task<SchematronResult> ValidateAsync(Stream document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return this.ValidateAsync(XdmParser.Parse(document, recordLocations: true), options, cancellationToken);
    }

    /// <summary>Validates a document of Xena.XPath. The patterns run on threads of their own; the task ends when all are done.</summary>
    /// <inheritdoc cref="Validate(XDocument, SchematronValidationOptions?, CancellationToken)"/>
    public async Task<SchematronResult> ValidateAsync(IXdmNode document, SchematronValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= new SchematronValidationOptions();

        var (phase, active, phaseLets) = this.ResolvePhase(options.Phase);
        var globals = this.lets.Concat(phaseLets).ToList();
        var patternGlobals = this.patternLets.Where(l => globals.All(g => !g.Name.Equals(l.Name))).ToList();

        var parameters = new Dictionary<XdmQName, XdmSequence>();
        foreach (var (name, value) in options.Parameters)
        {
            var qname = LetName(name, this.staticContext);
            if (globals.All(l => !l.Name.Equals(qname)))
            {
                throw new ArgumentException($"The parameter {name} is not a let of the schema or of the phase.", nameof(options));
            }

            parameters[qname] = value;
        }

        // the nodes the rules can match, in document order
        HashSet<XdmNodeKind>? kinds = [];
        foreach (var pattern in active)
        {
            if (pattern.NodeKinds is null)
            {
                kinds = null;
                break;
            }

            kinds.UnionWith(pattern.NodeKinds);
        }

        var nodes = new List<IXdmNode>();
        var includeAttributes = kinds is null || kinds.Contains(XdmNodeKind.Attribute);
        document.ForEachDescendantOrSelf(includeAttributes, node =>
        {
            if (kinds is null || kinds.Contains(node.Kind))
            {
                nodes.Add(node);
            }
        });

        var run = new Run(document, nodes, globals.Concat(patternGlobals).ToList(), parameters, options, options.CurrentDateTime ?? DateTimeOffset.Now);
        var failures = new List<SchematronFailure>?[active.Count];

        await DeepStackRunner.RunAsync(
            active.Count,
            options.MaxDegreeOfParallelism,
            options.ThreadStackSize,
            (index, stop) => failures[index] = this.ValidatePattern(active[index], run, stop),
            cancellationToken).ConfigureAwait(false);

        return new SchematronResult(
            this,
            phase,
            active.Select(p => p.Model.Id).ToList(),
            failures.Select(f => (IReadOnlyList<SchematronFailure>?)f ?? []).ToList());
    }

    private (string? Phase, IReadOnlyList<CompiledPattern> Active, IReadOnlyList<CompiledLet> Lets) ResolvePhase(string? asked)
    {
        var phaseId = string.IsNullOrWhiteSpace(asked) || asked == "#DEFAULT" ? this.model.DefaultPhase : asked.Trim();

        if (phaseId is null || phaseId == "#ALL")
        {
            return (null, this.patterns, []);
        }

        var phase = this.model.Phases.FirstOrDefault(p => p.Id == phaseId)
                    ?? throw new ArgumentException($"The schema has no phase {phaseId} (phases: {string.Join(", ", this.Phases)}).", "options");

        var active = this.patterns.Where(p => p.Model.Id is not null && phase.ActivePatterns.Contains(p.Model.Id)).ToList();
        return (phaseId, active, this.phaseLets[phaseId]);
    }

    private sealed record Run(
        IXdmNode Document,
        IReadOnlyList<IXdmNode> Nodes,
        IReadOnlyList<CompiledLet> Globals,
        IReadOnlyDictionary<XdmQName, XdmSequence> Parameters,
        SchematronValidationOptions Options,
        DateTimeOffset Now);

    // One pattern over the document, on its own run of the engine (a dynamic context belongs to one thread).
    private List<SchematronFailure>? ValidatePattern(CompiledPattern pattern, Run run, CancellationToken cancellationToken)
    {
        var root = new DynamicContext(this.staticContext);
        root.SetInterrupt(() => cancellationToken.IsCancellationRequested);
        root.SetCurrentDateTime(run.Now);
        if (run.Options.MaxSteps > 0)
        {
            root.SetMaxSteps(run.Options.MaxSteps);
        }

        var documentContext = root.WithFocusAndCurrentItem(run.Document);

        // the lets of the schema, of the phase and of the patterns are the global variables of the run, seen by the rules and by the functions,
        // each evaluated once, when first used
        var globals = new Dictionary<XdmQName, Lazy<XdmSequence>>();
        foreach (var let in run.Globals)
        {
            if (globals.ContainsKey(let.Name))
            {
                continue;
            }

            globals[let.Name] = run.Parameters.TryGetValue(let.Name, out var given)
                ? new Lazy<XdmSequence>(given)
                : new Lazy<XdmSequence>(() => let.Value.Evaluate(documentContext));
        }

        root.SetContextGlobalVariableResolver((_, name) => globals.TryGetValue(name, out var value)
            ? value.Value
            : throw new XPathException("XPDY0002", $"The variable ${name.LexicalName} has no value here."));

        List<SchematronFailure>? failures = null;

        try
        {
            var patternContext = BindLets(documentContext, pattern.Lets);

            foreach (var node in run.Nodes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (pattern.NodeKinds is { } kinds && !kinds.Contains(node.Kind))
                {
                    continue;
                }

                foreach (var index in pattern.RulesFor(node))
                {
                    var rule = pattern.Rules[index];
                    bool matches;

                    try
                    {
                        matches = rule.Context.CanMatch(node) && rule.Context.Matches(node, patternContext);
                    }
                    catch (Exception ex) when (IsEvaluationError(ex, run, cancellationToken))
                    {
                        // the context can not be matched: an error of each assert of the rule, never the end of the validation
                        foreach (var assertion in rule.Assertions)
                        {
                            (failures ??= []).Add(EvaluationError(pattern, rule, assertion, node, ex, SchematronParser.Collapse(assertion.Model.Content.Value)));
                        }

                        break;
                    }

                    if (!matches)
                    {
                        continue;
                    }

                    var ruleContext = BindLets(patternContext.WithFocusAndCurrentItem(node), rule.Lets);

                    foreach (var assertion in rule.Assertions)
                    {
                        try
                        {
                            if (assertion.Test.EvaluateEffectiveBooleanValue(ruleContext) == assertion.Model.IsReport)
                            {
                                (failures ??= []).Add(Failure(pattern, rule, assertion, node, ruleContext));
                            }
                        }
                        catch (Exception ex) when (IsEvaluationError(ex, run, cancellationToken))
                        {
                            (failures ??= []).Add(EvaluationError(pattern, rule, assertion, node, ex, assertion.Message.Render(ruleContext)));
                        }
                    }

                    // the first rule of a pattern that matches a node is the only one that checks it
                    break;
                }
            }
        }
        catch (XPathException ex) when (IsStepLimit(ex, run))
        {
            throw new InvalidOperationException($"The pattern {pattern.Model.Id} took more than {run.Options.MaxSteps} steps: {ex.Message}", ex);
        }
        catch (XPathException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        return failures;
    }

    private static bool IsEvaluationError(Exception error, Run run, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || error is OperationCanceledException)
        {
            return false;
        }

        return !(error is XPathException xpath && IsStepLimit(xpath, run));
    }

    // XPDY0130 is the step limit when one is set (the engine raises it too for a range or a string it will not build)
    private static bool IsStepLimit(XPathException error, Run run)
    {
        return error.Code == "XPDY0130" && run.Options.MaxSteps > 0 && error.Message.Contains("step limit", StringComparison.Ordinal);
    }

    private static SchematronFailure Failure(CompiledPattern pattern, CompiledRule rule, CompiledAssertion assertion, IXdmNode node, DynamicContext context)
    {
        var located = node;
        if ((assertion.Subject ?? rule.Subject) is { } subject)
        {
            try
            {
                located = subject.Evaluate(context).OfType<IXdmNode>().FirstOrDefault() ?? node;
            }
            catch (XPathException)
            {
                // the node of the rule
            }
        }

        var ruleLocation = NodePath.Of(node);
        return new SchematronFailure
        {
            Kind = assertion.Model.IsReport ? SchematronFailureKind.SuccessfulReport : SchematronFailureKind.FailedAssert,
            Id = assertion.Model.Id,
            Flag = assertion.Flag,
            Role = assertion.Role,
            Severity = assertion.Severity,
            Text = assertion.Message.Render(context),
            Test = assertion.Model.Test,
            Location = ReferenceEquals(located, node) ? ruleLocation : NodePath.Of(located),
            RuleLocation = ruleLocation,
            Line = located.Line,
            RuleContext = rule.Model.Context,
            RuleId = rule.Model.Id,
            PatternId = pattern.Model.Id,
            Diagnostics = assertion.Diagnostics.Select(d => new SchematronText(d.Id, d.Text.Render(context))).ToList(),
            Properties = assertion.Properties.Select(p => new SchematronText(p.Id, p.Text.Render(context), p.Role)).ToList(),
        };
    }

    private static SchematronFailure EvaluationError(CompiledPattern pattern, CompiledRule rule, CompiledAssertion assertion, IXdmNode node, Exception error, string text)
    {
        var location = NodePath.Of(node);
        return new SchematronFailure
        {
            Kind = SchematronFailureKind.EvaluationError,
            Id = assertion.Model.Id,
            Flag = assertion.Flag,
            Role = assertion.Role,
            Severity = SchematronSeverity.Fatal,
            Text = text,
            Test = assertion.Model.Test,
            Location = location,
            RuleLocation = location,
            Line = node.Line,
            RuleContext = rule.Model.Context,
            RuleId = rule.Model.Id,
            PatternId = pattern.Model.Id,
            Error = error.Message,
            ErrorCode = (error as XPathException)?.Code,
        };
    }

    private static DynamicContext BindLets(DynamicContext context, IReadOnlyList<CompiledLet> lets)
    {
        foreach (var let in lets)
        {
            // a let sees the focus and the lets before it, and is evaluated when it is first used
            var scope = context;
            context = context.WithLazyVariable(let.Name, () => let.Value.Evaluate(scope));
        }

        return context;
    }

    private static StaticContext NewStaticContext(SchSchema model, FunctionLibrary library, IEnumerable<XdmQName> variables)
    {
        var context = new StaticContext().SetFunctionLibrary(library);

        foreach (var (prefix, uri) in model.Namespaces)
        {
            try
            {
                context.DeclareNamespace(prefix, uri);
            }
            catch (XPathException ex)
            {
                throw new SchematronException($"The namespace {prefix} = {uri} can not be declared: {ex.Message}", ex);
            }
        }

        foreach (var variable in variables)
        {
            context.DeclareVariable(variable);
        }

        return context;
    }

    private static XdmQName LetName(string name, StaticContext context)
    {
        try
        {
            return name.Contains(':', StringComparison.Ordinal) ? context.ResolveQName(name) : new XdmQName(name);
        }
        catch (XPathException ex)
        {
            throw new SchematronException($"The name {name} is not a valid QName: {ex.Message}", ex);
        }
    }

    private CompiledXPath Compile(string expression, string what)
    {
        try
        {
            return XPathCompiler.Compile(expression, this.staticContext);
        }
        catch (XPathException ex)
        {
            throw new SchematronException($"{what} ({expression}) does not compile: {ex.Message}", ex);
        }
    }

    private IReadOnlyList<CompiledLet> CompileLets(IReadOnlyList<SchLet> lets, string where)
    {
        return lets.Select(l => new CompiledLet(LetName(l.Name, this.staticContext), this.Compile(l.Value, $"the let {l.Name} of {where}"))).ToList();
    }

    private CompiledPattern CompilePattern(SchPattern pattern)
    {
        var where = pattern.Id is null ? "a pattern" : $"the pattern {pattern.Id}";
        var rules = pattern.Rules.Select(r => this.CompileRule(r, where)).ToList();
        return new CompiledPattern(pattern, this.CompileLets(pattern.Lets, where), rules);
    }

    private CompiledRule CompileRule(SchRule rule, string pattern)
    {
        var where = $"the rule {rule.Context} of {pattern}";
        XsltPattern context;
        try
        {
            context = XsltPatternParser.Parse(rule.Context, this.staticContext);
        }
        catch (XPathException ex)
        {
            throw new SchematronException($"The context of {where} does not compile: {ex.Message}", ex);
        }

        var assertions = rule.Assertions.Select(a =>
        {
            var what = $"the {(a.IsReport ? "report" : "assert")} {a.Id ?? a.Test} of {where}";
            var flag = a.Flag ?? rule.Flag;
            var role = a.Role ?? rule.Role;

            return new CompiledAssertion(
                a,
                this.Compile(a.Test, $"The test of {what}"),
                new CompiledText(a.Content, this.staticContext, what),
                a.Subject is null ? null : this.Compile(a.Subject, $"The subject of {what}"),
                flag,
                role,
                SeverityOf(flag) ?? SeverityOf(role) ?? SchematronSeverity.Error,
                a.DiagnosticIds.Select(id => (id, new CompiledText(this.model.Diagnostics[id], this.staticContext, $"the diagnostic {id}"))).ToList(),
                a.PropertyIds.Select(id => (id, (string?)this.model.Properties[id].Attribute("role")?.Value, new CompiledText(this.model.Properties[id], this.staticContext, $"the property {id}"))).ToList());
        }).ToList();

        return new CompiledRule(
            rule,
            context,
            rule.Subject is null ? null : this.Compile(rule.Subject, $"The subject of {where}"),
            this.CompileLets(rule.Lets, where),
            assertions);
    }

    /// <summary>The severity a flag or a role names, <c>null</c> for one it does not.</summary>
    internal static SchematronSeverity? SeverityOf(string? flagOrRole)
    {
        return flagOrRole?.Trim().ToLowerInvariant() switch
        {
            "fatal" or "fatal_error" => SchematronSeverity.Fatal,
            "error" => SchematronSeverity.Error,
            "warning" or "warn" => SchematronSeverity.Warning,
            "info" or "information" or "informational" => SchematronSeverity.Information,
            _ => null,
        };
    }

    // The xsl:functions as functions of the library: all are registered before any body is compiled, so they may call one
    // another and themselves. A body sees its parameters and the global lets, never the focus nor the variables of its caller.
    private static void RegisterFunctions(SchSchema model, FunctionLibrary library, IReadOnlyList<XdmQName> globals)
    {
        var namespaces = NewStaticContext(model, library, []);
        var bodies = new List<(SchFunction Function, CompiledXPath?[] Body)>();

        foreach (var function in model.Functions)
        {
            XdmQName name;
            try
            {
                name = namespaces.ResolveQName(function.Name);
            }
            catch (XPathException ex)
            {
                throw new SchematronException($"The name of the xsl:function {function.Name} can not be resolved (declare its prefix with an ns): {ex.Message}", ex);
            }

            if (name.NamespaceUri.Length == 0)
            {
                throw new SchematronException($"The xsl:function {function.Name} has no namespace.");
            }

            foreach (var type in function.Parameters.Select(p => p.Type).Append(function.ResultType).OfType<string>())
            {
                // the library reads a signature with the standard prefixes only
                if (System.Text.RegularExpressions.Regex.IsMatch(type, @"(?<![\w.\-])(?!xs:)[\w.\-]+:[\w.\-]", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                {
                    throw new SchematronException($"The type {type} of the xsl:function {function.Name} is not supported (only types of the prefix xs).");
                }
            }

            var parameters = function.Parameters.Select(p => new XdmQName(p.Name)).ToArray();
            var body = new CompiledXPath?[1];
            var signature = "(" + string.Join(", ", function.Parameters.Select(p => p.Type ?? "item()*")) + ") as " + (function.ResultType ?? "item()*");

            try
            {
                library.Register(name.NamespaceUri, name.LocalName, signature, (context, arguments) =>
                {
                    var call = context.WithoutFocusAndVariables();
                    for (var i = 0; i < parameters.Length; i++)
                    {
                        call = call.WithVariable(parameters[i], arguments[i]);
                    }

                    return body[0]!.Evaluate(call);
                });
            }
            catch (XPathException ex)
            {
                throw new SchematronException($"The xsl:function {function.Name} can not be declared: {ex.Message}", ex);
            }

            bodies.Add((function, body));
        }

        foreach (var (function, body) in bodies)
        {
            var context = NewStaticContext(model, library, globals.Concat(function.Parameters.Select(p => new XdmQName(p.Name))).Distinct());
            var expression = XslFunctionTranslator.Converted(function.Body, function.ResultType);

            try
            {
                body[0] = XPathCompiler.Compile(expression, context);
            }
            catch (XPathException ex)
            {
                throw new SchematronException($"The body of the xsl:function {function.Name} does not compile: {ex.Message}", ex);
            }
        }
    }
}
