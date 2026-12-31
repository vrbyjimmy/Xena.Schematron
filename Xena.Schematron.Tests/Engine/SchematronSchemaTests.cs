using System.Xml.Linq;
using Xena.XPath.Value;

namespace Xena.Schematron.Tests.Engine;

[TestClass]
public sealed class SchematronSchemaTests
{
    private const string Order = "<order><line id='1'><qty>2</qty></line><line id='2'><qty>-1</qty></line><line id='2'><qty>5</qty></line></order>";

    [TestMethod]
    public void AnAssertFailsAndAReportFires()
    {
        var schema = Sch.Of("""
            <pattern id="p">
              <rule context="line">
                <assert id="positive" test="qty &gt; 0">Line <value-of select="@id"/> has <name/> quantity <value-of select="qty"/>.</assert>
                <report id="big" test="qty &gt; 4" flag="warning">Big line.</report>
              </rule>
            </pattern>
            """);

        var result = schema.Validate(Order);

        Assert.AreEqual("positive big", result.Ids());
        var failed = result.Failures[0];
        Assert.AreEqual(SchematronFailureKind.FailedAssert, failed.Kind);
        Assert.AreEqual("Line 2 has line quantity -1.", failed.Text);
        Assert.AreEqual("/order[1]/line[2]", failed.Location);
        Assert.AreEqual(SchematronSeverity.Error, failed.Severity);
        Assert.AreEqual("p", failed.PatternId);
        Assert.AreEqual("line", failed.RuleContext);
        Assert.AreEqual(SchematronFailureKind.SuccessfulReport, result.Failures[1].Kind);
        Assert.AreEqual(SchematronSeverity.Warning, result.Failures[1].Severity);
        Assert.IsFalse(result.IsValid);
        Assert.HasCount(1, result.Warnings);
    }

    [TestMethod]
    public void OnlyTheFirstMatchingRuleOfAPatternChecksANode()
    {
        var schema = Sch.Of("""
            <pattern>
              <rule context="line[@id = '1']"><report id="first" test="true()"/></rule>
              <rule context="line"><report id="second" test="true()"/></rule>
            </pattern>
            <pattern>
              <rule context="line"><report id="other" test="@id = '1'"/></rule>
            </pattern>
            """);

        Assert.AreEqual("first second second other", schema.Validate(Order).Ids());
    }

    [TestMethod]
    public void RulesMatchAttributesTextAndTheDocumentNode()
    {
        var schema = Sch.Of("""
            <pattern><rule context="/"><report id="root" test="true()"/></rule></pattern>
            <pattern><rule context="@id"><report id="attribute" test=". = '1'"/></rule></pattern>
            <pattern><rule context="qty/text()"><report id="text" test=". = '5'"/></rule></pattern>
            """);

        var result = schema.Validate(Order);

        Assert.AreEqual("root attribute text", result.Ids());
        Assert.AreEqual("/", result.Failures[0].Location);
        Assert.AreEqual("/order[1]/line[1]/@id", result.Failures[1].Location);
        Assert.AreEqual("/order[1]/line[3]/qty[1]/text()[1]", result.Failures[2].Location);
    }

    [TestMethod]
    public void LetsOfEveryLevelAreSeenWhereTheyBelong()
    {
        var schema = Sch.Of("""
            <let name="limit" value="3"/>
            <pattern id="p">
              <let name="count" value="count(//line)"/>
              <rule context="line">
                <let name="q" value="xs:integer(qty)"/>
                <assert id="a" test="$q &lt; $limit and $count = 3">q=<value-of select="$q"/></assert>
              </rule>
            </pattern>
            <pattern id="q">
              <rule context="order"><assert id="b" test="$count = 3">pattern lets are global</assert></rule>
            </pattern>
            """);

        var result = schema.Validate(Order);

        Assert.AreEqual("a", result.Ids());
        Assert.AreEqual("q=5", result.Failures[0].Text);
    }

