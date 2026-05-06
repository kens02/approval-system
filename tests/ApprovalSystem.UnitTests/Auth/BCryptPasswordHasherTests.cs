using ApprovalSystem.Infrastructure.Auth;

namespace ApprovalSystem.UnitTests.Auth;

public class BCryptPasswordHasherTests
{
    private readonly BCryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_AndVerify_ReturnsTrue_ForCorrectPassword()
    {
        var hash = _hasher.Hash("Demo123!");
        Assert.True(_hasher.Verify("Demo123!", hash));
    }

    [Fact]
    public void Verify_ReturnsFalse_ForWrongPassword()
    {
        var hash = _hasher.Hash("Demo123!");
        Assert.False(_hasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void Verify_ReturnsFalse_ForMalformedHash()
    {
        Assert.False(_hasher.Verify("any", "not-a-bcrypt-hash"));
    }
}
