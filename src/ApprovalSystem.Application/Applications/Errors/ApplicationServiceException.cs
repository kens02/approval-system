namespace ApprovalSystem.Application.Applications.Errors;

public enum ApplicationErrorKind
{
    NotFound,
    Forbidden,
    Conflict,
    Validation,
}

public class ApplicationServiceException : Exception
{
    public ApplicationErrorKind Kind { get; }
    public string Code { get; }

    public ApplicationServiceException(ApplicationErrorKind kind, string code, string message)
        : base(message)
    {
        Kind = kind;
        Code = code;
    }

    public static ApplicationServiceException NotFound(string message = "Application not found.") =>
        new(ApplicationErrorKind.NotFound, "APPLICATION_NOT_FOUND", message);
    public static ApplicationServiceException Forbidden(string message = "Forbidden.") =>
        new(ApplicationErrorKind.Forbidden, "FORBIDDEN", message);
    public static ApplicationServiceException Conflict(string code, string message) =>
        new(ApplicationErrorKind.Conflict, code, message);
    public static ApplicationServiceException Validation(string code, string message) =>
        new(ApplicationErrorKind.Validation, code, message);
}