    [TestMethod]
    public void ALetThatFailsFailsOnlyWhatUsesIt()
    {
        var schema = Sch.Of("""
            <let name="bad" value="xs:integer('x')"/>
            <pattern>
              <rule context="order">
                <assert id="uses" test="$bad = 1">uses</assert>
                <assert id="ignores" test="true()">ignores</assert>
              </rule>
            </pattern>
            """);

        var result = schema.Validate(Order);

        Assert.HasCount(1, result.Failures);
        Assert.AreEqual(SchematronFailureKind.EvaluationError, result.Failures[0].Kind);
        Assert.AreEqual("uses", result.Failures[0].Id);
        Assert.AreEqual("FORG0001", result.Failures[0].ErrorCode);
        Assert.AreEqual(SchematronSeverity.Fatal, result.Failures[0].Severity);
    }

    [TestMethod]
    public void PhasesChooseThePatternsAndBringTheirLets()
    {
        var schema = Sch.Of(
            """
            <phase id="lines"><active pattern="l"/><let name="min" value="0"/></phase>
            <phase id="all"><active pattern="l"/><active pattern="o"/><let name="min" value="10"/></phase>
            <pattern id="o"><rule context="order"><report id="order" test="true()"/></rule></pattern>
            <pattern id="l"><rule context="line"><assert id="line" test="qty &gt; $min"/></rule></pattern>
            """,
            "queryBinding=\"xslt2\" defaultPhase=\"lines\"");

        Assert.AreEqual("line", schema.Validate(Order).Ids());
        Assert.AreEqual("order line line line", schema.Validate(Order, new SchematronValidationOptions { Phase = "all" }).Ids());
        Assert.AreEqual("line", schema.Validate(Order, new SchematronValidationOptions { Phase = "#DEFAULT" }).Ids());
        Assert.ThrowsExactly<ArgumentException>(() => schema.Validate(Order, new SchematronValidationOptions { Phase = "none" }));
        CollectionAssert.AreEqual(new[] { "lines", "all" }, schema.Phases.ToArray());
    }

    [TestMethod]
    public void AParameterReplacesALet()
    {
        var schema = Sch.Of("""<let name="max" value="100"/><pattern><rule context="line"><assert id="m" test="qty &lt; $max"/></rule></pattern>""");
        var options = new SchematronValidationOptions();
        options.Parameters["max"] = XdmSequence.Of(XdmAtomic.Integer(3));

        Assert.AreEqual("m", schema.Validate(Order, options).Ids());

        options.Parameters["unknown"] = XdmSequence.Empty;
        Assert.ThrowsExactly<ArgumentException>(() => schema.Validate(Order, options));
    }

    [TestMethod]
    public void AbstractRulesAreExtended()
    {
        var schema = Sch.Of("""
            <pattern>
              <rule abstract="true" id="has-qty"><assert id="qty" test="qty"/></rule>
              <rule context="line"><extends rule="has-qty"/><assert id="id" test="@id"/></rule>
            </pattern>
            """);

        Assert.AreEqual("qty id", schema.Validate("<order><line/></order>").Ids());
    }

    [TestMethod]
    public void AbstractPatternsAreInstantiatedWithTheirParameters()
    {
        var schema = Sch.Of("""
            <pattern abstract="true" id="positive">
              <rule context="$item"><assert id="$name" test="$value &gt; 0">$item must be positive</assert></rule>
            </pattern>
            <pattern is-a="positive" id="lines">
              <param name="item" value="line"/>
              <param name="value" value="qty"/>
              <param name="name" value="positive-qty"/>
            </pattern>
            """);

        var result = schema.Validate(Order);

        Assert.AreEqual("positive-qty", result.Ids());
        Assert.AreEqual("lines", result.Failures[0].PatternId);
        CollectionAssert.AreEqual(new[] { "lines" }, schema.Patterns.ToArray());
    }

