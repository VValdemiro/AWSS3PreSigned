namespace AWSS3PreSigned.ExternalLogic.Models;

/// <summary>
/// Immutable result of an input validation check.
/// </summary>
public sealed record ValidationResult(bool IsValid, string Code, string Message)
{
    /// <summary>Returns a successful validation result.</summary>
    public static ValidationResult Ok() =>
        new(true, string.Empty, string.Empty);

    /// <summary>Returns a failed validation result with a controlled error code and message.</summary>
    public static ValidationResult Fail(string code, string message) =>
        new(false, code, message);

    /// <summary>Formats the error for the ODC output parameter.</summary>
    public string ToErrorMessage() =>
        IsValid ? string.Empty : $"{Code}: {Message}";
}
