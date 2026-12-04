using System.Security.Claims;
using System.Security.Cryptography;
using Car.Domain.Attachments;
using Car.Domain.Audit;
using Car.Domain.Cars;
using Car.Application.Abstractions;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Car.Api.Controllers;

[ApiController]
[Route("api/v1/cars/{carId:guid}/attachments")]
public sealed class AttachmentsController(CarDbContext db, IAttachmentStore store, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> List(Guid carId, CancellationToken cancellationToken)
    {
        var car = await FindVisibleAsync(carId, cancellationToken);
        if (car is null)
            return Problem(title: "CAR not found.", detail: "CAR not found.", statusCode: StatusCodes.Status404NotFound);

        var rows = await db.Attachments.AsNoTracking()
            .Where(item => item.CarId == carId && item.DeletedAt == null)
            .OrderByDescending(item => item.UploadedAt)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(rows.Select(item => item.UploadedBy), cancellationToken);
        return rows.Select(item => ToResponse(item, names)).ToList();
    }

    [HttpPost]
    [RequestSizeLimit(AttachmentRules.MaxBytes + (1024 * 1024))]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentRules.MaxBytes + (1024 * 1024))]
    public async Task<ActionResult<AttachmentResponse>> Upload(Guid carId, IFormFile? file, CancellationToken cancellationToken)
    {
        var car = await FindVisibleAsync(carId, cancellationToken);
        if (car is null)
            return Problem(title: "CAR not found.", detail: "CAR not found.", statusCode: StatusCodes.Status404NotFound);
        if (car.Status is CarStatus.Closed or CarStatus.Cancelled)
            return Problem(title: "This CAR is finished.", detail: "Files cannot be added.", statusCode: StatusCodes.Status400BadRequest);

        var userId = UserId();
        if (!CanAdd(car, userId))
            return Problem(title: "You cannot add a file to this CAR.", statusCode: StatusCodes.Status403Forbidden);
        if (file is null || file.Length == 0)
            return Problem(title: "The file is empty.", statusCode: StatusCodes.Status400BadRequest);

        await using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var existing = await db.Attachments.CountAsync(item => item.CarId == carId && item.DeletedAt == null, cancellationToken);
        var header = bytes.AsSpan(0, Math.Min(bytes.Length, 16));
        var reason = AttachmentRules.RejectionReason(file.FileName, bytes.LongLength, existing, header);
        if (reason is not null)
            return Problem(title: reason, detail: reason, statusCode: StatusCodes.Status400BadRequest);

        var id = Guid.NewGuid();
        var extension = Path.GetExtension(file.FileName);
        var storedName = $"{carId:N}/{id:N}{extension.ToLowerInvariant()}";
        buffer.Position = 0;
        await store.SaveAsync(storedName, buffer, cancellationToken);

        var now = clock.GetUtcNow();
        var attachment = new CarAttachment
        {
            Id = id,
            CarId = carId,
            FileName = Path.GetFileName(file.FileName),
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            SizeBytes = bytes.LongLength,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            StoredName = storedName,
            UploadedBy = userId,
            UploadedAt = now
        };
        db.Attachments.Add(attachment);
        db.CarHistory.Add(new CarHistoryEntry
        {
            Id = Guid.NewGuid(),
            CarId = carId,
            UserId = userId,
            Timestamp = now,
            Action = "AttachmentAdded",
            NewValue = attachment.FileName
        });
        await db.SaveChangesAsync(cancellationToken);
        var names = await NamesAsync([userId], cancellationToken);
        return CreatedAtAction(nameof(Download), new { carId, attachmentId = id }, ToResponse(attachment, names));
    }

    [HttpGet("{attachmentId:guid}")]
    public async Task<IActionResult> Download(Guid carId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await FindVisibleAsync(carId, cancellationToken) is null)
            return Problem(title: "CAR not found.", detail: "CAR not found.", statusCode: StatusCodes.Status404NotFound);

        var attachment = await db.Attachments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == attachmentId && item.CarId == carId && item.DeletedAt == null, cancellationToken);
        if (attachment is null)
            return Problem(title: "File not found.", detail: "File not found.", statusCode: StatusCodes.Status404NotFound);

        var stream = await store.OpenReadAsync(attachment.StoredName, cancellationToken);
        if (stream is null)
            return Problem(title: "File not found.", detail: "File not found.", statusCode: StatusCodes.Status404NotFound);

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, attachment.ContentType, attachment.FileName);
    }

    [HttpDelete("{attachmentId:guid}")]
    public async Task<IActionResult> Remove(Guid carId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var car = await FindVisibleAsync(carId, cancellationToken);
        if (car is null)
            return Problem(title: "CAR not found.", detail: "CAR not found.", statusCode: StatusCodes.Status404NotFound);
        if (car.Status is CarStatus.Closed or CarStatus.Cancelled)
            return Problem(title: "This CAR is finished.", detail: "Files stay as they are.", statusCode: StatusCodes.Status400BadRequest);

        var attachment = await db.Attachments.SingleOrDefaultAsync(item => item.Id == attachmentId && item.CarId == carId && item.DeletedAt == null, cancellationToken);
        if (attachment is null)
            return Problem(title: "File not found.", detail: "File not found.", statusCode: StatusCodes.Status404NotFound);

        var userId = UserId();
        var approver = User.IsInRole(CarRoles.Approver);
        if (attachment.UploadedBy != userId && !approver)
            return Problem(title: "You cannot remove a file from this CAR.", statusCode: StatusCodes.Status403Forbidden);

        var now = clock.GetUtcNow();
        attachment.DeletedAt = now;
        attachment.DeletedBy = userId;
        db.CarHistory.Add(new CarHistoryEntry
        {
            Id = Guid.NewGuid(),
            CarId = carId,
            UserId = userId,
            Timestamp = now,
            Action = "AttachmentRemoved",
            OldValue = attachment.FileName
        });
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<CorrectiveActionRequest?> FindVisibleAsync(Guid carId, CancellationToken cancellationToken)
    {
        var car = await db.Cars.AsNoTracking().SingleOrDefaultAsync(item => item.Id == carId, cancellationToken);
        var actor = new Actor(
            UserId(),
            User.IsInRole(CarRoles.Initiator),
            User.IsInRole(CarRoles.Owner),
            User.IsInRole(CarRoles.Approver));
        return car is not null && CarWorkflow.CanView(actor, car.InitiatorId, car.OwnerId, car.ApproverId) ? car : null;
    }

    private bool CanAdd(CorrectiveActionRequest car, Guid userId) =>
        User.IsInRole(CarRoles.Approver) || car.InitiatorId == userId || car.OwnerId == userId;

    private Guid UserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.Distinct().ToArray();
        if (wanted.Length == 0)
            return [];
        return await db.Users.AsNoTracking()
            .Where(user => wanted.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.DisplayName, cancellationToken);
    }

    private static AttachmentResponse ToResponse(CarAttachment item, IReadOnlyDictionary<Guid, string> names) =>
        new(item.Id, item.FileName, item.ContentType, item.SizeBytes, names.GetValueOrDefault(item.UploadedBy) ?? "", item.UploadedAt);
}

public sealed record AttachmentResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string UploadedByName,
    DateTimeOffset UploadedAt);
