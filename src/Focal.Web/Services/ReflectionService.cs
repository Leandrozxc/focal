using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface IReflectionService
{
    Task<ServiceResult<ReflectionDto>> SubmitReflectionAsync(string userId, int sessionId, ReflectionRequest request, CancellationToken ct = default);
}

public sealed class ReflectionService : IReflectionService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public ReflectionService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<ServiceResult<ReflectionDto>> SubmitReflectionAsync(
        string userId,
        int sessionId,
        ReflectionRequest request,
        CancellationToken ct = default)
    {
        if (request.FocusRating is < 1 or > 5 || request.DifficultyRating is < 1 or > 5)
        {
            return ServiceResult<ReflectionDto>.Fail("Ratings must be between 1 and 5.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var session = await db.FocusSessions
            .Include(s => s.Reflection)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return ServiceResult<ReflectionDto>.Fail("Focus session not found.");
        }

        var reflection = session.Reflection ?? new SessionReflection
        {
            FocusSessionId = sessionId,
            UserId = userId,
            CreatedAtUtc = DateTime.UtcNow
        };

        reflection.FocusRating = request.FocusRating;
        reflection.DifficultyRating = request.DifficultyRating;
        reflection.InterruptionLevel = request.InterruptionLevel;
        reflection.DurationPreference = request.DurationPreference;
        reflection.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        reflection.KeyTakeaways = string.IsNullOrWhiteSpace(request.KeyTakeaways) ? null : request.KeyTakeaways.Trim();
        reflection.DifficultConcepts = string.IsNullOrWhiteSpace(request.DifficultConcepts) ? null : request.DifficultConcepts.Trim();
        reflection.TopicsToRevisit = string.IsNullOrWhiteSpace(request.TopicsToRevisit) ? null : request.TopicsToRevisit.Trim();

        if (session.Reflection is null)
        {
            db.SessionReflections.Add(reflection);
        }

        await db.SaveChangesAsync(ct);

        return ServiceResult<ReflectionDto>.Ok(new ReflectionDto
        {
            Id = reflection.Id,
            FocusRating = reflection.FocusRating,
            DifficultyRating = reflection.DifficultyRating,
            InterruptionLevel = reflection.InterruptionLevel,
            DurationPreference = reflection.DurationPreference,
            Notes = reflection.Notes,
            KeyTakeaways = reflection.KeyTakeaways,
            DifficultConcepts = reflection.DifficultConcepts,
            TopicsToRevisit = reflection.TopicsToRevisit,
            CreatedAtUtc = reflection.CreatedAtUtc
        });
    }
}
