using System.Xml.Linq;
using Xena.Schematron.Peppol;

namespace Xena.Schematron.Tests.Official;

/// <summary>
/// Acceptance: the official examples of every Peppol specification (the example packages of docs.peppol.eu and the examples
/// of the rule repositories) are found the right rule set by <see cref="PeppolRules.Detect"/> and pass it without an error.
/// </summary>
[TestClass]
public sealed class PeppolExampleTests
{
    // The day of the examples: the releases mandatory today.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    [TestMethod]
    [DataRow("poacc/billing/3.0/files/BIS-Billing3-Examples.zip", 5)]
    [DataRow("poacc/self-billing/3.0/files/BIS-SelfBilling-Examples.zip", 2)]
    [DataRow("poacc/upgrade-3/files/PEPPOLBIS-Examples.zip", 30)]
    [DataRow("logistics/files/Examples.zip", 10)]
    [DataRow("pracc/files/Examples.zip", 20)]
    public async Task ThePublishedExamplesAreValid(string package, int atLeast)
    {
        var folder = await OfficialSources.GetZipAsync(package);
        var (count, wrong) = Validate(Directory.GetFiles(folder, "*.xml", SearchOption.AllDirectories));

        Assert.IsGreaterThanOrEqualTo(atLeast, count, $"only {count} examples found a rule set");
        Assert.IsEmpty(wrong, VefaTestSets.Message(package, count, wrong));
    }

    [TestMethod]
    [DataRow("Billing310", "rules/examples", 5, false)]
    [DataRow("Cen1317", "ubl/examples", 5, true)]
    [DataRow("Cen1317", "cii/examples", 5, true)]
    [DataRow("PostAward", "rules/examples", 10, false)]
    public async Task TheExamplesOfTheRepositoriesAreValid(string source, string path, int atLeast, bool en16931Only)
    {
        var root = await OfficialSources.GetAsync(PeppolUnitTests.Source(source));
        var (count, wrong) = Validate(Directory.GetFiles(Path.Combine(root, path), "*.xml", SearchOption.AllDirectories), en16931Only);

        Assert.IsGreaterThanOrEqualTo(atLeast, count, $"only {count} examples found a rule set");
        Assert.IsEmpty(wrong, VefaTestSets.Message(path, count, wrong));
    }

    // Official examples that break a rule of their own release, with the rule they break: the test checks that they still do,
    // so that a change of the engine that hides it, or a fix upstream, is noticed.
    private static readonly Dictionary<string, string> KnownErrors = new(StringComparer.Ordinal)
    {
        // type S (a received shipment) with a status on the referred despatch advice, which R023 forbids
        ["ReceiptAdvice_Example_Full.xml"] = "PEPPOL-T128-R023",
    };

    // The examples of the CEN repository are EN 16931 examples: validated against the EN 16931 rules only, even those that
    // name a Peppol specification.
    private static (int Count, List<string> Wrong) Validate(IEnumerable<string> files, bool en16931Only = false)
    {
        var wrong = new List<string>();
        var count = 0;

        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            XDocument document;
            try
            {
                document = XDocument.Load(file);
            }
            catch (System.Xml.XmlException)
            {
                continue;
            }

            var payload = PeppolRules.IsEnvelope(document) ? new XDocument(new XElement(document.Root!.Elements().Last())) : document;
            var ruleSet = PeppolRules.Detect(payload, Today);
            if (ruleSet is null)
            {
                continue;
            }

            if (en16931Only)
            {
                ruleSet = PeppolRules.All.Last(r => r.Area == PeppolArea.EN16931 && r.Transaction == (document.Root!.Name.LocalName == "CrossIndustryInvoice" ? "CII" : "UBL"));
            }

            count++;
            var result = en16931Only ? ruleSet.Validate(document) : PeppolValidator.Validate(document, Today);
            var name = Path.GetFileName(file);
            var errors = result.Errors.ToList();

            if (KnownErrors.TryGetValue(name, out var known))
            {
                if (!errors.Any(e => e.Id == known))
                {
                    wrong.Add($"{name}: the known error {known} is gone");
                }

                errors.RemoveAll(e => e.Id == known);
            }

            foreach (var error in errors)
            {
                wrong.Add($"{name} ({string.Join(", ", result.RuleSets.Select(r => r.RuleSet.Id))}): {error}");
            }
        }

        return (count, wrong);
    }
}
