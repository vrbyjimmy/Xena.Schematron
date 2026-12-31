[![License: Apache 2.0](https://img.shields.io/badge/license-Apache--2.0-blue)](https://www.apache.org/licenses/LICENSE-2.0) [![NuGet: Xena.Schematron](https://img.shields.io/nuget/v/Xena.Schematron?label=Xena.Schematron)](https://www.nuget.org/packages/Xena.Schematron) [![NuGet: Xena.Schematron.Peppol](https://img.shields.io/nuget/v/Xena.Schematron.Peppol?label=Xena.Schematron.Peppol)](https://www.nuget.org/packages/Xena.Schematron.Peppol)

# Xena.Schematron

**ISO Schematron validation for .NET, with every public Peppol BIS 3 rule set built in.**

Xena.Schematron runs ISO Schematron schemas (query binding `xslt2`, `xslt3`, `xpath2`, `xpath3`, `xpath31`) directly on [Xena.XPath](https://github.com/vrbyjimmy/Xena.XPath), a native XPath 3.1 engine. There is no XSLT compilation step: a schema is loaded once and validates any number of documents, from several threads at once.

The companion package **Xena.Schematron.Peppol** bundles the official validation artefacts of OpenPeppol and of CEN/TC 434 (EN 16931), picks the right rule set for a document and validates it, including the Peppol business message envelope.

---

## Key features

*   **ISO Schematron 2016:** patterns, rules, asserts and reports, phases, `let` at every level, abstract rules (`extends`), abstract patterns with parameters, `include` and `extends href`, diagnostics, properties, `subject`, `role`, `flag` and `value-of` / `name` in messages. Schematron 1.5 schemas load too.
*   **The XSLT parts real schemas use:** `xsl:function` (translated to XPath 3.1), `xsl:key` with `key()`, and `current()`.
*   **SVRL:** every result can be written as Schematron Validation Report Language.
*   **Safe for untrusted input:** no external access unless you allow it (includes are resolved from local files only by default), an optional step limit (`MaxSteps`) and cancellation bound the work of a schema or a document.
*   **Fast:** patterns run in parallel on threads with a large stack, rules are indexed by the names they can match, and the results keep the order of the schema.
*   **Peppol BIS 3, all of it:** Billing, Self-Billing, the envelope, every post-award, logistics and pre-award transaction, and EN 16931 for UBL and CII. See [Peppol](#peppol).
*   **Checked against the official unit tests** of CEN and OpenPeppol, see [Conformance](#conformance).

---

## Installation

Xena.Schematron needs .NET 11.

```bash
dotnet add package Xena.Schematron --version 1.0.0
dotnet add package Xena.Schematron.Peppol --version 1.0.0   # the Peppol and EN 16931 rules
```

## Quick start

```csharp
using System.Xml.Linq;
using Xena.Schematron;

var schema = SchematronSchema.Parse("""
    <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
      <pattern>
        <rule context="order">
          <assert id="R1" test="sum(line/@amount) = @total" flag="error">
            The total <value-of select="@total"/> is not the sum of the lines.
          </assert>
        </rule>
      </pattern>
    </schema>
    """);

var result = schema.Validate(XDocument.Parse("<order total='10'><line amount='4'/><line amount='5'/></order>"));

Console.WriteLine(result.IsValid);            // False
foreach (var failure in result.Failures)
{
    Console.WriteLine($"{failure.Id} {failure.Severity} {failure.Location}: {failure.Text}");
    // R1 Error /order[1]: The total 10 is not the sum of the lines.
}

string svrl = result.ToSvrl().ToString();
```

`SchematronSchema.LoadFile(path)` loads a schema with its includes; `Validate` and `ValidateAsync` take an `XDocument`, a `Stream` or an `IXdmNode` of Xena.XPath.

### Options

| Option | Meaning |
| :--- | :--- |
| `SchematronValidationOptions.Phase` | The phase to run; the schema's `defaultPhase` (or `#ALL`) when not set. |
| `Parameters` | Values for the schema's or phase's global `let`s, as external parameters. |
| `MaxSteps` | Stops the validation (`InvalidOperationException`) after so many evaluation steps of one pattern; 0 = no limit. |
| `MaxDegreeOfParallelism` | How many patterns run at once. |
| `CurrentDateTime` | The value of `current-dateTime()` and friends, for repeatable results. |
| `SchematronLoadOptions.IncludeResolver` | Where `include` and `extends href` are read from; local files only by default. |

An error raised while evaluating one assert (a wrong type, say) does not stop the validation: it becomes a failure of kind `EvaluationError`, so that one broken rule never hides the others.

---

## Peppol

```csharp
using System.Xml.Linq;
using Xena.Schematron.Peppol;

var invoice = XDocument.Load("invoice.xml");      // a UBL invoice, a CII invoice, an order, an SBD envelope...
var result = PeppolValidator.Validate(invoice);   // detects the rule set by the customization id and the root

foreach (var set in result.RuleSets)
{
    Console.WriteLine($"{set.RuleSet.Id}: {set.Result.Failures.Count} failures");
}
Console.WriteLine(result.IsValid);
```

`PeppolValidator` takes the rule set in force on a day (`on`, today by default): when OpenPeppol has published a release with a later start date, documents are validated by the current one until that day. A Standard Business Document is checked with the envelope rules first and then its payload by its own rule set. To choose a rule set yourself, use `PeppolRules.All`, `PeppolRules.Get("billing-3.1.0")` or `PeppolRules.Find(customizationId)` and call `Validate` on it.

| Area | Rule sets | Versions |
| :--- | :--- | :--- |
| EN 16931 (CEN/TC 434), UBL and CII | 4 | 1.3.16, 1.3.17 |
| Peppol BIS Billing 3.0 (with EN 16931) | 2 | 3.0.22 (from 17 Aug 2026), 3.1.0 (from 22 Feb 2027) |
| Peppol BIS Self-Billing 3.0 | 2 | 3.0.2, 3.1.0 |
| Peppol Business Message Envelope (SBDH) | 2 | 3.0.22, 3.1.0 |
| Post-award (Order, Despatch Advice, Catalogue, Order Response, Punch Out, Order Agreement, Invoice Response, Order Change and Cancellation, Message Level Response…) | 12 | 3.0.17 |
| Logistics (Advanced Despatch Advice, Weight Statement, Transport Execution Plan, Waybill, Transportation Status, Receipt Advice) | 9 | 1.3.1 |
| Pre-award (eTendering, Search and Publish Notice, Awarding, Qualification, Pre-Award Catalogue…) | 26 | December 2026 release |

The rule files are embedded unchanged as OpenPeppol and CEN publish them; [NOTICE](NOTICE) says where each comes from.

---

## Conformance

The tests download the official test material of each pinned release and run it:

*   the unit tests of CEN EN 16931 (UBL and CII, 1.3.16 and 1.3.17) and of OpenPeppol Billing 3.0.22 and 3.1.0, the envelope, Self-Billing 3.1.0, post-award (630 cases) and logistics: every expected `success`, `error` and `warning` matches;
*   every example document that OpenPeppol and CEN publish with these releases is valid (one known error of a published logistics example is asserted as such);
*   the modular CEN schemas (includes and abstract rules) give the same results as their preprocessed versions.

Set `XENA_SCHEMATRON_SOURCES` to a folder to keep the downloads elsewhere than the local application data.

## Building

```bash
dotnet build -c Release
dotnet test -c Release
```

The Release build also creates the NuGet packages in `Xena.Schematron/bin/Release` and `Xena.Schematron.Peppol/bin/Release`. The first test run downloads the official test material (about 60 MB) into the local cache folder.

## Licence

Xena.Schematron is licensed under the [Apache License 2.0](LICENSE). The EN 16931 rules bundled in Xena.Schematron.Peppol are licensed by CEN under the EUPL 1.2; the OpenPeppol rules are bundled unchanged. See [NOTICE](NOTICE).
