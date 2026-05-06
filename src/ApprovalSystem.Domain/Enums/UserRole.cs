namespace ApprovalSystem.Domain.Enums;

[Flags]
public enum UserRole
{
    None = 0,
    Applicant = 1,
    Consultor = 2,
    Approver = 4,
    Decider = 8,
    TimeManager = 16,
    SystemAdmin = 32,
}
