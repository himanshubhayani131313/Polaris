using Car.Application.Abstractions;
using Car.Application.Notifications;
using Car.Application.Cars;
using Car.Domain.Audit;
using Car.Domain.Cars;
using Car.Domain.Identity;
using Car.Domain.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Infrastructure.Cars;

public sealed class CarService(CarDbContext db, ICarNumberAllocator numbers, INotificationRedirect redirect, CarLinks links, CarIdempotencyStore idempotency, TimeProvider clock) : ICarService
{
    private static readonly string[] Plants = ["Acme Rockets - Plant 1", "Acme Rockets - Plant 2"];

    public async Task<CarDetail> CreateAsync(Actor actor, CreateCarRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (!actor.HasInitiatorRights)
            throw new CarRequestException(403, "You cannot raise a CAR.");

        if (!string.IsNullOrWhiteSpace(idempotencyKey) && idempotency.TryGet(actor.UserId, idempotencyKey, out var existingId))
            return await GetAsync(actor, existingId, cancellationToken);

        var title = RequireText(request.Title, "Title", CarLimits.Title);
        var description = RequireText(request.Description, "Description", CarLimits.Description);
        var source = ParseSource(request.Source);
        var severity = ParseSeverity(request.Severity);
        var plant = RequirePlant(request.Plant);
        var line = Optional(request.Line, "Line", CarLimits.Line);
        var partNumber = Optional(request.PartNumber, "Part number", CarLimits.PartNumber);
        await RequirePeopleAsync(request.OwnerId, request.ApproverId, cancellationToken);

        var now = clock.GetUtcNow();
        var car = new CorrectiveActionRequest
        {
            Id = Guid.NewGuid(),
            Number = await numbers.NextAsync(cancellationToken),
            Title = title,
            Description = description,
            Source = source,
            Severity = severity,
            Plant = plant,
            Line = line,
            PartNumber = partNumber,
            InitiatorId = actor.UserId,
            OwnerId = request.OwnerId,
            ApproverId = request.ApproverId,
            DueDate = request.DueDate,
            Status = CarStatus.Draft,
            CreatedAt = now
        };
        db.Cars.Add(car);
        db.CarHistory.Add(History(car.Id, actor.UserId, now, "Created", null, null, null, null, null, null));
        await db.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            idempotency.Remember(actor.UserId, idempotencyKey, car.Id);

        return await GetAsync(actor, car.Id, cancellationToken);
    }

    public async Task<CarDetail> UpdateAsync(Actor actor, Guid id, UpdateCarRequest request, CancellationToken cancellationToken)
    {
        var car = await TrackAsync(id, actor, cancellationToken);
        ExpectVersion(car, request.RowVersion);
        var now = clock.GetUtcNow();

        if (car.Status == CarStatus.Draft)
        {
            var title = RequireText(request.Title, "Title", CarLimits.Title);
            var description = RequireText(request.Description, "Description", CarLimits.Description);
            var source = ParseSource(request.Source);
            var severity = ParseSeverity(request.Severity);
            var plant = RequirePlant(request.Plant);
            var line = Optional(request.Line, "Line", CarLimits.Line);
            var partNumber = Optional(request.PartNumber, "Part number", CarLimits.PartNumber);
            await RequirePeopleAsync(request.OwnerId, request.ApproverId, cancellationToken);
            Change(car, actor, CarField.Title, car.Title, title, value => car.Title = value ?? "", now);
            Change(car, actor, CarField.Description, car.Description, description, value => car.Description = value ?? "", now);
            Change(car, actor, CarField.Source, car.Source.ToString(), source.ToString(), _ => car.Source = source, now);
            Change(car, actor, CarField.Severity, car.Severity.ToString(), severity.ToString(), _ => car.Severity = severity, now);
            Change(car, actor, CarField.Plant, car.Plant, plant, value => car.Plant = value ?? "", now);
            Change(car, actor, CarField.Line, car.Line, line, value => car.Line = value, now);
            Change(car, actor, CarField.PartNumber, car.PartNumber, partNumber, value => car.PartNumber = value, now);
            await ChangePersonAsync(car, actor, CarField.Owner, car.OwnerId, request.OwnerId, value => car.OwnerId = value, now, cancellationToken);
            await ChangePersonAsync(car, actor, CarField.Approver, car.ApproverId, request.ApproverId, value => car.ApproverId = value, now, cancellationToken);
            Change(car, actor, CarField.DueDate, car.DueDate?.ToString("yyyy-MM-dd"), request.DueDate?.ToString("yyyy-MM-dd"), _ => car.DueDate = request.DueDate, now);
            GuardEdit(actor, car, CarField.Title);
        }
        else if (car.Status == CarStatus.Containment)
            ApplyLongText(car, actor, CarField.ContainmentAction, car.ContainmentAction, request.ContainmentAction, value => car.ContainmentAction = value, now);
        else if (car.Status == CarStatus.RootCauseAnalysis)
            ApplyLongText(car, actor, CarField.RootCause, car.RootCause, request.RootCause, value => car.RootCause = value, now);
        else if (car.Status == CarStatus.CorrectiveAction)
            ApplyLongText(car, actor, CarField.CorrectiveActionPlan, car.CorrectiveActionPlan, request.CorrectiveActionPlan, value => car.CorrectiveActionPlan = value, now);
        else if (car.Status == CarStatus.Verification)
            ApplyLongText(car, actor, CarField.VerificationNotes, car.VerificationNotes, request.VerificationNotes, value => car.VerificationNotes = value, now);
        else
            throw new CarRequestException(400, "This CAR cannot be edited.");

        await SaveAsync(cancellationToken);
        return await GetAsync(actor, car.Id, cancellationToken);
    }

