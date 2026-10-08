using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>
/// Danışmanın bir öğrenci hakkındaki notu. Not öğrenciye bağlıdır: öğrenci aktarılınca notları
/// yalnızca yeni (o anki) danışmanı okuyabilir. İçerik veritabanında şifreli saklanır.
/// </summary>
public sealed class AdvisorNote : Entity, IHasTimestamps
{
    private AdvisorNote()
    {
    }

    public AdvisorNote(Guid studentId, Guid authorAdvisorId, NoteType type, DateOnly? meetingDate, string content)
    {
        StudentId = studentId;
        AuthorAdvisorId = authorAdvisorId;
        Update(type, meetingDate, content);
    }

    public Guid StudentId { get; private set; }
    public Student? Student { get; private set; }

    /// <summary>Notu yazan danışman.</summary>
    public Guid AuthorAdvisorId { get; private set; }
    public Advisor? AuthorAdvisor { get; private set; }

    public NoteType Type { get; private set; }
    public DateOnly? MeetingDate { get; private set; }
    public string Content { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(NoteType type, DateOnly? meetingDate, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        Type = type;
        MeetingDate = meetingDate;
        Content = content.Trim();
    }
}
