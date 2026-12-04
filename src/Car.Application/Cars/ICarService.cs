using Car.Domain.Cars;

namespace Car.Application.Cars;

public interface ICarService
{
    Task<CarDetail> CreateAsync(Actor actor, CreateCarRequest request, string? idempotencyKey, CancellationToken cancellationToken);
    Task<CarDetail> UpdateAsync(Actor actor, Guid id, UpdateCarRequest request, CancellationToken cancellationToken);
    Task<CarDetail> TransitionAsync(Actor actor, Guid id, TransitionCarRequest request, CancellationToken cancellationToken);
    Task<CarDetail> ReassignAsync(Actor actor, Guid id, ReassignOwnerRequest request, CancellationToken cancellationToken);
    Task<PagedCars> ListAsync(Actor actor, CarListQuery query, CancellationToken cancellationToken);
    Task<CarDetail> GetAsync(Actor actor, Guid id, CancellationToken cancellationToken);
    Task<CarSummary> SummaryAsync(Actor actor, CancellationToken cancellationToken);
    Task<CarDetail> CommentAsync(Actor actor, Guid id, string? comment, CancellationToken cancellationToken);
}

public sealed record CarListQuery(
    string? Status,
    string? Severity,
    string? Plant,
    Guid? OwnerId,
    bool? Overdue,
    string? Search,
    string? Sort,
    int Page,
    int PageSize);
