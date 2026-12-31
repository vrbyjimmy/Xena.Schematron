using System.Diagnostics;
using System.Xml.Linq;
using Xena.Schematron.Peppol;

namespace Xena.Schematron.Tests.Peppol;

[TestClass]
public sealed class PeppolRulesTests
{
    private const string BillingId = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";

    public static IEnumerable<object[]> RuleSets() => PeppolRules.All.Select(r => new object[] { r.Id });

    [TestMethod]
    [DynamicData(nameof(RuleSets))]
    public void EveryRuleSetIsEmbeddedAndCompiles(string id)
    {
        var ruleSet = PeppolRules.Get(id);

        Assert.HasCount(ruleSet.Files.Count, ruleSet.Schemas);
        foreach (var file in ruleSet.Files)
        {
            using var stream = ruleSet.OpenFile(file);
            Assert.AreEqual(XNamespace.Get("http://purl.oclc.org/dsdl/schematron") + "schema", XDocument.Load(stream).Root!.Name, file);
        }

        Assert.IsTrue(ruleSet.Schemas.All(s => s.AssertionIds.Count > 0), id);
        Assert.IsTrue(ruleSet.Area == PeppolArea.Envelope || ruleSet.CustomizationIds.Count > 0, id);
    }

    [TestMethod]
    public void EveryEmbeddedFileBelongsToARuleSet()
    {
        var used = PeppolRules.All.SelectMany(r => r.Files).ToHashSet(StringComparer.Ordinal);
        var embedded = typeof(PeppolRules).Assembly.GetManifestResourceNames().Select(n => n["Rules/".Length..].Replace('\\', '/')).ToList();

        Assert.HasCount(58, embedded);
        CollectionAssert.AreEquivalent(embedded, used.ToList());
    }

