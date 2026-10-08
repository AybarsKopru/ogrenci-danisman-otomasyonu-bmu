using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

/// <summary>
/// Öğrenci ↔ danışman ataması. Aktarma geçmişi bu kayıtlardan izlenir:
/// aktarmada mevcut kayıt <see cref="End"/> ile kapatılır ve yeni bir kayıt açılır.
/// Bir öğrencinin aynı anda yalnızca bir aktif (EndedAt boş) kaydı olabilir; veritabanı da bunu zorunlu kılar.
/// </summary>
public sealed class AdvisorAssignment : Entity
{
    private AdvisorAssignment()
    {
    }

    public AdvisorAssignment(Guid studentId, Guid advisorId, Guid assignedByUserId, DateTimeOffset startedAt, string? reason)
    {
        StudentId = studentId;
        AdvisorId = advisorId;
        AssignedByUserId = assignedByUserId;
        StartedAt = startedAt;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public Guid StudentId { get; private set; }
    public Student? Student { get; private set; }

    public Guid AdvisorId { get; private set; }
    public Advisor? Advisor { get; private set; }

    /// <summary>Atamayı yapan kullanıcı (Admin veya Okul Yetkilisi).</summary>
    public Guid AssignedByUserId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Atama/aktarma gerekçesi.</summary>
    public string? Reason { get; private set; }

    public bool IsActive => EndedAt is null;

    public void End(DateTimeOffset endedAt)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Atama zaten sonlandırılmış.");
        }

        if (endedAt < StartedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(endedAt), "Bitiş zamanı başlangıçtan önce olamaz.");
        }

        EndedAt = endedAt;
    }
}
