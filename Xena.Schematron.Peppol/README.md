# Xena.Schematron.Peppol

**Every public Peppol BIS 3 validation for .NET**, run by [Xena.Schematron](https://github.com/vrbyjimmy/Xena.Schematron).

The package embeds the official Schematron rules of OpenPeppol and CEN/TC 434, unchanged: EN 16931 (UBL and CII), Peppol BIS Billing 3.0 and Self-Billing 3.0, the Peppol business message envelope (SBDH), every post-award transaction (Order, Despatch Advice, Catalogue, Order Response, Punch Out, Order Agreement, Invoice Response, Order Change and Cancellation, Message Level Response), Logistics 1.3.1 and the pre-award (eTendering) transactions. Releases announced with a later start date are bundled too and used from that day.

```csharp
using System.Xml.Linq;
using Xena.Schematron.Peppol;

var result = PeppolValidator.Validate(XDocument.Load("invoice.xml"));
Console.WriteLine(result.IsValid);
foreach (var failure in result.Failures)
{
    Console.WriteLine($"{failure.Id} {failure.Severity} {failure.Location}: {failure.Text}");
}
```

`PeppolRules.All` lists the rule sets; `PeppolRules.Get(id)`, `PeppolRules.Find(customizationId)` and `PeppolRules.Detect(document)` choose one, and `PeppolRuleSet.Validate` runs it. Every rule set passes the official unit tests and examples of its release.

The EN 16931 rules are licensed by CEN under the EUPL 1.2 (LICENSE-EUPL-1.2.txt); the OpenPeppol rules state no licence and are bundled unchanged; the code is Apache 2.0. The NOTICE file names the source of each file.
