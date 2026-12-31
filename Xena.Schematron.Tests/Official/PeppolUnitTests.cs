using Xena.Schematron.Peppol;

namespace Xena.Schematron.Tests.Official;

/// <summary>
/// Acceptance: every bundled rule set judges the official unit tests of its publisher as the publisher's own validator does
/// (CEN EN 16931 test/Invoice-unit-UBL…, Peppol rules/unit-*).
/// </summary>
[TestClass]
public sealed class PeppolUnitTests
{
    public static IEnumerable<object[]> Sets()
    {
        yield return ["en16931-ubl-1.3.16", "Cen1316", "test/Invoice-unit-UBL;test/CreditNote-unit-UBL"];
        yield return ["en16931-ubl-1.3.17", "Cen1317", "test/Invoice-unit-UBL;test/CreditNote-unit-UBL"];
        yield return ["billing-3.0.22", "Billing3022", "rules/unit-UBL-PEPPOL;rules/unit-UBL-DE;rules/unit-UBL-DK;rules/unit-UBL-GR;rules/unit-UBL-IT;rules/unit-UBL-NL;rules/unit-UBL-NO;rules/unit-UBL-SE"];
        yield return ["billing-3.1.0", "Billing310", "rules/unit-UBL-PEPPOL;rules/unit-UBL-DE;rules/unit-UBL-DK;rules/unit-UBL-GR;rules/unit-UBL-IT;rules/unit-UBL-NL;rules/unit-UBL-NO;rules/unit-UBL-SE;rules/unit-UBL-SK"];
        yield return ["envelope-3.1.0", "Billing310", "rules/unit-SBDH"];
        yield return ["self-billing-3.1.0", "SelfBilling310", "rules/unit-UBL-PEPPOL-SB"];
        yield return ["post-award", "PostAward", "rules/unit-catalogue;rules/unit-common;rules/unit-despatch-advice;rules/unit-invoice-response;rules/unit-order;rules/unit-order-agreement;rules/unit-order-cancellation;rules/unit-order-change;rules/unit-order-response;rules/unit-order-response-advanced;rules/unit-punch-out"];
        yield return ["logistics", "Logistics", "rules/unit-advanced-despatch-advice;rules/unit-application-response;rules/unit-common;rules/unit-receipt-advice;rules/unit-transport-execution-plan;rules/unit-transport-execution-plan-request;rules/unit-transportation-status;rules/unit-transportation-status-request;rules/unit-waybill;rules/unit-weight-statement"];
    }

    [TestMethod]
    [DynamicData(nameof(Sets))]
    public async Task TheRuleSetJudgesItsOfficialUnitTests(string ruleSet, string source, string folders)
    {
        var root = await OfficialSources.GetAsync(Source(source));
        var files = VefaTestSets.FilesIn(root, folders.Split(';').Where(f => Directory.Exists(Path.Combine(root, f))).ToArray());
        Assert.IsNotEmpty(files, $"no test sets in {root}");

        var cases = 0;
        var wrong = new List<string>();
        foreach (var group in files.GroupBy(ConfigurationOf))
        {
            var schemas = SchemasOf(ruleSet, group.Key);
            if (schemas is null)
            {
                continue;
            }

            var (n, w) = VefaTestSets.Run(group.ToList(), schemas);
            cases += n;
            wrong.AddRange(w);
        }

        Assert.IsGreaterThan(0, cases);
        Assert.IsEmpty(wrong, VefaTestSets.Message(ruleSet, cases, wrong));
    }

    internal static OfficialSources.Source Source(string name)
    {
        return (OfficialSources.Source)typeof(OfficialSources).GetField(name)!.GetValue(null)!;
    }

    private static string ConfigurationOf(string file)
    {
        return (string?)System.Xml.Linq.XDocument.Load(file).Root!.Attribute("configuration") ?? string.Empty;
    }

    // The schemas a configuration of the publisher names: the rule set itself, or for the post-award and logistics test sets the
    // rule set of the transaction of the configuration (peppolbis-t01-base-3.0, peppolbis-T120-base-1.1).
    private static IReadOnlyList<SchematronSchema>? SchemasOf(string ruleSet, string configuration)
    {
        if (ruleSet is "post-award" or "logistics")
        {
            var match = System.Text.RegularExpressions.Regex.Match(configuration, @"peppolbis-(t\d+)-", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return null;
            }

            var transaction = match.Groups[1].Value.ToUpperInvariant();
            return PeppolRules.All.Single(r => r.Area.ToString() == (ruleSet == "post-award" ? "PostAward" : "Logistics") && r.Transaction == transaction).Schemas;
        }

        var set = PeppolRules.Get(ruleSet);

        // the CEN test sets run against the CEN rules only
        if (configuration.StartsWith("tc434", StringComparison.Ordinal) && set.Area != PeppolArea.EN16931)
        {
            return set.Schemas.Take(1).ToList();
        }

        return set.Schemas;
    }
}