    [TestMethod]
    public void IncludesAreResolvedRelativeToTheSchema()
    {
        var folder = Directory.CreateTempSubdirectory("xena-sch-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "parts"));
            File.WriteAllText(Path.Combine(folder, "main.sch"), $"""
                <schema xmlns="{Sch.Iso}" queryBinding="xslt2">
                  <include href="parts/pattern.sch"/>
                </schema>
                """);
            File.WriteAllText(Path.Combine(folder, "parts", "pattern.sch"), $"""
                <pattern xmlns="{Sch.Iso}" id="p"><include href="rule.sch#r"/></pattern>
                """);
            File.WriteAllText(Path.Combine(folder, "parts", "rule.sch"), $"""
                <rules xmlns="{Sch.Iso}"><rule id="r" context="line"><assert id="qty" test="qty &gt; 0"/></rule></rules>
                """);

            var schema = SchematronSchema.LoadFile(Path.Combine(folder, "main.sch"));

            Assert.AreEqual("qty", schema.Validate(Order).Ids());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AnIncludeOutsideTheFileSystemNeedsAResolver()
    {
        var document = XDocument.Parse($"""<schema xmlns="{Sch.Iso}"><include href="https://example.org/p.sch"/></schema>""");

        Assert.ThrowsExactly<SchematronException>(() => SchematronSchema.Load(document));

        var options = new SchematronLoadOptions
        {
            IncludeResolver = uri => XDocument.Parse($"""<pattern xmlns="{Sch.Iso}"><rule context="order"><report id="included" test="true()"/></rule></pattern>"""),
        };
        Assert.AreEqual("included", SchematronSchema.Load(document, options).Validate(Order).Ids());
    }

    [TestMethod]
    public void XslFunctionsAreCalledAndMayRecurse()
    {
        var schema = Sch.Of("""
            <ns prefix="u" uri="utils"/>
            <xsl:function name="u:fact" as="xs:integer">
              <xsl:param name="n" as="xs:integer"/>
              <xsl:choose>
                <xsl:when test="$n le 1"><xsl:sequence select="1"/></xsl:when>
                <xsl:otherwise>
                  <xsl:variable name="rest" as="xs:integer" select="u:fact($n - 1)"/>
                  <xsl:sequence select="$n * $rest"/>
                </xsl:otherwise>
              </xsl:choose>
            </xsl:function>
            <xsl:function name="u:label" as="xs:string">
              <xsl:param name="v"/>
              <xsl:variable name="text"><xsl:value-of select="$v"/>!</xsl:variable>
              <xsl:if test="true()"><xsl:value-of select="$text"/></xsl:if>
            </xsl:function>
            <pattern><rule context="order">
              <assert id="fact" test="u:fact(5) = 120"/>
              <report id="label" test="true()"><value-of select="u:label('x')"/></report>
              <assert id="deep" test="u:fact(20) gt 0"/>
            </rule></pattern>
            """);

        var result = schema.Validate(Order);

        Assert.AreEqual("label", result.Ids());
        Assert.AreEqual("x!", result.Failures[0].Text);
    }

    [TestMethod]
    public void UnsupportedXslInstructionsAreRefusedAtLoad()
    {
        var error = Assert.ThrowsExactly<SchematronException>(() => Sch.Of("""
            <ns prefix="u" uri="utils"/>
            <xsl:function name="u:f"><xsl:for-each select="1"><xsl:sequence select="."/></xsl:for-each></xsl:function>
            """));
        StringAssert.Contains(error.Message, "xsl:for-each");
    }

    [TestMethod]
    public void KeysFindNodesOfTheWholeDocument()
    {
        var schema = Sch.Of("""
            <xsl:key name="lines" match="line" use="@id"/>
            <pattern><rule context="line">
              <assert id="unique" test="count(key('lines', @id)) = 1"/>
              <assert id="within" test="count(key('lines', @id, ..)) = count(key('lines', @id))"/>
            </rule></pattern>
            """);

        Assert.AreEqual("unique unique", schema.Validate(Order).Ids());
    }

    [TestMethod]
    public void CurrentIsTheNodeOfTheRule()
    {
        var schema = Sch.Of("""<pattern><rule context="line"><assert id="same" test="count(//line[@id = current()/@id]) = 1"/></rule></pattern>""");

        Assert.AreEqual("same same", schema.Validate(Order).Ids());
    }

    [TestMethod]
    public void DiagnosticsPropertiesSubjectAndRoleAreReported()
    {
        var schema = Sch.Of("""
            <pattern><rule context="line" role="warn">
              <assert id="q" test="qty &gt; 0" subject="qty" diagnostics="d1" properties="p1">negative</assert>
            </rule></pattern>
            <diagnostics><diagnostic id="d1">quantity <value-of select="qty"/></diagnostic></diagnostics>
            <properties><property id="p1" role="hint">fix line <value-of select="@id"/></property></properties>
            """);

        var failure = schema.Validate(Order).Failures.Single();

        Assert.AreEqual("/order[1]/line[2]/qty[1]", failure.Location);
        Assert.AreEqual(SchematronSeverity.Warning, failure.Severity);
        Assert.AreEqual("warn", failure.Role);
        Assert.AreEqual(new SchematronText("d1", "quantity -1"), failure.Diagnostics.Single());
        Assert.AreEqual(new SchematronText("p1", "fix line 2", "hint"), failure.Properties.Single());
    }

    [TestMethod]
    public void TheResultIsWrittenAsSvrl()
    {
        var schema = Sch.Of("""
            <title>Orders</title>
            <ns prefix="o" uri="urn:o"/>
            <pattern id="p"><rule context="line"><assert id="q" flag="fatal" test="qty &gt; 0">negative</assert></rule></pattern>
            """);

        var svrl = schema.Validate(Order).ToSvrl();
        XNamespace s = "http://purl.oclc.org/dsdl/svrl";

        Assert.AreEqual("Orders", (string?)svrl.Root!.Attribute("title"));
        Assert.AreEqual("urn:o", (string?)svrl.Root.Element(s + "ns-prefix-in-attribute-values")!.Attribute("uri"));
        Assert.AreEqual("p", (string?)svrl.Root.Element(s + "active-pattern")!.Attribute("id"));
        Assert.AreEqual("line", (string?)svrl.Root.Element(s + "fired-rule")!.Attribute("context"));
        var failed = svrl.Root.Element(s + "failed-assert")!;
        Assert.AreEqual("q", (string?)failed.Attribute("id"));
        Assert.AreEqual("fatal", (string?)failed.Attribute("flag"));
        Assert.AreEqual("/order[1]/line[2]", (string?)failed.Attribute("location"));
        Assert.AreEqual("negative", failed.Element(s + "text")!.Value);
    }

    [TestMethod]
    public void SvrlKeepsThePatternsWithoutIdApart()
    {
        var schema = Sch.Of("""
            <pattern><rule context="line"><report id="a" test="@id = '1'"/></rule></pattern>
            <pattern><rule context="line"><report id="b" test="@id = '1'"/></rule></pattern>
            """);

        var svrl = schema.Validate(Order).ToSvrl();
        var names = svrl.Root!.Elements().Select(e => e.Name.LocalName + (string?)e.Attribute("id")).ToArray();

        CollectionAssert.AreEqual(new[] { "active-pattern", "fired-rule", "successful-reporta", "active-pattern", "fired-rule", "successful-reportb" }, names);
    }

    [TestMethod]
    public void SvrlHasAFiredRuleForEachNode()
    {
        var schema = Sch.Of("""<pattern><rule context="line"><report id="r" test="true()"/></rule></pattern>""");

        var svrl = schema.Validate(Order).ToSvrl();

        Assert.AreEqual(3, svrl.Root!.Elements().Count(e => e.Name.LocalName == "fired-rule"));
    }

    [TestMethod]
    [DataRow("xs:boolean", "true()", "true")]
    [DataRow("xs:integer", "3", "3")]
    [DataRow("xs:decimal", "'2.5'", "2.5")]
    public void TextOfAFunctionIsConvertedToItsType(string type, string select, string expected)
    {
        var schema = Sch.Of($"""
            <ns prefix="u" uri="utils"/>
            <xsl:function name="u:f" as="{type}"><xsl:value-of select="{select}"/></xsl:function>
            <xsl:function name="u:g" as="{type}"><xsl:variable name="v" as="{type}"><xsl:value-of select="{select}"/></xsl:variable><xsl:sequence select="$v"/></xsl:function>
            <pattern><rule context="order"><report id="r" test="true()"><value-of select="u:f()"/> and <value-of select="u:g()"/></report></rule></pattern>
            """);

        var failure = schema.Validate(Order).Failures.Single();

        Assert.AreEqual(SchematronFailureKind.SuccessfulReport, failure.Kind);
        Assert.AreEqual($"{expected} and {expected}", failure.Text);
    }

    [TestMethod]
    public void KeyGivesTheNodesOfSeveralValuesOnceInDocumentOrder()
    {
        var schema = Sch.Of("""
            <xsl:key name="lines" match="line" use="@id, qty"/>
            <pattern><rule context="order"><report id="r" test="true()"><value-of select="key('lines', ('2', '5', '1', '2'))/qty"/></report></rule></pattern>
            """);

        Assert.AreEqual("2 -1 5", schema.Validate(Order).Failures.Single().Text);
    }

    [TestMethod]
    public void TheOrderOfTheFailuresDoesNotDependOnTheThreads()
    {
        var body = string.Concat(Enumerable.Range(1, 12).Select(i => $"""<pattern id="p{i}"><rule context="line"><report id="r{i}" test="true()"/></rule></pattern>"""));
        var schema = Sch.Of(body);

        var one = schema.Validate(Order, new SchematronValidationOptions { MaxDegreeOfParallelism = 1 }).Ids();
        var many = schema.Validate(Order, new SchematronValidationOptions { MaxDegreeOfParallelism = 8 }).Ids();

        Assert.AreEqual(one, many);
        StringAssert.StartsWith(one, "r1 r1 r1 r2");
    }

    [TestMethod]
    public void AStepLimitEndsAnEndlessFunction()
    {
        var schema = Sch.Of("""
            <ns prefix="u" uri="utils"/>
            <xsl:function name="u:loop" as="xs:boolean"><xsl:param name="n"/><xsl:sequence select="u:loop($n + 1)"/></xsl:function>
            <pattern><rule context="order"><assert id="loop" test="u:loop(0)"/></rule></pattern>
            """);

        Assert.ThrowsExactly<InvalidOperationException>(() => schema.Validate(Order, new SchematronValidationOptions { MaxSteps = 10_000 }));
    }

    [TestMethod]
    public void AValidationIsCancelled()
    {
        var schema = Sch.Of("""<pattern><rule context="order"><assert id="slow" test="count(for $i in 1 to 100000, $j in 1 to 100000 return $i) gt 0"/></rule></pattern>""");
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        Assert.Throws<OperationCanceledException>(() => schema.Validate(XDocument.Parse(Order), null, cancel.Token));
    }

    [TestMethod]
    public void AStreamGivesLineNumbers()
    {
        var schema = Sch.Of("""<pattern><rule context="line"><assert id="q" test="qty &gt; 0"/></rule></pattern>""");
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<order>\n<line><qty>1</qty></line>\n<line><qty>0</qty></line>\n</order>"));

        Assert.AreEqual(3, schema.Validate(stream).Failures.Single().Line);
    }

    [TestMethod]
    [DataRow("<schema xmlns='urn:other'/>", "not a schematron")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron' queryBinding='exslt'/>", "query binding")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron'><pattern><rule context='a['/></pattern></schema>", "does not compile")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron'><pattern><rule context='a'><assert test='1 +'/></rule></pattern></schema>", "does not compile")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron'><phase id='x'><active pattern='none'/></phase></schema>", "activates the pattern")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron' defaultPhase='x'/>", "default phase")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron'><pattern><rule context='a'><extends rule='none'/></rule></pattern></schema>", "abstract rule")]
    [DataRow("<schema xmlns='http://purl.oclc.org/dsdl/schematron'><pattern><rule context='a'><assert test='1' diagnostics='d'/></rule></pattern></schema>", "diagnostic")]
    [DataRow("<schema", "well-formed")]
    public void ABrokenSchemaIsRefusedWithAReason(string schematron, string reason)
    {
        var error = Assert.ThrowsExactly<SchematronException>(() => SchematronSchema.Parse(schematron));

        StringAssert.Contains(error.Message, reason);
    }

    [TestMethod]
    public void Schematron15IsReadAsIso()
    {
        var schema = SchematronSchema.Parse("""<schema xmlns="http://www.ascc.net/xml/schematron"><pattern name="p"><rule context="line"><assert test="qty &gt; 0">q</assert></rule></pattern></schema>""");

        Assert.HasCount(1, schema.Validate(Order).Failures);
    }

    [TestMethod]
    [DataRow("fatal", SchematronSeverity.Fatal)]
    [DataRow("ERROR", SchematronSeverity.Error)]
    [DataRow("warning", SchematronSeverity.Warning)]
    [DataRow("info", SchematronSeverity.Information)]
    [DataRow("other", null)]
    public void FlagsNameSeverities(string flag, SchematronSeverity? severity)
    {
        Assert.AreEqual(severity, SchematronSchema.SeverityOf(flag));
    }
}
