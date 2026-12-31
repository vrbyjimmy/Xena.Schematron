namespace Xena.Schematron;

/// <summary>What a <see cref="SchematronFailure"/> reports.</summary>
public enum SchematronFailureKind
{
    /// <summary>An <c>assert</c> whose test is false (SVRL <c>failed-assert</c>).</summary>
    FailedAssert,

    /// <summary>A <c>report</c> whose test is true (SVRL <c>successful-report</c>).</summary>
    SuccessfulReport,

    /// <summary>
    /// The test of an assert or report, or the context of its rule, ended in a dynamic error: the validator could not decide
    /// it. Its severity is always <see cref="SchematronSeverity.Fatal"/>.
    /// </summary>
    EvaluationError,
}
