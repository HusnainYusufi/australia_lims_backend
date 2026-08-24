using PracticePlatform.Domain.Auditing;

namespace PracticePlatform.Domain.Tests.Auditing;

public class AuditHasherTests
{
    private static AuditEvent SampleEvent(string? previousHash = null, string payload = "{\"Name\":\"x\"}") => new()
    {
        TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        UserId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        Action = AuditActions.Create,
        EntityType = "Organisation",
        EntityId = "33333333-3333-3333-3333-333333333333",
        PayloadJson = payload,
        OccurredAtUtc = new DateTime(2026, 8, 24, 10, 30, 0, DateTimeKind.Utc),
        SourceIp = "10.0.0.1",
        CorrelationId = "abcd1234efgh5678",
        PreviousHash = previousHash,
    };

    [Fact]
    public void ComputeHash_IsDeterministic()
    {
        Assert.Equal(AuditHasher.ComputeHash(SampleEvent()), AuditHasher.ComputeHash(SampleEvent()));
    }

    [Fact]
    public void ComputeHash_ChangesWhenPayloadChanges()
    {
        var original = AuditHasher.ComputeHash(SampleEvent());
        var tampered = AuditHasher.ComputeHash(SampleEvent(payload: "{\"Name\":\"y\"}"));

        Assert.NotEqual(original, tampered);
    }

    [Fact]
    public void ComputeHash_DependsOnPreviousHash_SoTheChainIsTamperEvident()
    {
        var first = SampleEvent();
        first.Hash = AuditHasher.ComputeHash(first);

        var chained = AuditHasher.ComputeHash(SampleEvent(previousHash: first.Hash));
        var unchained = AuditHasher.ComputeHash(SampleEvent(previousHash: null));

        Assert.NotEqual(chained, unchained);
    }

    [Fact]
    public void ComputeHash_IsStableAcrossDatabasePrecisionLoss()
    {
        // PostgreSQL truncates timestamps to microseconds; sub-microsecond
        // ticks must not change the hash or chain verification would fail
        // after a round trip.
        var written = SampleEvent();
        var precise = new AuditEvent
        {
            TenantId = written.TenantId,
            UserId = written.UserId,
            Action = written.Action,
            EntityType = written.EntityType,
            EntityId = written.EntityId,
            PayloadJson = written.PayloadJson,
            OccurredAtUtc = written.OccurredAtUtc.AddTicks(7),
            SourceIp = written.SourceIp,
            CorrelationId = written.CorrelationId,
        };

        Assert.Equal(AuditHasher.ComputeHash(written), AuditHasher.ComputeHash(precise));
    }

    [Fact]
    public void ComputeHash_ProducesLowercaseSha256Hex()
    {
        var hash = AuditHasher.ComputeHash(SampleEvent());

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }
}
