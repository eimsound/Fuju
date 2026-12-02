namespace Fuju.Testing;

/// <summary>
/// A failed expectation of Fuju.Testing: a node that was not found, a click on a node that something else covers,
/// a capture that differs from its reference image, work that never finished. Test frameworks report it as a
/// failed test like any other exception.
/// </summary>
public sealed class UITestException : Exception
{
    /// <summary>Creates the exception.</summary>
    public UITestException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the exception that caused it.</summary>
    public UITestException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
