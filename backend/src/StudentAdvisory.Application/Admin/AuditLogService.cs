using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Exports;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Admin;

/// <summary>Log kayıtlarını okuma ve Excel'e aktarma (yalnızca Admin). Kayıtlar değiştirilemez ve silinemez.</summary>
public sealed class AuditLogService(
    IAppDbContext db,
    IIdentityService identity,
    ICurrentUser currentUser,
    IAuditLogExportRenderer renderer,
    IOptions<ExportOptions> options,
    IAuditLog auditLog,
    TimeProvider timeProvider)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kaydın adı ilgili öğrenciden alınan tablolar (veli, atama, not).</summary>
    private static readonly HashSet<string> StudentTables = new(StringComparer.Ordinal)
    {
        "Students", "StudentGuardians", "AdvisorAssignments", "AdvisorNotes",
    };

    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = await Filter(query).OrderByDescending(l => l.Id).ToPagedResultAsync(query, cancellationToken);
        return page.Map(await MapAsync(page.Items, cancellationToken));
    }

    public async Task<Result<AuditLogDto>> GetAsync(long id, CancellationToken cancellationToken)
    {
        var log = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (log is null)
        {
            return AdminErrors.AuditLogNotFound;
        }

        return (await MapAsync([log], cancellationToken))(log);
    }

    /// <summary>Filtrelenmiş log kayıtlarını Excel olarak indirir. Dışa aktarmanın kendisi de log'a yazılır.</summary>
    public async Task<Result<ExportFile>> ExportAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var logs = Filter(query);
        var maxRows = options.Value.MaxAuditLogRows;
        var count = await logs.CountAsync(cancellationToken);
        if (count > maxRows)
        {
            return AdminErrors.TooManyAuditLogs(count, maxRows);
        }

        var items = await logs.OrderByDescending(l => l.Id).ToListAsync(cancellationToken);
        var map = await MapAsync(items, cancellationToken);
        var generatedAt = timeProvider.GetUtcNow();
        var generatedBy = (await identity.FindAsync(currentUser.RequiredUserId, cancellationToken))?.FullName ?? "Bilinmeyen kullanıcı";
        var filters = await DescribeFilterAsync(query, cancellationToken);
        var content = renderer.RenderExcel(new AuditLogExportDocument(generatedBy, generatedAt, filters, [.. items.Select(map)]));

        await auditLog.WriteAsync(
            new AuditEvent(
                AuditCategory.DataAccess,
                AuditActions.AuditLogsExported,
                "AuditLogs",
                "export",
                Details: new { format = ExportFormat.Xlsx.ToString(), rowCount = items.Count, filters }),
            cancellationToken);

        var date = TurkeyTime.ToLocal(generatedAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new ExportFile($"log-kayitlari-{date}.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", content);
    }

    private IQueryable<AuditLog> Filter(AuditLogQuery query)
    {
        var logs = db.AuditLogs.AsNoTracking();
        if (query.From is { } from)
        {
            logs = logs.Where(l => l.Timestamp >= from);
        }

        if (query.To is { } to)
        {
            logs = logs.Where(l => l.Timestamp <= to);
        }

        if (query.Category is { } category)
        {
            logs = logs.Where(l => l.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(l => l.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.TableName))
        {
            logs = logs.Where(l => l.TableName == query.TableName);
        }

        if (!string.IsNullOrWhiteSpace(query.RecordId))
        {
            logs = logs.Where(l => l.RecordId == query.RecordId);
        }

        if (query.UserId is { } userId)
        {
            logs = logs.Where(l => l.UserId == userId);
        }

        if (query.SubjectStudentId is { } studentId)
        {
            logs = logs.Where(l => l.SubjectStudentId == studentId);
        }

        return logs;
    }

    /// <summary>
    /// Kayıtları ekranda gösterilecek hâle getirir. Kayıtlarda geçen kişi, öğrenci, danışman, bölüm ve fakülte adları
    /// tek seferde (tablo başına bir sorguyla) bulunur.
    /// </summary>
    private async Task<Func<AuditLog, AuditLogDto>> MapAsync(IReadOnlyList<AuditLog> logs, CancellationToken cancellationToken)
    {
        var parsed = logs.ToDictionary(l => l.Id, l => (Old: Parse(l.OldValues), New: Parse(l.NewValues)));
        var ids = new HashSet<Guid>();
        foreach (var log in logs)
        {
            AddIds(ids, log.RecordId.Split(':'));
            if (log.SubjectStudentId is { } subject)
            {
                ids.Add(subject);
            }

            if (log.UserId is { } actor)
            {
                ids.Add(actor);
            }

            var (oldValues, newValues) = parsed[log.Id];
            foreach (var (field, value) in oldValues.Concat(newValues))
            {
                if ((AuditLabels.ReferenceFields.Contains(field) || field == "userId") && value.ValueKind == JsonValueKind.String)
                {
                    AddIds(ids, [value.GetString()!]);
                }
            }
        }

        var names = await FindNamesAsync(ids, cancellationToken);
        string? FindName(string field, Guid id) => names.Find(field, id);

        return log =>
        {
            var (oldValues, newValues) = parsed[log.Id];
            var user = log.UserId is { } userId ? names.Users.GetValueOrDefault(userId) : null;
            return new AuditLogDto(
                log.Id,
                log.Timestamp,
                log.Category,
                log.Action,
                log.TableName,
                log.RecordId,
                log.UserId,
                user?.FullName,
                user?.Email,
                log.SubjectStudentId,
                log.IpAddress,
                log.TraceId,
                ToJson(log.OldValues),
                ToJson(log.NewValues),
                RecordLabel(log, names, oldValues, newValues),
                AuditLabels.Describe(oldValues, newValues, FindName));
        };
    }

    private async Task<AuditNames> FindNamesAsync(HashSet<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            var none = new Dictionary<Guid, string>();
            return new AuditNames(none, none, none, none, new Dictionary<Guid, UserAccountSummary>());
        }

        var list = ids.ToList();

        // Çöp kutusundaki öğrencilerin logları da adıyla görünmeli
        var students = await db.Students.IgnoreQueryFilters().AsNoTracking()
            .Where(s => list.Contains(s.Id))
            .Select(s => new { s.Id, s.FirstName, s.LastName, s.StudentNumber })
            .ToDictionaryAsync(s => s.Id, s => $"{s.FirstName} {s.LastName} ({s.StudentNumber})", cancellationToken);
        var advisors = await db.Advisors.AsNoTracking()
            .Where(a => list.Contains(a.Id))
            .Select(a => new { a.Id, a.Title, a.FirstName, a.LastName })
            .ToListAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(d => list.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Name, cancellationToken);
        var faculties = await db.Faculties.AsNoTracking()
            .Where(f => list.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);
        var users = await identity.FindManyAsync(list, cancellationToken);

        return new AuditNames(
            students,
            advisors.ToDictionary(a => a.Id, a => $"{a.Title.ToDisplayName()} {a.FirstName} {a.LastName}"),
            departments,
            faculties,
            users);
    }

    /// <summary>Log'un hangi kayıtla ilgili olduğu (ör. "Ayşe Yılmaz (233301006)"); bulunamazsa log'daki değerlerden çıkarılır.</summary>
    private static string? RecordLabel(
        AuditLog log, AuditNames names, IReadOnlyDictionary<string, JsonElement> oldValues, IReadOnlyDictionary<string, JsonElement> newValues)
    {
        var recordId = Guid.TryParse(log.RecordId.Split(':')[0], out var parsedId) ? parsedId : (Guid?)null;
        var label = log.TableName switch
        {
            _ when StudentTables.Contains(log.TableName) && (log.SubjectStudentId ?? recordId) is { } studentId =>
                names.Students.GetValueOrDefault(studentId),
            "Advisors" when recordId is { } id => names.Advisors.GetValueOrDefault(id),
            "Departments" when recordId is { } id => names.Departments.GetValueOrDefault(id),
            "Faculties" when recordId is { } id => names.Faculties.GetValueOrDefault(id),
            "Users" or "UserRoles" or "Auth" when recordId is { } id => names.Users.GetValueOrDefault(id)?.FullName,
            "StudentImports" => "Okul aktarımı",
            _ => null,
        };

        return label ?? FromValues(oldValues) ?? FromValues(newValues);

        // Kalıcı olarak silinmiş kayıtlarda (ör. doğrulanmamış öz kayıt) ad, log'daki eski değerlerdedir
        static string? FromValues(IReadOnlyDictionary<string, JsonElement> values)
        {
            string? Text(string field) =>
                values.TryGetValue(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

            if (Text("FirstName") is { } first && Text("LastName") is { } last)
            {
                return Text("StudentNumber") is { } number ? $"{first} {last} ({number})" : $"{first} {last}";
            }

            return Text("FullName") ?? Text("Name") ?? Text("email");
        }
    }

    private async Task<IReadOnlyList<string>> DescribeFilterAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var summary = new List<string>();
        string Date(DateTimeOffset value) => TurkeyTime.ToLocal(value).ToString("dd.MM.yyyy HH:mm", Turkish);
        if (query.From is not null || query.To is not null)
        {
            summary.Add($"Tarih: {(query.From is { } from ? Date(from) : "…")} – {(query.To is { } to ? Date(to) : "…")}");
        }

        if (query.Category is { } category)
        {
            summary.Add($"Kategori: {AuditLabels.Category(category)}");
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            summary.Add($"İşlem: {AuditLabels.Action(query.Action)}");
        }

        if (!string.IsNullOrWhiteSpace(query.TableName))
        {
            summary.Add($"Tablo: {AuditLabels.Table(query.TableName)}");
        }

        if (!string.IsNullOrWhiteSpace(query.RecordId))
        {
            summary.Add($"Kayıt: {query.RecordId}");
        }

        if (query.UserId is { } userId)
        {
            summary.Add($"Kullanıcı: {(await identity.FindAsync(userId, cancellationToken))?.FullName ?? userId.ToString()}");
        }

        if (query.SubjectStudentId is { } studentId)
        {
            var student = await db.Students.IgnoreQueryFilters().AsNoTracking()
                .Where(s => s.Id == studentId)
                .Select(s => s.FirstName + " " + s.LastName)
                .FirstOrDefaultAsync(cancellationToken);
            summary.Add($"İlgili öğrenci: {student ?? studentId.ToString()}");
        }

        return summary;
    }

    private static void AddIds(HashSet<Guid> ids, IEnumerable<string> values)
    {
        foreach (var value in values)
        {
            if (Guid.TryParse(value, out var id))
            {
                ids.Add(id);
            }
        }
    }

    private static Dictionary<string, JsonElement> Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Object
            ? document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["value"] = document.RootElement.Clone() };
    }

    private static JsonElement? ToJson(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed record AuditNames(
        IReadOnlyDictionary<Guid, string> Students,
        IReadOnlyDictionary<Guid, string> Advisors,
        IReadOnlyDictionary<Guid, string> Departments,
        IReadOnlyDictionary<Guid, string> Faculties,
        IReadOnlyDictionary<Guid, UserAccountSummary> Users)
    {
        public string? Find(string field, Guid id) => field switch
        {
            "StudentId" => Students.GetValueOrDefault(id),
            "AdvisorId" or "AuthorAdvisorId" => Advisors.GetValueOrDefault(id),
            "DepartmentId" => Departments.GetValueOrDefault(id),
            "FacultyId" => Faculties.GetValueOrDefault(id),
            _ => Users.GetValueOrDefault(id)?.FullName,
        };
    }
}
