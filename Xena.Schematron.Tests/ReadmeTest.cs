using System.Xml.Linq;
using Xena.Schematron.Peppol;

namespace Xena.Schematron.Tests;

/// <summary>The examples of README.md: change both together.</summary>
[TestClass]
public sealed class ReadmeTest
{
    [TestMethod]
    public void TheQuickStartWorks()
    {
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

        Assert.IsFalse(result.IsValid);
        var failure = result.Failures.Single();
        Assert.AreEqual("R1 Error /order[1]: The total 10 is not the sum of the lines.", $"{failure.Id} {failure.Severity} {failure.Location}: {failure.Text}");
        Assert.Contains("failed-assert", result.ToSvrl().ToString());
    }

    [TestMethod]
    public void TheRuleSetTableCountsEveryRuleSet()
    {
        Assert.AreEqual(4, PeppolRules.All.Count(r => r.Area == PeppolArea.EN16931));
        Assert.AreEqual(2, PeppolRules.All.Count(r => r.Area == PeppolArea.Billing));
        Assert.AreEqual(2, PeppolRules.All.Count(r => r.Area == PeppolArea.SelfBilling));
        Assert.AreEqual(2, PeppolRules.All.Count(r => r.Area == PeppolArea.Envelope));
        Assert.AreEqual(12, PeppolRules.All.Count(r => r.Area == PeppolArea.PostAward));
        Assert.AreEqual(9, PeppolRules.All.Count(r => r.Area == PeppolArea.Logistics));
        Assert.AreEqual(26, PeppolRules.All.Count(r => r.Area == PeppolArea.PreAward));
    }
}
