using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class SecretAuditRecordTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_HasNoFieldCapableOfHoldingASecretValue()
    {
        // Structural guarantee, verified by reflection: an audit record type must never grow a
        // property that could carry the secret bytes themselves.
        System.Reflection.PropertyInfo[] properties = typeof(SecretAuditRecord).GetProperties();

        properties.Should().OnlyContain(p =>
            p.PropertyType == typeof(string) ||
            p.PropertyType == typeof(SecretAuditAction) ||
            p.PropertyType == typeof(Instant));
    }

    [Fact]
    public void Create_WithBlankChangedBy_Throws()
    {
        Action act = () => SecretAuditRecord.Create(SecretAuditAction.Stored, "key", " ", Now());

        act.Should().Throw<ArgumentException>();
    }
}
