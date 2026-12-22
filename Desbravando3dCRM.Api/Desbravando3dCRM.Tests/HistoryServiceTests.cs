using Desbravando3dCRM.Application.Services;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.History;

namespace Desbravando3dCRM.Tests;

public sealed class HistoryServiceTests
{
    private readonly Probe _repository = new();
    private readonly User _viewer = User.Invite(Guid.NewGuid(), "Ana", "ana@example.org",
        ["orders:manage", "pricing:view", "supplies:view", "finance:view", "audit:view"], DateTime.UtcNow);

    [Theory]
    [InlineData("orders", "order", "123", 10)]
    [InlineData("finance", null, null, 20)]
    [InlineData("pricing", "energy-printer", "config", 30)]
    [InlineData("supplies", "unit-supply", "123", 20)]
    public async Task FiltersBeforePaging(string area, string? type, string? id, int size)
    {
        await new HistoryService(_repository).ListAsync(_viewer, area, type, id, 3, size);
        Assert.Equal(_viewer.CompanyId, _repository.Company);
        Assert.Equal(area, _repository.Area);
        Assert.Equal(type, _repository.Reference?.Type);
        Assert.Equal(id, _repository.Reference?.Id);
        Assert.Equal(2L * size, _repository.Offset);
        Assert.Equal(size, _repository.Size);
    }

    [Theory]
    [InlineData("orders", "order", null, 1, 10)]
    [InlineData("orders", null, "123", 1, 10)]
    [InlineData("orders", "order", " ", 1, 10)]
    [InlineData("orders", "product", "123", 1, 10)]
    [InlineData("orders", "unknown", "123", 1, 10)]
    [InlineData("unknown", null, null, 1, 10)]
    [InlineData("orders", null, null, 0, 10)]
    [InlineData("orders", null, null, 1, 100)]
    public async Task RejectsInvalidFilters(string area, string? type, string? id, int page, int size)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new HistoryService(_repository).ListAsync(_viewer, area, type, id, page, size));
        Assert.Null(_repository.Area);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("products")]
    public async Task AuditPermissionDoesNotBypassArea(string area)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new HistoryService(_repository).ListAsync(_viewer, area, null, null, 1, 10));
        Assert.Null(_repository.Area);
    }

    private sealed class Probe : IHistoryRepository
    {
        public Guid Company;
        public string? Area;
        public HistoryReference? Reference;
        public long Offset;
        public int Size;

        public Task<HistoryPage> ListAsync(Guid companyId, string area, HistoryReference? reference,
            long offset, int pageSize, CancellationToken cancellationToken)
        {
            (Company, Area, Reference, Offset, Size) = (companyId, area, reference, offset, pageSize);
            return Task.FromResult(new HistoryPage([], 0));
        }
    }
}