    public async Task<CarDetail> TransitionAsync(Actor actor, Guid id, TransitionCarRequest request, CancellationToken cancellationToken)
    {
        var car = await TrackAsync(id, actor, cancellationToken);
        ExpectVersion(car, request.RowVersion);
        if (!Enum.TryParse<CarStatus>(request.ToStatus, out var to) || to == CarStatus.Draft)
            throw new CarRequestException(400, "That transition is not allowed.");

        var approverOk = car.ApproverId is null || await HasRoleAsync(car.ApproverId.Value, CarRoles.Approver, cancellationToken);
        var command = new TransitionCommand(
            to,
            Optional(request.Comment, "Comment", CarLimits.Comment),
            Optional(request.ContainmentAction, "Containment action", CarLimits.LongText),
            Optional(request.RootCause, "Root cause", CarLimits.LongText),
            Optional(request.CorrectiveActionPlan, "Corrective action plan", CarLimits.LongText),
            Optional(request.VerificationNotes, "Verification notes", CarLimits.LongText));
        var decision = CarWorkflow.Evaluate(car, actor, command, Today(), approverOk);
        if (!decision.Allowed)
            throw new CarRequestException(400, decision.Reason ?? "That transition is not allowed.");

        var from = car.Status;
        CopyStepText(car, command);
        car.Status = to;
        if (to == CarStatus.Closed)
            car.ClosedAt = clock.GetUtcNow();

        var now = clock.GetUtcNow();
        db.CarHistory.Add(History(car.Id, actor.UserId, now, "Transition", from.ToString(), to.ToString(), null, null, null, command.Comment));
        await QueueForTransitionAsync(car, from, to, cancellationToken);
        await SaveAsync(cancellationToken);
        return await GetAsync(actor, car.Id, cancellationToken);
    }

    public async Task<CarDetail> ReassignAsync(Actor actor, Guid id, ReassignOwnerRequest request, CancellationToken cancellationToken)
    {
        var car = await TrackAsync(id, actor, cancellationToken);
        ExpectVersion(car, request.RowVersion);
        if (!CarWorkflow.CanReassignOwner(car.Status, actor.IsApprover))
            throw new CarRequestException(400, "Only an approver can change the owner.");
        if (!await CanOwnAsync(request.OwnerId, cancellationToken))
            throw new CarRequestException(400, "Owner must be a user who can own a CAR.");

        var now = clock.GetUtcNow();
        if (car.OwnerId != request.OwnerId)
        {
            var names = await NamesAsync([car.OwnerId, request.OwnerId], cancellationToken);
            db.CarHistory.Add(History(
                car.Id,
                actor.UserId,
                now,
                "FieldChanged",
                null,
                null,
                CarField.Owner.ToString(),
                car.OwnerId is Guid oldOwner ? names.GetValueOrDefault(oldOwner) : null,
                names.GetValueOrDefault(request.OwnerId),
                null));
            car.OwnerId = request.OwnerId;
        }
        await QueueEmailAsync(car, "Reassigned", request.OwnerId, "Owner changed", cancellationToken);
        await SaveAsync(cancellationToken);
        return await GetAsync(actor, car.Id, cancellationToken);
    }