    [TestMethod]
    [DataRow("2026-12-31", "billing-3.0.22")]
    [DataRow("2027-02-21", "billing-3.0.22")]
    [DataRow("2027-02-22", "billing-3.1.0")]
    [DataRow("2020-01-01", "billing-3.0.22")]
    public void TheReleaseIsTheOneMandatoryOnTheDay(string day, string expected)
    {
        Assert.AreEqual(expected, PeppolRules.Find(BillingId, on: DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture))!.Id);
    }

    [TestMethod]
    [DataRow("urn:fdc:peppol.eu:poacc:trns:order:3", "post-award-t01-3.0.17")]
    [DataRow("urn:fdc:peppol.eu:poacc:trns:order:3#extension", "post-award-t01-3.0.17")]
    [DataRow("urn:fdc:peppol.eu:logistics:trns:waybill:1", "logistics-t125-1.3.1")]
    [DataRow("urn:fdc:peppol.eu:prac:trns:t036:1.0", "pre-award-t036-2026.12")]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:selfbilling:3.0", "self-billing-3.0.2")]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:example:cius", "en16931-ubl-1.3.17")]
    [DataRow("urn:cen.eu:en16931:2017", "en16931-ubl-1.3.17")]
    public void ARuleSetIsFoundByItsCustomizationId(string customizationId, string expected)
    {
        Assert.AreEqual(expected, PeppolRules.Find(customizationId, on: new DateOnly(2026, 12, 31))!.Id);
    }

    [TestMethod]
    public void AnUnknownCustomizationIdFindsNothing()
    {
        Assert.IsNull(PeppolRules.Find("urn:example:unknown"));
        Assert.IsNull(PeppolRules.Detect(XDocument.Parse("<Invoice xmlns='urn:oasis:names:specification:ubl:schema:xsd:Invoice-2'/>")));
    }

    [TestMethod]
    public void ACiiInvoiceIsDetectedByItsGuideline()
    {
        var cii = XDocument.Parse("""
            <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100">
              <rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>urn:cen.eu:en16931:2017</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext>
            </rsm:CrossIndustryInvoice>
            """);

        Assert.AreEqual("en16931-cii-1.3.17", PeppolRules.Detect(cii)!.Id);
    }

    [TestMethod]
    public void ACiiInvoiceWithThePeppolBillingIdGetsTheCiiRules()
    {
        var cii = XDocument.Parse("""
            <rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100">
              <rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext>
            </rsm:CrossIndustryInvoice>
            """);

        Assert.AreEqual("en16931-cii-1.3.17", PeppolRules.Detect(cii, new DateOnly(2026, 12, 31))!.Id);
        Assert.IsFalse(PeppolValidator.Validate(cii, new DateOnly(2026, 12, 31)).IsValid);
    }

    [TestMethod]
    public void AnOrderWithTheBillingIdHasNoRuleSet()
    {
        var order = XDocument.Parse("""
            <Order xmlns="urn:oasis:names:specification:ubl:schema:xsd:Order-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
              <cbc:CustomizationID>urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0</cbc:CustomizationID>
            </Order>
            """);

        Assert.IsNull(PeppolRules.Detect(order));
    }

    [TestMethod]
    public void AnInvoiceOfAnItalianSupplierIsValidatedQuickly()
    {
        // PEPPOL-COMMON-R047 checks an Italian identifier (0211) with the recursive function u:addPIVA
        var invoice = XDocument.Parse($"""
            <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"
                     xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
                     xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
              <cbc:CustomizationID>{BillingId}</cbc:CustomizationID>
              <cac:AccountingSupplierParty><cac:Party>
                <cbc:EndpointID schemeID="0211">IT01234567897</cbc:EndpointID>
                <cac:PartyIdentification><cbc:ID schemeID="0211">IT0123456789012345678901234567890</cbc:ID></cac:PartyIdentification>
              </cac:Party></cac:AccountingSupplierParty>
            </Invoice>
            """);

        var watch = Stopwatch.StartNew();
        var result = PeppolValidator.Validate(invoice, new DateOnly(2026, 12, 31));

        Assert.IsLessThan(30, watch.Elapsed.TotalSeconds);
        Assert.IsFalse(result.IsValid);
        Assert.IsFalse(result.Failures.Any(f => f.Kind == SchematronFailureKind.EvaluationError), string.Join("\n", result.Failures.Where(f => f.Kind == SchematronFailureKind.EvaluationError)));
        Assert.AreEqual("billing-3.0.22", result.RuleSets.Single().RuleSet.Id);
    }

    [TestMethod]
    public void AnEnvelopeIsValidatedWithTheDocumentInside()
    {
        var envelope = XDocument.Parse($"""
            <StandardBusinessDocument xmlns="http://www.unece.org/cefact/namespaces/StandardBusinessDocumentHeader">
              <StandardBusinessDocumentHeader><HeaderVersion>1.0</HeaderVersion></StandardBusinessDocumentHeader>
              <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
                <cbc:CustomizationID>{BillingId}</cbc:CustomizationID>
              </Invoice>
            </StandardBusinessDocument>
            """);

        var result = PeppolValidator.Validate(envelope, new DateOnly(2027, 3, 1));

        CollectionAssert.AreEqual(new[] { "envelope-3.1.0", "billing-3.1.0" }, result.RuleSets.Select(r => r.RuleSet.Id).ToArray());
        Assert.IsTrue(result.RuleSets[1].Failures.Any());
        Assert.IsFalse(result.IsValid);
    }

    [TestMethod]
    public void TheDocumentOfAnEnvelopeKeepsThePrefixesDeclaredOnTheEnvelope()
    {
        var envelope = XDocument.Parse($"""
            <sh:StandardBusinessDocument xmlns:sh="http://www.unece.org/cefact/namespaces/StandardBusinessDocumentHeader"
                xmlns:inv="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
              <sh:StandardBusinessDocumentHeader><sh:HeaderVersion>1.0</sh:HeaderVersion></sh:StandardBusinessDocumentHeader>
              <inv:Invoice><cbc:CustomizationID>{BillingId}</cbc:CustomizationID></inv:Invoice>
            </sh:StandardBusinessDocument>
            """);

        var result = PeppolValidator.Validate(envelope, new DateOnly(2027, 3, 1));

        Assert.IsTrue(result.RuleSets[1].Failures.Any(f => f.Location.StartsWith("/inv:Invoice[1]", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ADocumentWithoutARuleSetIsRefused()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => PeppolValidator.Validate(XDocument.Parse("<other/>")));
    }
}
