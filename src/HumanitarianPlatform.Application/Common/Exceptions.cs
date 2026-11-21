namespace HumanitarianPlatform.Application.Common;

/// <summary>Wrong credentials or a deactivated account. The API maps it to HTTP 401.</summary>
public class AuthenticationFailedException : Exception
{
    public AuthenticationFailedException(string message) : base(message) { }
}

/// <summary>Input failed validation. The API maps it to HTTP 400 and returns the errors per field.</summary>
public class ValidationFailedException : Exception
{
    public ValidationFailedException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
