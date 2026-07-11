using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Audit;

public sealed class AuditChainHasherTests
{
    private static Instant At(int second) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, second, TimeSpan.Zero));

    [Fact]
    public void ComputeHash_IsDeterministicForTheSameInputs()
    {
        string first = AuditChainHasher.ComputeHash(1, "Type", "payload", At(0), null);
        string second = AuditChainHasher.ComputeHash(1, "Type", "payload", At(0), null);

        first.Should().Be(second);
    }

    [Fact]
    public void ComputeHash_DiffersWhenAnyFieldChanges()
    {
        string baseline = AuditChainHasher.ComputeHash(1, "Type", "payload", At(0), null);

        AuditChainHasher.ComputeHash(2, "Type", "payload", At(0), null).Should().NotBe(baseline);
        AuditChainHasher.ComputeHash(1, "Other", "payload", At(0), null).Should().NotBe(baseline);
        AuditChainHasher.ComputeHash(1, "Type", "different", At(0), null).Should().NotBe(baseline);
        AuditChainHasher.ComputeHash(1, "Type", "payload", At(1), null).Should().NotBe(baseline);
        AuditChainHasher.ComputeHash(1, "Type", "payload", At(0), "prevhash").Should().NotBe(baseline);
    }

    [Fact]
    public void ComputeHash_DistinguishesFieldsWithSharedDelimiterAmbiguity()
    {
        // "a\nb" as EntryType with "c" as Payload must not hash the same as "a" with "b\nc" —
        // both would naively concatenate to "a\nb\nc" without the fixed field-per-line encoding.
        string first = AuditChainHasher.ComputeHash(1, "a\nb", "c", At(0), null);
        string second = AuditChainHasher.ComputeHash(1, "a", "b\nc", At(0), null);

        first.Should().NotBe(second);
    }

    [Fact]
    public void ComputeHash_ReturnsLowercaseHex()
    {
        string hash = AuditChainHasher.ComputeHash(1, "Type", "payload", At(0), null);

        hash.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void VerifyChain_EmptyList_IsValid()
    {
        AuditChainHasher.VerifyChain([]).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyChain_ValidChain_IsValid()
    {
        AuditEntry first = AuditEntry.CreateFirst("A", "1", At(0));
        AuditEntry second = AuditEntry.CreateNext(first, "B", "2", At(1));
        AuditEntry third = AuditEntry.CreateNext(second, "C", "3", At(2));

        AuditChainHasher.VerifyChain([first, second, third]).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyChain_TamperedPayload_IsInvalidAtThatSequence()
    {
        AuditEntry first = AuditEntry.CreateFirst("A", "1", At(0));
        AuditEntry second = AuditEntry.CreateNext(first, "B", "2", At(1));

        // Simulates a row whose Payload column was edited directly in storage without
        // recomputing EntryHash — AuditEntry has no `with`-compatible setters (deliberately, so
        // production code cannot silently mutate an entry after the fact); Reconstitute is the
        // only way to construct this otherwise-impossible "hash no longer matches" state.
        AuditEntry tampered = AuditEntry.Reconstitute(
            second.SequenceNumber, second.EntryType, "tampered-payload", second.OccurredAtUtc, second.PreviousEntryHash, second.EntryHash);

        AuditChainVerification result = AuditChainHasher.VerifyChain([first, tampered]);

        result.IsValid.Should().BeFalse();
        result.FirstInvalidSequenceNumber.Should().Be(2);
    }

    [Fact]
    public void VerifyChain_MissingEntryBreaksTheLink()
    {
        AuditEntry first = AuditEntry.CreateFirst("A", "1", At(0));
        AuditEntry second = AuditEntry.CreateNext(first, "B", "2", At(1));
        AuditEntry third = AuditEntry.CreateNext(second, "C", "3", At(2));

        // Omitting `second` from the list simulates a deleted row.
        AuditChainVerification result = AuditChainHasher.VerifyChain([first, third]);

        result.IsValid.Should().BeFalse();
        result.FirstInvalidSequenceNumber.Should().Be(3);
    }
}
