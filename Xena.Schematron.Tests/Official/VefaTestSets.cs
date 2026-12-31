using System.Xml.Linq;

namespace Xena.Schematron.Tests.Official;

/// <summary>
/// Runs the unit tests the rule publishers keep with their rules, in the format of their validator (vefa): a <c>testSet</c> of
/// <c>test</c>s, each a document and the rules that must hold on it (<c>success</c>), fail as an error (<c>error</c>) or as a
/// warning (<c>warning</c>). An expression that could not be evaluated is wrong as well.
/// </summary>
internal static class VefaTestSets
{
    private static readonly XNamespace Vefa = "http://difi.no/xsd/vefa/validator/1.0";

    /// <summary>The files of test sets in <paramref name="folders"/> (sorted), whatever their configuration.</summary>
    public static IReadOnlyList<string> FilesIn(string root, params string[] folders)
    {
        return folders.SelectMany(f => Directory.GetFiles(Path.Combine(root, f), "*.xml", SearchOption.AllDirectories))
                      .Where(f => XDocument.Load(f).Root?.Name == Vefa + "testSet")
                      .Order(StringComparer.Ordinal)
                      .ToList();
    }

    /// <summary>Runs the tests of <paramref name="files"/> against <paramref name="schemas"/>; returns the cases and what differs.</summary>
    public static (int Cases, List<string> Wrong) Run(IReadOnlyList<string> files, IReadOnlyList<SchematronSchema> schemas)
    {
        var wrong = new List<string>();
        var cases = 0;

        foreach (var file in files)
        {
            var tests = XDocument.Load(file).Root!.Elements(Vefa + "test").ToList();
            for (var i = 0; i < tests.Count; i++)
            {
                var test = tests[i];
                var where = $"{Path.GetFileName(file)} #{i + 1}";
                var document = new XDocument(new XElement(test.Elements().First(e => e.Name.Namespace != Vefa)));
                var failures = schemas.SelectMany(s => s.Validate(document, new SchematronValidationOptions { MaxDegreeOfParallelism = 1 }).Failures).ToList();

                foreach (var error in failures.Where(f => f.Kind == SchematronFailureKind.EvaluationError))
                {
                    wrong.Add($"{where}: {error.Id} not evaluated: {error.Error}");
                }

                foreach (var expectation in test.Elements(Vefa + "assert").Elements())
                {
                    var rule = expectation.Value.Trim();
                    var fired = failures.Where(f => f.Id == rule && f.Kind != SchematronFailureKind.EvaluationError).Select(f => f.Severity).ToList();
                    cases++;

                    switch (expectation.Name.LocalName)
                    {
                        case "success" when fired.Count > 0:
                            wrong.Add($"{where}: {rule} fired ({string.Join(", ", fired)}), expected to hold");
                            break;
                        case "error" when !fired.Any(s => s >= SchematronSeverity.Error):
                            wrong.Add($"{where}: {rule} {(fired.Count == 0 ? "held" : string.Join(", ", fired))}, expected an error");
                            break;
                        case "warning" when !fired.Contains(SchematronSeverity.Warning):
                            wrong.Add($"{where}: {rule} {(fired.Count == 0 ? "held" : string.Join(", ", fired))}, expected a warning");
                            break;
                    }
                }
            }
        }

        return (cases, wrong);
    }

    /// <summary>Validates each example (a plain document, not a test set); returns the examples and their errors.</summary>
    public static (int Examples, List<string> Wrong) RunExamples(IEnumerable<string> files, Func<XDocument, IReadOnlyList<SchematronSchema>?> schemasOf)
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

            if (document.Root?.Name == Vefa + "testSet" || schemasOf(document) is not { } schemas)
            {
                continue;
            }

            count++;
            foreach (var failure in schemas.SelectMany(s => s.Validate(document).Failures).Where(f => f.Severity >= SchematronSeverity.Error))
            {
                wrong.Add($"{Path.GetFileName(file)}: {failure}");
            }
        }

        return (count, wrong);
    }

    /// <summary>The message of a test that failed: the count and the differences.</summary>
    public static string Message(string what, int cases, List<string> wrong)
    {
        return $"{wrong.Count} of {cases} expectations of {what} differ:{Environment.NewLine}{string.Join(Environment.NewLine, wrong.Distinct().Take(200))}";
    }
}
