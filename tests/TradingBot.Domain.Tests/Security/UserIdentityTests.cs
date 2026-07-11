using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class UserIdentityTests
{
    [Fact]
    public void Create_WithBlankSubjectId_Throws()
    {
        Action act = () => UserIdentity.Create(" ", "Jane", Role.Owner);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void WithRole_PreservesSubjectAndDisplayName()
    {
        UserIdentity original = UserIdentity.Create("S-1-5-21-1", "Jane", Role.Viewer);

        UserIdentity promoted = original.WithRole(Role.Owner);

        promoted.SubjectId.Should().Be(original.SubjectId);
        promoted.DisplayName.Should().Be(original.DisplayName);
        promoted.Role.Should().Be(Role.Owner);
    }
}
