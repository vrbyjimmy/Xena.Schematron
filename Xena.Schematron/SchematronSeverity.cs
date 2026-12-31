namespace Xena.Schematron;

/// <summary>
/// How serious a failure is. Schematron itself knows no severities: the validator reads them from the <c>flag</c> of the
/// assert (or of its rule), else from its <c>role</c> (see <see cref="SchematronFailure.Severity"/>).
/// </summary>
public enum SchematronSeverity
{
    /// <summary>A note: <c>info</c>, <c>information</c>, <c>informational</c>.</summary>
    Information,

    /// <summary>A warning: <c>warning</c>, <c>warn</c>.</summary>
    Warning,

    /// <summary>An error: <c>error</c>, or no flag and no role the validator knows.</summary>
    Error,

    /// <summary>A fatal error: <c>fatal</c>, and every expression that could not be evaluated.</summary>
    Fatal,
}