    public async Task<CarDetail> CommentAsync(Actor actor, Guid id, string? comment, CancellationToken cancellationToken)
    {
        var car = await db.Cars.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        if (!CarWorkflow.CanView(actor, car.InitiatorId, car.OwnerId, car.ApproverId))
            throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        if (!CarWorkflow.CanComment(car.Status))
            throw new CarRequestException(400, "Comments are closed once a CAR is Closed or Cancelled.");
        var text = RequireText(comment, "Comment", CarLimits.Comment);
        db.CarHistory.Add(History(car.Id, actor.UserId, clock.GetUtcNow(), "Comment", null, null, null, null, null, text));
        await SaveAsync(cancellationToken);
        return await GetAsync(actor, car.Id, cancellationToken);
    }

    public async Task<PagedCars> ListAsync(Actor actor, CarListQuery query, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(query.PageSize <= 0 ? 20 : query.PageSize, 1, 50);
        var page = Math.Max(query.Page, 1);
        var cars = Filter(Visible(db.Cars.AsNoTracking(), actor), query);
        var total = await cars.CountAsync(cancellationToken);
        cars = query.Sort == "dueDate"
            ? cars.OrderBy(car => car.DueDate == null).ThenBy(car => car.DueDate)
            : cars.OrderByDescending(car => car.CreatedAt);
        var rows = await cars.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var names = await NamesAsync(rows.Select(car => car.OwnerId).Concat(rows.Select(car => car.ApproverId)), cancellationToken);
        var today = Today();
        var items = rows.Select(car => new CarListItem(
            car.Id,
            car.Number,
            car.Title,
            car.Status.ToString(),
            car.Severity.ToString(),
            car.Plant,
            car.PartNumber,
            car.OwnerId,
            car.OwnerId is Guid owner ? names.GetValueOrDefault(owner) : null,
            car.ApproverId,
            car.ApproverId is Guid approver ? names.GetValueOrDefault(approver) : null,
            car.DueDate,
            IsOverdue(car, today))).ToList();
        return new PagedCars(items, page, pageSize, total);
    }

