using System.Xml.Linq;
using Xena.Schematron.Peppol;

namespace Xena.Schematron.Tests.Official;

/// <summary>
/// The engine against official sources beyond the bundled rule sets: the modular CEN sources (includes and abstract
/// patterns) judge exactly as their preprocessed form, and the Peppol CII rules of the repository judge their unit tests.
/// </summary>
[TestClass]
public sealed class EngineConformanceTests
{
    [TestMethod]
    [DataRow("ubl/schematron/EN16931-UBL-validation.sch", "ubl/schematron/preprocessed/EN16931-UBL-validation-preprocessed.sch", "test/Invoice-unit-UBL;test/CreditNote-unit-UBL;ubl/examples")]
    [DataRow("cii/schematron/EN16931-CII-validation.sch", "cii/schematron/preprocessed/EN16931-CII-validation-preprocessed.sch", "test/cii;cii/examples")]
    public async Task TheModularCenSourcesJudgeAsTheirPreprocessedForm(string modular, string preprocessed, string folders)
    {
        var root = await OfficialSources.GetAsync(OfficialSources.Cen1317);
        var modularSchema = SchematronSchema.LoadFile(Path.Combine(root, modular));
        var preprocessedSchema = SchematronSchema.LoadFile(Path.Combine(root, preprocessed));

        Assert.IsGreaterThan(100, modularSchema.AssertionIds.Count);
        CollectionAssert.AreEquivalent(preprocessedSchema.AssertionIds.ToList(), modularSchema.AssertionIds.ToList());

        var documents = 0;
        var wrong = new List<string>();
        foreach (var file in folders.Split(';').SelectMany(f => Directory.GetFiles(Path.Combine(root, f), "*.xml")).Order(StringComparer.Ordinal))
        {
            foreach (var document in DocumentsOf(file))
            {
                documents++;
                var expected = Outcome(preprocessedSchema.Validate(document));
                var actual = Outcome(modularSchema.Validate(document));
                if (!expected.SequenceEqual(actual))
                {
                    wrong.Add($"{Path.GetFileName(file)}: preprocessed [{string.Join(", ", expected)}], modular [{string.Join(", ", actual)}]");
                }
            }
        }

        Assert.IsGreaterThan(10, documents);
        Assert.IsEmpty(wrong, string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    public async Task TheCenCiiRulesJudgeTheirUnitTests()
    {
        var root = await OfficialSources.GetAsync(OfficialSources.Cen1317);
        var (cases, wrong) = VefaTestSets.Run(VefaTestSets.FilesIn(root, "test/cii"), PeppolRules.Get("en16931-cii-1.3.17").Schemas);

        Assert.IsGreaterThan(0, cases);
        Assert.IsEmpty(wrong, VefaTestSets.Message("CEN CII", cases, wrong));
    }

    [TestMethod]
    public async Task ThePeppolCiiRulesOfTheRepositoryJudgeTheirUnitTests()
    {
        var root = await OfficialSources.GetAsync(OfficialSources.Billing310);
        // the configuration of these tests (peppolbis-en16931-base-3.0-cii) is the Peppol CII rules alone
        var schemas = new[] { SchematronSchema.LoadFile(Path.Combine(root, "rules/sch/PEPPOL-EN16931-CII.sch")) };
        var folders = Directory.GetDirectories(Path.Combine(root, "rules"), "unit-CII-*").Select(d => Path.GetRelativePath(root, d)).ToArray();
        var (cases, wrong) = VefaTestSets.Run(VefaTestSets.FilesIn(root, folders), schemas);

        Assert.IsGreaterThan(50, cases);
        Assert.IsEmpty(wrong, VefaTestSets.Message("Peppol CII", cases, wrong));
    }

    private static IEnumerable<XDocument> DocumentsOf(string file)
    {
        var document = XDocument.Load(file);
        XNamespace vefa = "http://difi.no/xsd/vefa/validator/1.0";
        if (document.Root!.Name != vefa + "testSet")
        {
            yield return document;
            yield break;
        }

        foreach (var test in document.Root.Elements(vefa + "test"))
        {
            yield return new XDocument(new XElement(test.Elements().First(e => e.Name.Namespace != vefa)));
        }
    }

    private static List<string> Outcome(SchematronResult result)
    {
        return result.Failures.Select(f => $"{f.Id}@{f.Location}:{f.Kind}").Order(StringComparer.Ordinal).ToList();
    }
}
