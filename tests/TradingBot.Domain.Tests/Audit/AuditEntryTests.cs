using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Audit;

public sealed class AuditEntryTests
{
    private static Instant At(int second) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, second, TimeSpan.Zero));

    [Fact]
    public void CreateFirst_HasSequenceNumberOneAndNoPreviousHash()
    {
        AuditEntry entry = AuditEntry.CreateFirst("Type", "payload", At(0));

        entry.SequenceNumber.Should().Be(1);
        entry.PreviousEntryHash.Should().BeNull();
    }

    [Fact]
    public void CreateFirst_WithBlankEntryType_Throws()
    {
        Action act = () => AuditEntry.CreateFirst(" ", "payload", At(0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateFirst_VerifiesItsOwnIntegrity()
    {
        AuditEntry entry = AuditEntry.CreateFirst("Type", "payload", At(0));

        entry.VerifyIntegrity().Should().BeTrue();
    }

    [Fact]
    public void CreateFirst_LinksToNullPredecessor()
    {
        AuditEntry entry = AuditEntry.CreateFirst("Type", "payload", At(0));

        entry.VerifyLinksTo(null).Should().BeTrue();
    }

    [Fact]
    public void CreateNext_IncrementsSequenceNumber()
    {
        AuditEntry first = AuditEntry.CreateFirst("Type", "1", At(0));

        AuditEntry second = AuditEntry.CreateNext(first, "Type", "2", At(1));

        second.SequenceNumber.Should().Be(2);
    }

    [Fact]
    public void CreateNext_LinksPreviousEntryHashToPredecessorsEntryHash()
    {
        AuditEntry first = AuditEntry.CreateFirst("Type", "1", At(0));

        AuditEntry second = AuditEntry.CreateNext(first, "Type", "2", At(1));

        second.PreviousEntryHash.Should().Be(first.EntryHash);
    }

    [Fact]
    public void CreateNext_VerifiesLinkToItsActualPredecessor()
    {
        AuditEntry first = AuditEntry.CreateFirst("Type", "1", At(0));
        AuditEntry second = AuditEntry.CreateNext(first, "Type", "2", At(1));

        second.VerifyLinksTo(first).Should().BeTrue();
    }

    [Fact]
    public void CreateNext_DoesNotLinkToAnUnrelatedEntry()
    {
        AuditEntry first = AuditEntry.CreateFirst("Type", "1", At(0));
        AuditEntry unrelated = AuditEntry.CreateFirst("Other", "x", At(5));
        AuditEntry second = AuditEntry.CreateNext(first, "Type", "2", At(1));

        second.VerifyLinksTo(unrelated).Should().BeFalse();
    }

    [Fact]
    public void CreateNext_WithNullPrevious_Throws()
    {
        Action act = () => AuditEntry.CreateNext(null!, "Type", "payload", At(0));

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reconstitute_ProducesAnEntryThatVerifiesIfHashIsCorrect()
    {
        AuditEntry original = AuditEntry.CreateFirst("Type", "payload", At(0));

        AuditEntry reconstituted = AuditEntry.Reconstitute(
            original.SequenceNumber, original.EntryType, original.Payload, original.OccurredAtUtc,
            original.PreviousEntryHash, original.EntryHash);

        reconstituted.VerifyIntegrity().Should().BeTrue();
    }

    [Fact]
    public void Reconstitute_WithMismatchedHash_FailsIntegrityCheck()
    {
        AuditEntry tampered = AuditEntry.Reconstitute(1, "Type", "payload", At(0), null, "not-a-real-hash");

        tampered.VerifyIntegrity().Should().BeFalse();
    }

    [Fact]
    public void VerifyLinksTo_WrongSequenceNumber_IsFalse()
    {
        AuditEntry first = AuditEntry.CreateFirst("Type", "1", At(0));
        // A reconstituted entry that skips a sequence number (simulating a gap in storage).
        AuditEntry skipped = AuditEntry.Reconstitute(3, "Type", "payload", At(1), first.EntryHash, "irrelevant-for-this-check");

        skipped.VerifyLinksTo(first).Should().BeFalse();
    }
}
