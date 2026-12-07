using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface ITaskService
{
    Task<IReadOnlyList<StudyTaskDto>> GetTasksAsync(string userId, bool? isCompleted = null, int? subjectId = null, CancellationToken ct = default);
    Task<StudyTaskDto?> GetTaskByIdAsync(string userId, int taskId, CancellationToken ct = default);
    Task<ServiceResult<StudyTaskDto>> CreateTaskAsync(string userId, CreateTaskRequest request, CancellationToken ct = default);
    Task<ServiceResult<StudyTaskDto>> UpdateTaskAsync(string userId, int taskId, UpdateTaskRequest request, CancellationToken ct = default);
    Task<ServiceResult<StudyTaskDto>> ToggleCompletionAsync(string userId, int taskId, CancellationToken ct = default);
    Task<ServiceResult> DeleteTaskAsync(string userId, int taskId, CancellationToken ct = default);
}

public sealed class TaskService : ITaskService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public TaskService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<StudyTaskDto>> GetTasksAsync(
        string userId,
        bool? isCompleted = null,
        int? subjectId = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var query = db.StudyTasks
            .AsNoTracking()
            .Include(t => t.Subject)
            .Where(t => t.UserId == userId);

        if (isCompleted.HasValue)
        {
            query = query.Where(t => t.IsCompleted == isCompleted.Value);
        }

        if (subjectId.HasValue)
        {
            query = query.Where(t => t.SubjectId == subjectId.Value);
        }

        return await query
            .OrderBy(t => t.IsCompleted)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.DueDateUtc ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Select(t => MapToDto(t))
            .ToListAsync(ct);
    }

    public async Task<StudyTaskDto?> GetTaskByIdAsync(string userId, int taskId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var task = await db.StudyTasks
            .AsNoTracking()
            .Include(t => t.Subject)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, ct);

        return task is null ? null : MapToDto(task);
    }

    public async Task<ServiceResult<StudyTaskDto>> CreateTaskAsync(
        string userId,
        CreateTaskRequest request,
        CancellationToken ct = default)
    {
        var title = request.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return ServiceResult<StudyTaskDto>.Fail("Task title is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        Subject? subject = null;
        if (request.SubjectId.HasValue)
        {
            subject = await db.Subjects.FirstOrDefaultAsync(
                s => s.Id == request.SubjectId.Value && s.UserId == userId, ct);
            if (subject is null)
            {
                return ServiceResult<StudyTaskDto>.Fail("Selected subject was not found.");
            }
        }

        var task = new StudyTask
        {
            UserId = userId,
            Title = title,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            SubjectId = subject?.Id,
            Priority = request.Priority,
            DueDateUtc = request.DueDateUtc?.ToUniversalTime(),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        db.StudyTasks.Add(task);
        await db.SaveChangesAsync(ct);

        task.Subject = subject;
        return ServiceResult<StudyTaskDto>.Ok(MapToDto(task));
    }

    public async Task<ServiceResult<StudyTaskDto>> UpdateTaskAsync(
        string userId,
        int taskId,
        UpdateTaskRequest request,
        CancellationToken ct = default)
    {
        var title = request.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return ServiceResult<StudyTaskDto>.Fail("Task title is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var task = await db.StudyTasks
            .Include(t => t.Subject)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, ct);

        if (task is null)
        {
            return ServiceResult<StudyTaskDto>.Fail("Task not found.");
        }

        if (request.SubjectId.HasValue)
        {
            var subjectExists = await db.Subjects.AnyAsync(
                s => s.Id == request.SubjectId.Value && s.UserId == userId, ct);
            if (!subjectExists)
            {
                return ServiceResult<StudyTaskDto>.Fail("Selected subject was not found.");
            }
        }

        task.Title = title;
        task.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        task.SubjectId = request.SubjectId;
        task.Priority = request.Priority;
        task.DueDateUtc = request.DueDateUtc?.ToUniversalTime();
        task.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        var updated = await db.StudyTasks
            .AsNoTracking()
            .Include(t => t.Subject)
            .FirstAsync(t => t.Id == task.Id, ct);

        return ServiceResult<StudyTaskDto>.Ok(MapToDto(updated));
    }

    public async Task<ServiceResult<StudyTaskDto>> ToggleCompletionAsync(string userId, int taskId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var task = await db.StudyTasks
            .Include(t => t.Subject)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, ct);

        if (task is null)
        {
            return ServiceResult<StudyTaskDto>.Fail("Task not found.");
        }

        task.IsCompleted = !task.IsCompleted;
        task.CompletedAtUtc = task.IsCompleted ? DateTime.UtcNow : null;
        task.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return ServiceResult<StudyTaskDto>.Ok(MapToDto(task));
    }

    public async Task<ServiceResult> DeleteTaskAsync(string userId, int taskId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var task = await db.StudyTasks.FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, ct);
        if (task is null)
        {
            return ServiceResult.Fail("Task not found.");
        }

        db.StudyTasks.Remove(task);
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    private static StudyTaskDto MapToDto(StudyTask task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Notes = task.Notes,
        SubjectId = task.SubjectId,
        SubjectName = task.Subject?.Name,
        Priority = task.Priority,
        DueDateUtc = task.DueDateUtc,
        IsCompleted = task.IsCompleted,
        CompletedAtUtc = task.CompletedAtUtc,
        CreatedAtUtc = task.CreatedAtUtc
    };
}
