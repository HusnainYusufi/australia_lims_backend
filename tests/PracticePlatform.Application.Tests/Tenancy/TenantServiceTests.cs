using FluentValidation;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Common;
using PracticePlatform.Application.Tenancy;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Tests.Tenancy;

public class TenantServiceTests
{
    private readonly FakeTenantRepository _repository = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TenantService _service;

    public TenantServiceTests()
    {
        _service = new TenantService(_repository, new CreateTenantRequestValidator(), _unitOfWork);
    }

    [Fact]
    public async Task CreateAsync_PersistsTenant_AndReturnsDto()
    {
        var dto = await _service.CreateAsync(new CreateTenantRequest("East-Point", "East Point Medical"));

        Assert.Equal("east-point", dto.Code);
        Assert.Equal("East Point Medical", dto.Name);
        Assert.Single(_repository.Tenants);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateCode_WithConflict()
    {
        _repository.Tenants.Add(Tenant.Create("east-point", "Existing"));

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.CreateAsync(new CreateTenantRequest("EAST-POINT", "Duplicate")));
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidRequest_WithValidationError()
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateAsync(new CreateTenantRequest("x", string.Empty)));
        Assert.Empty(_repository.Tenants);
    }

    [Fact]
    public async Task GetAsync_ThrowsNotFound_ForUnknownTenant()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.NewGuid()));
    }

    private sealed class FakeTenantRepository : ITenantRepository
    {
        public List<Tenant> Tenants { get; } = [];

        public void Add(Tenant tenant) => Tenants.Add(tenant);

        public Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Tenants.FirstOrDefault(t => t.Id == id));

        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default)
            => Task.FromResult(Tenants.Any(t => t.Code == code));

        public Task<IReadOnlyList<Tenant>> ListAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Tenant>>([.. Tenants.OrderBy(t => t.Code)]);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