    public async Task<CarDetail> GetAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        var car = await db.Cars.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        if (!CarWorkflow.CanView(actor, car.InitiatorId, car.OwnerId, car.ApproverId))
            throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        var history = await db.CarHistory.AsNoTracking()
            .Where(item => item.CarId == id)
            .OrderByDescending(item => item.Timestamp)
            .ToListAsync(cancellationToken);
        var ids = history.Select(item => (Guid?)item.UserId)
            .Append(car.InitiatorId)
            .Append(car.OwnerId)
            .Append(car.ApproverId);
        var names = await NamesAsync(ids, cancellationToken);
        return ToDetail(car, actor, history, names);
    }

    public async Task<CarSummary> SummaryAsync(Actor actor, CancellationToken cancellationToken)
    {
        var cars = await Visible(db.Cars.AsNoTracking(), actor)
            .Select(car => new { car.Status, car.Severity, car.DueDate })
            .ToListAsync(cancellationToken);
        var today = Today();
        var byStatus = Enum.GetValues<CarStatus>().ToDictionary(status => status.ToString(), status => cars.Count(car => car.Status == status));
        var bySeverity = Enum.GetValues<CarSeverity>().ToDictionary(severity => severity.ToString(), severity => cars.Count(car => car.Severity == severity));
        var overdue = cars.Count(car => car.DueDate is DateOnly due && due < today && car.Status is not CarStatus.Closed and not CarStatus.Cancelled);
        return new CarSummary(byStatus, bySeverity, overdue);
    }

    private static IQueryable<CorrectiveActionRequest> Visible(IQueryable<CorrectiveActionRequest> cars, Actor actor)
    {
        var userId = actor.UserId;
        var initiator = actor.IsInitiator;
        var owner = actor.IsOwner;
        var approver = actor.IsApprover;
        if (!initiator && !owner && !approver)
            return cars.Where(car => false);
        return cars.Where(car =>
            (initiator && car.InitiatorId == userId) ||
            (owner && car.OwnerId == userId) ||
            (approver && (car.ApproverId == userId || car.OwnerId == userId)));
    }

    private IQueryable<CorrectiveActionRequest> Filter(IQueryable<CorrectiveActionRequest> cars, CarListQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<CarStatus>(query.Status, out var status))
                throw new CarRequestException(400, "Status is not recognized.");
            cars = cars.Where(car => car.Status == status);
        }
        if (!string.IsNullOrWhiteSpace(query.Severity))
        {
            if (!Enum.TryParse<CarSeverity>(query.Severity, out var severity))
                throw new CarRequestException(400, "Severity is not recognized.");
            cars = cars.Where(car => car.Severity == severity);
        }
        if (!string.IsNullOrWhiteSpace(query.Plant))
            cars = cars.Where(car => car.Plant == query.Plant);
        if (query.OwnerId is Guid ownerId)
            cars = cars.Where(car => car.OwnerId == ownerId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            cars = cars.Where(car =>
                car.Number.Contains(term) ||
                car.Title.Contains(term) ||
                (car.PartNumber != null && car.PartNumber.Contains(term)));
        }
        if (query.Overdue is bool overdue)
        {
            var today = Today();
            cars = overdue
                ? cars.Where(car => car.DueDate < today && car.Status != CarStatus.Closed && car.Status != CarStatus.Cancelled)
                : cars.Where(car => car.DueDate == null || car.DueDate >= today || car.Status == CarStatus.Closed || car.Status == CarStatus.Cancelled);
        }
        return cars;
    }

    private CarDetail ToDetail(CorrectiveActionRequest car, Actor actor, IReadOnlyList<CarHistoryEntry> history, IReadOnlyDictionary<Guid, string> names)
    {
        var today = Today();
        return new CarDetail(
            car.Id,
            car.Number,
            car.Title,
            car.Description,
            car.Source.ToString(),
            car.Severity.ToString(),
            car.Plant,
            car.Line,
            car.PartNumber,
            car.InitiatorId,
            names.GetValueOrDefault(car.InitiatorId) ?? "",
            car.OwnerId,
            car.OwnerId is Guid owner ? names.GetValueOrDefault(owner) : null,
            car.ApproverId,
            car.ApproverId is Guid approver ? names.GetValueOrDefault(approver) : null,
            car.DueDate,
            car.ContainmentAction,
            car.RootCause,
            car.CorrectiveActionPlan,
            car.VerificationNotes,
            car.Status.ToString(),
            IsOverdue(car, today),
            car.CreatedAt,
            car.ClosedAt,
            Convert.ToBase64String(car.RowVersion),
            Allowed(car, actor),
            history.Select(item => new CarHistoryItem(
                item.Timestamp,
                item.Action,
                item.FromStatus,
                item.ToStatus,
                item.Field,
                item.OldValue,
                item.NewValue,
                item.Comment,
                names.GetValueOrDefault(item.UserId) ?? "")).ToList());
    }

    private static IReadOnlyList<string> Allowed(CorrectiveActionRequest car, Actor actor)
    {
        var allowed = new List<string>();
        foreach (var status in CarWorkflow.AllowedNext(car.Status))
        {
            var permitted = status switch
            {
                CarStatus.Cancelled => actor.IsApprover,
                CarStatus.Open => actor.UserId == car.InitiatorId && actor.HasInitiatorRights,
                CarStatus.Closed => actor.IsApprover,
                CarStatus.CorrectiveAction when car.Status == CarStatus.Verification => actor.IsApprover,
                _ => car.OwnerId == actor.UserId && actor.HasOwnerRights
            };
            if (permitted)
                allowed.Add(status.ToString());
        }
        return allowed;
    }

    private async Task<CorrectiveActionRequest> TrackAsync(Guid id, Actor actor, CancellationToken cancellationToken)
    {
        var car = await db.Cars.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        if (!CarWorkflow.CanView(actor, car.InitiatorId, car.OwnerId, car.ApproverId))
            throw new CarRequestException(404, "CAR not found.", "CAR not found.");
        return car;
    }

    private void ExpectVersion(CorrectiveActionRequest car, string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new CarRequestException(400, "Row version is required.");
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(token);
        }
        catch (FormatException)
        {
            throw new CarRequestException(400, "Row version is invalid.");
        }
        db.Entry(car).Property(item => item.RowVersion).OriginalValue = bytes;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new CarRequestException(409, "This CAR changed. Reload.", "This CAR changed. Reload.");
        }
    }

    private void ApplyLongText(CorrectiveActionRequest car, Actor actor, CarField field, string? current, string? incoming, Action<string?> assign, DateTimeOffset now)
    {
        GuardEdit(actor, car, field);
        var text = Optional(incoming, field.ToString(), CarLimits.LongText);
        Change(car, actor, field, current, text, assign, now);
    }

    private void GuardEdit(Actor actor, CorrectiveActionRequest car, CarField field)
    {
        if (!CarWorkflow.CanEdit(field, car.Status, actor, car.InitiatorId, car.OwnerId))
            throw new CarRequestException(400, "You cannot edit this CAR.");
    }

    private void Change(CorrectiveActionRequest car, Actor actor, CarField field, string? current, string? next, Action<string?> assign, DateTimeOffset now)
    {
        if (string.Equals(current ?? "", next ?? "", StringComparison.Ordinal))
            return;
        GuardEdit(actor, car, field);
        assign(next);
        db.CarHistory.Add(History(car.Id, actor.UserId, now, "FieldChanged", null, null, field.ToString(), current, next, null));
    }

    private async Task ChangePersonAsync(CorrectiveActionRequest car, Actor actor, CarField field, Guid? current, Guid? next, Action<Guid?> assign, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (current == next)
            return;
        GuardEdit(actor, car, field);
        assign(next);
        var names = await NamesAsync([current, next], cancellationToken);
        db.CarHistory.Add(History(
            car.Id,
            actor.UserId,
            now,
            "FieldChanged",
            null,
            null,
            field.ToString(),
            current is Guid oldId ? names.GetValueOrDefault(oldId) : null,
            next is Guid newId ? names.GetValueOrDefault(newId) : null,
            null));
    }

    private static void CopyStepText(CorrectiveActionRequest car, TransitionCommand command)
    {
        if (!string.IsNullOrWhiteSpace(command.ContainmentAction))
            car.ContainmentAction = command.ContainmentAction;
        if (!string.IsNullOrWhiteSpace(command.RootCause))
            car.RootCause = command.RootCause;
        if (!string.IsNullOrWhiteSpace(command.CorrectiveActionPlan))
            car.CorrectiveActionPlan = command.CorrectiveActionPlan;
        if (!string.IsNullOrWhiteSpace(command.VerificationNotes))
            car.VerificationNotes = command.VerificationNotes;
    }

    private async Task QueueForTransitionAsync(CorrectiveActionRequest car, CarStatus from, CarStatus to, CancellationToken cancellationToken)
    {
        if (to == CarStatus.Open && car.OwnerId is Guid owner && car.ApproverId is Guid approver)
        {
            await QueueEmailAsync(car, "Opened", owner, "Opened", cancellationToken);
            await QueueEmailAsync(car, "Opened", approver, "Opened", cancellationToken);
            await QueueTeamsAsync(car, "Opened", "Opened", cancellationToken);
        }
        else if (to == CarStatus.Verification && car.ApproverId is Guid verifyApprover)
            await QueueEmailAsync(car, "SentToVerification", verifyApprover, "Sent for verification", cancellationToken);
        else if (to == CarStatus.Closed)
        {
            await QueueEmailAsync(car, "Closed", car.InitiatorId, "Closed", cancellationToken);
            if (car.OwnerId is Guid closedOwner)
                await QueueEmailAsync(car, "Closed", closedOwner, "Closed", cancellationToken);
            await QueueTeamsAsync(car, "Closed", "Closed", cancellationToken);
        }
        else if (from == CarStatus.Verification && to == CarStatus.CorrectiveAction && car.OwnerId is Guid rejectedOwner)
            await QueueEmailAsync(car, "Rejected", rejectedOwner, "Rejected", cancellationToken);
        else if (to == CarStatus.Cancelled)
        {
            await QueueEmailAsync(car, "Cancelled", car.InitiatorId, "Cancelled", cancellationToken);
            if (car.OwnerId is Guid cancelledOwner)
                await QueueEmailAsync(car, "Cancelled", cancelledOwner, "Cancelled", cancellationToken);
            await QueueTeamsAsync(car, "Cancelled", "Cancelled", cancellationToken);
        }
    }

    private async Task QueueEmailAsync(CorrectiveActionRequest car, string eventType, Guid userId, string whatChanged, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
            return;
        var recipient = redirect.RedirectEmail(user.Email) ?? user.Email;
        await AddOutboxAsync(car, eventType, OutboxChannels.Email, recipient, $"{eventType}:{car.Id}:{user.Email}", whatChanged, cancellationToken);
    }

    private Task QueueTeamsAsync(CorrectiveActionRequest car, string eventType, string whatChanged, CancellationToken cancellationToken) =>
        AddOutboxAsync(car, eventType, OutboxChannels.Teams, "car-demo", $"{eventType}:{car.Id}:teams", whatChanged, cancellationToken);

    private async Task AddOutboxAsync(CorrectiveActionRequest car, string eventType, string channel, string recipient, string dedupKey, string whatChanged, CancellationToken cancellationToken)
    {
        if (db.NotificationOutbox.Local.Any(item => item.DedupKey == dedupKey))
            return;
        if (await db.NotificationOutbox.AnyAsync(item => item.DedupKey == dedupKey, cancellationToken))
            return;
        db.NotificationOutbox.Add(new NotificationOutboxEntry
        {
            Id = Guid.NewGuid(),
            CarId = car.Id,
            EventType = eventType,
            Channel = channel,
            Recipient = recipient,
            PayloadJson = NotificationPayload.Create(car.Number, car.Title, car.Severity.ToString(), car.Status.ToString(), car.DueDate, whatChanged, links.Car(car.Id)),
            CreatedAt = clock.GetUtcNow(),
            NextAttemptAt = clock.GetUtcNow(),
            DedupKey = dedupKey
        });
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid?> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.Where(id => id is not null).Select(id => id!.Value).Distinct().ToArray();
        if (wanted.Length == 0)
            return [];
        return await db.Users.AsNoTracking()
            .Where(user => wanted.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.DisplayName, cancellationToken);
    }

    private async Task RequirePeopleAsync(Guid? ownerId, Guid? approverId, CancellationToken cancellationToken)
    {
        if (ownerId is Guid owner && !await CanOwnAsync(owner, cancellationToken))
            throw new CarRequestException(400, "Owner must be a user who can own a CAR.");
        if (approverId is Guid approver && !await HasRoleAsync(approver, CarRoles.Approver, cancellationToken))
            throw new CarRequestException(400, "Approver must be a user with the Approver role.");
    }

    private async Task<bool> CanOwnAsync(Guid userId, CancellationToken cancellationToken) =>
        await HasRoleAsync(userId, CarRoles.Owner, cancellationToken) || await HasRoleAsync(userId, CarRoles.Approver, cancellationToken);

    private Task<bool> HasRoleAsync(Guid userId, string role, CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(item => item.UserId == userId && item.Role == role, cancellationToken);

    private static CarHistoryEntry History(Guid carId, Guid userId, DateTimeOffset at, string action, string? from, string? to, string? field, string? oldValue, string? newValue, string? comment) =>
        new()
        {
            Id = Guid.NewGuid(),
            CarId = carId,
            UserId = userId,
            Timestamp = at,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Field = field,
            OldValue = oldValue,
            NewValue = newValue,
            Comment = comment
        };

    private DateOnly Today()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.Local);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private static bool IsOverdue(CorrectiveActionRequest car, DateOnly today) =>
        car.DueDate is DateOnly due && due < today && car.Status is not CarStatus.Closed and not CarStatus.Cancelled;

    private static string RequireText(string? value, string name, int max)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0)
            throw new CarRequestException(400, $"{name} is required.");
        if (text.Length > max)
            throw new CarRequestException(400, $"{name} must be {max} characters or fewer.");
        return text;
    }

    private static string? Optional(string? value, string name, int max)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0)
            return null;
        if (text.Length > max)
            throw new CarRequestException(400, $"{name} must be {max} characters or fewer.");
        return text;
    }

    private static string RequirePlant(string? value)
    {
        var plant = value?.Trim() ?? "";
        if (!Plants.Contains(plant))
            throw new CarRequestException(400, "Plant is required.");
        return plant;
    }

    private static CarSource ParseSource(string? value)
    {
        if (!Enum.TryParse<CarSource>(value, out var source))
            throw new CarRequestException(400, "Source is required.");
        return source;
    }

    private static CarSeverity ParseSeverity(string? value)
    {
        if (!Enum.TryParse<CarSeverity>(value, out var severity))
            throw new CarRequestException(400, "Severity is required.");
        return severity;
    }
}
