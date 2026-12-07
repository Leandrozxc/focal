using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace Focal.Web.Services;

public interface ISubjectService
{
    Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<SubjectDto>> CreateSubjectAsync(string userId, CreateSubjectRequest request, CancellationToken ct = default);
    Task<ServiceResult> DeleteSubjectAsync(string userId, int subjectId, CancellationToken ct = default);
}

public sealed class SubjectService : ISubjectService
{
    private readonly IDbContextFactory<FocalDbContext> _dbFactory;

    public SubjectService(IDbContextFactory<FocalDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.Subjects
            .AsNoTracking()
            .Where(s => s.UserId == userId && !s.IsArchived)
            .OrderBy(s => s.Name)
            .Select(s => new SubjectDto
            {
                Id = s.Id,
                Name = s.Name,
                ColorToken = s.ColorToken
            })
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<SubjectDto>> CreateSubjectAsync(
        string userId,
        CreateSubjectRequest request,
        CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<SubjectDto>.Fail("Subject name is required.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var exists = await db.Subjects.AnyAsync(
            s => s.UserId == userId && !s.IsArchived && s.Name.ToLower() == name.ToLower(), ct);
        if (exists)
        {
            return ServiceResult<SubjectDto>.Fail("A subject with that name already exists.");
        }

        var subject = new Subject
        {
            UserId = userId,
            Name = name,
            ColorToken = string.IsNullOrWhiteSpace(request.ColorToken) ? "lavender" : request.ColorToken.Trim()
        };

        db.Subjects.Add(subject);
        await db.SaveChangesAsync(ct);

        return ServiceResult<SubjectDto>.Ok(new SubjectDto
        {
            Id = subject.Id,
            Name = subject.Name,
            ColorToken = subject.ColorToken
        });
    }

    public async Task<ServiceResult> DeleteSubjectAsync(string userId, int subjectId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == subjectId && s.UserId == userId, ct);
        if (subject is null)
        {
            return ServiceResult.Fail("Subject not found.");
        }

        db.Subjects.Remove(subject);
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }
}
