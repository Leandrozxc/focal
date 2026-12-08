using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IStudyPlanService
{
    Task<IReadOnlyList<StudyPlanItemDto>> GetPlanItemsAsync(string userId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<ServiceResult<StudyPlanItemDto>> CreatePlanItemAsync(string userId, CreateStudyPlanItemRequest request, CancellationToken ct = default);
    Task<ServiceResult<StudyPlanItemDto>> ToggleCompletedAsync(string userId, int itemId, CancellationToken ct = default);
    Task<ServiceResult> DeletePlanItemAsync(string userId, int itemId, CancellationToken ct = default);
}

public sealed class StudyPlanService : IStudyPlanService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public StudyPlanService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<StudyPlanItemDto>> GetPlanItemsAsync(
        string userId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.StudyPlanItems
            .AsNoTracking()
            .Include(p => p.Subject)
            .Include(p => p.StudyTask)
            .Where(p => p.UserId == userId && p.PlannedDate >= fromDate && p.PlannedDate <= toDate)
            .OrderBy(p => p.PlannedDate)
            .ThenBy(p => p.IsCompleted)
            .ThenBy(p => p.CreatedAtUtc)
            .Select(p => MapToDto(p))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<StudyPlanItemDto>> CreatePlanItemAsync(
        string userId,
        CreateStudyPlanItemRequest request,
        CancellationToken ct = default)
    {
        var title = request.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return ServiceResult<StudyPlanItemDto>.Fail("Activity title is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        Subject? subject = null;
        if (request.SubjectId.HasValue)
        {
            subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == request.SubjectId.Value && s.UserId == userId, ct);
            if (subject is null)
            {
                return ServiceResult<StudyPlanItemDto>.Fail("Selected subject was not found.");
            }
        }

        StudyTask? task = null;
        if (request.StudyTaskId.HasValue)
        {
            task = await db.StudyTasks.Include(t => t.Subject).FirstOrDefaultAsync(t => t.Id == request.StudyTaskId.Value && t.UserId == userId, ct);
            if (task is null)
            {
                return ServiceResult<StudyPlanItemDto>.Fail("Selected study task was not found.");
            }
            subject ??= task.Subject;
        }

        var item = new StudyPlanItem
        {
            UserId = userId,
            PlannedDate = request.PlannedDate,
            Title = title,
            IntentionNote = string.IsNullOrWhiteSpace(request.IntentionNote) ? null : request.IntentionNote.Trim(),
            ScheduledTimeLabel = string.IsNullOrWhiteSpace(request.ScheduledTimeLabel) ? null : request.ScheduledTimeLabel.Trim(),
            PlannedMinutes = request.PlannedMinutes,
            SubjectId = subject?.Id,
            StudyTaskId = task?.Id,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.StudyPlanItems.Add(item);
        await db.SaveChangesAsync(ct);

        item.Subject = subject;
        item.StudyTask = task;
        return ServiceResult<StudyPlanItemDto>.Ok(MapToDto(item));
    }

    public async Task<ServiceResult<StudyPlanItemDto>> ToggleCompletedAsync(string userId, int itemId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.StudyPlanItems
            .Include(p => p.Subject)
            .Include(p => p.StudyTask)
            .FirstOrDefaultAsync(p => p.Id == itemId && p.UserId == userId, ct);

        if (item is null)
        {
            return ServiceResult<StudyPlanItemDto>.Fail("Study plan item not found.");
        }

        item.IsCompleted = !item.IsCompleted;
        await db.SaveChangesAsync(ct);
        return ServiceResult<StudyPlanItemDto>.Ok(MapToDto(item));
    }

    public async Task<ServiceResult> DeletePlanItemAsync(string userId, int itemId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.StudyPlanItems.FirstOrDefaultAsync(p => p.Id == itemId && p.UserId == userId, ct);
        if (item is null)
        {
            return ServiceResult.Fail("Study plan item not found.");
        }

        db.StudyPlanItems.Remove(item);
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    private static StudyPlanItemDto MapToDto(StudyPlanItem p) => new()
    {
        Id = p.Id,
        PlannedDate = p.PlannedDate,
        Title = p.Title,
        IntentionNote = p.IntentionNote,
        ScheduledTimeLabel = p.ScheduledTimeLabel,
        PlannedMinutes = p.PlannedMinutes,
        SubjectId = p.SubjectId,
        SubjectName = p.Subject?.Name,
        StudyTaskId = p.StudyTaskId,
        TaskTitle = p.StudyTask?.Title,
        IsCompleted = p.IsCompleted
    };
}
