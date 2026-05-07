using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Masters;

public static class RoleNames
{
    public static string[] ToStrings(UserRole roles)
    {
        var list = new List<string>();
        foreach (var v in Enum.GetValues<UserRole>())
        {
            if (v == UserRole.None) continue;
            if (roles.HasFlag(v)) list.Add(v.ToString());
        }
        return list.ToArray();
    }

    public static UserRole FromStrings(IEnumerable<string> roleNames)
    {
        var result = UserRole.None;
        foreach (var name in roleNames ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (!Enum.TryParse<UserRole>(name, ignoreCase: true, out var role) || role == UserRole.None)
            {
                throw ApplicationServiceException.Validation(
                    "INVALID_ROLE", $"Unknown role: {name}");
            }
            result |= role;
        }
        return result;
    }
}
