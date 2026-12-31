namespace Xena.Schematron;

/// <summary>
/// A schematron that can not be loaded or compiled: XML that is not a schematron, an include that is not found, an
/// expression with a syntax error, an <c>xsl:function</c> with an instruction the validator does not support.
/// </summary>
public sealed class SchematronException : Exception
{
    /// <summary>Initializes a new instance with a message.</summary>
    public SchematronException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance with a message and the error that caused it.</summary>
    public SchematronException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
