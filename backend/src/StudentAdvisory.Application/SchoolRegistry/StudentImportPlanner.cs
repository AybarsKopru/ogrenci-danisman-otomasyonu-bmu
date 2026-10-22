using System.Globalization;
using System.Net.Mail;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.SchoolRegistry;

/// <summary>Aktarım boyunca değişmeyen başvuru verileri (bölüm kodları).</summary>
public sealed record ImportReferenceData(
    IReadOnlyDictionary<string, Guid> DepartmentIdsByCode,
    IReadOnlyDictionary<Guid, string> DepartmentNamesById);

/// <summary>Okuldan gelen kaydın sistemdeki karşılığı (doğrulanmış ve temizlenmiş).</summary>
public sealed record PlannedStudent(
    string Email,
    PersonalDetails Personal,
    SchoolDetails School,
    ContactDetails Contact,
    IReadOnlyList<GuardianDetails> Guardians,
    AcademicStatus Status);

public sealed record ImportPlan(ImportRowAction Action, IReadOnlyList<string> Messages, Guid? StudentId, PlannedStudent? Student);

/// <summary>
/// Okuldan gelen bir kaydı doğrular ve sistemdeki kayıtlarla karşılaştırıp ne yapılacağına karar verir.
/// Doğrulama, formlardaki kurallarla aynıdır (TC kontrol hanesi, isim, sınıf...). Önizlemede ve uygulama anında
/// (arada veri değişmiş olabilir) aynı mantık çalışır.
/// </summary>
public sealed class StudentImportPlanner(
    IAppDbContext db,
    IIdentityService identity,
    INationalIdIndex nationalIdIndex,
    IValidator<PersonalInfoInput> personalValidator,
    IValidator<SchoolInfoInput> schoolValidator,
    IValidator<GuardianInput> guardianValidator)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<ImportReferenceData> LoadReferenceDataAsync(CancellationToken cancellationToken)
    {
        var departments = await db.Departments.AsNoTracking().Select(d => new { d.Id, d.Code, d.Name }).ToListAsync(cancellationToken);
        return new ImportReferenceData(
            departments.ToDictionary(d => d.Code, d => d.Id, StringComparer.OrdinalIgnoreCase),
            departments.ToDictionary(d => d.Id, d => d.Name));
    }

    public async Task<ImportPlan> PlanAsync(RegistryStudent record, ImportReferenceData reference, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(reference);

        // 1) Veri doğrulama: hatalı satır uygulanmaz
        var errors = new List<string>();
        var departmentCode = record.DepartmentCode?.Trim() ?? string.Empty;
        var departmentKnown = reference.DepartmentIdsByCode.TryGetValue(departmentCode, out var departmentId);
        if (!departmentKnown)
        {
            errors.Add($"Bölüm kodu '{departmentCode}' sistemde tanımlı değil.");
        }

        var personalInput = new PersonalInfoInput(
            record.FirstName ?? string.Empty,
            record.LastName ?? string.Empty,
            record.NationalId?.Trim() ?? string.Empty,
            record.BirthDate,
            record.BirthPlace,
            record.Gender,
            record.Nationality ?? string.Empty);
        var schoolInput = new SchoolInfoInput(
            record.StudentNumber?.Trim() ?? string.Empty,
            departmentKnown ? departmentId : Guid.NewGuid(), // bilinmeyen bölüm için hata yukarıda eklendi
            record.ClassYear,
            record.EnrollmentDate);

        errors.AddRange((await personalValidator.ValidateAsync(personalInput, cancellationToken)).Errors.Select(e => e.ErrorMessage));
        errors.AddRange((await schoolValidator.ValidateAsync(schoolInput, cancellationToken)).Errors.Select(e => e.ErrorMessage));
        if (!Enum.IsDefined(record.AcademicStatus))
        {
            errors.Add("Akademik durum geçersiz.");
        }

        var email = record.Email?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            errors.Add("E-posta adresi yok; öğrenci hesabı açılamaz.");
        }
        else if (email.Length > ValidationRules.EmailMaxLength || !MailAddress.TryCreate(email, out _))
        {
            errors.Add($"E-posta adresi geçersiz: {email}");
        }

        if (errors.Count > 0)
        {
            return new ImportPlan(ImportRowAction.Invalid, errors, null, null);
        }

        // 2) İletişim bilgileri: hatalıysa satırı engellemez, aktarılmaz (öğrenci kendisi tamamlar)
        var warnings = new List<string>();
        string? phone = null;
        if (!string.IsNullOrWhiteSpace(record.Phone))
        {
            if (PhoneNumber.TryNormalize(record.Phone, out var normalized))
            {
                phone = normalized;
            }
            else
            {
                warnings.Add("Telefon numarası geçersiz olduğu için aktarılmadı; öğrenci kendisi girecek.");
            }
        }

        var guardians = await PlanGuardiansAsync(record.Guardians ?? [], warnings, cancellationToken);
        var personal = personalInput.ToDomain();
        var school = schoolInput.ToDomain();
        var planned = new PlannedStudent(email!, personal, school, new ContactDetails(phone, null, null, null, null), guardians, record.AcademicStatus);

        // 3) Sistemdeki kayıtlarla karşılaştırma (TC şifreli olduğu için arama özeti kullanılır)
        var nationalIdHash = nationalIdIndex.Compute(personal.NationalId);
        var byNumber = await FindAsync(s => s.StudentNumber == school.StudentNumber, cancellationToken);
        var byNationalId = byNumber is not null && byNumber.NationalIdHash == nationalIdHash
            ? byNumber
            : await FindAsync(s => s.NationalIdHash == nationalIdHash, cancellationToken);

        // Çöp kutusundaki kayıt okul aktarımıyla sessizce geri gelmez ve yerine yenisi açılamaz: Admin karar verir
        if (byNumber is { IsDeleted: true } || byNationalId is { IsDeleted: true })
        {
            return new ImportPlan(
                ImportRowAction.Conflict,
                ["Bu öğrencinin kaydı çöp kutusunda. Aktarmak için Admin'in kaydı çöp kutusundan geri alması gerekir."],
                (byNumber ?? byNationalId)!.Id,
                planned);
        }

        if (byNumber is null && byNationalId is null)
        {
            if (record.AcademicStatus is AcademicStatus.Graduated or AcademicStatus.Withdrawn)
            {
                return new ImportPlan(ImportRowAction.Ignored, ["Sistemde kaydı olmayan mezun/ayrılmış öğrenci; eklenmedi."], null, planned);
            }

            if (await identity.EmailExistsAsync(email!, cancellationToken))
            {
                return new ImportPlan(ImportRowAction.Conflict, [$"'{email}' e-posta adresi sistemde başka bir hesapta kullanılıyor."], null, planned);
            }

            return new ImportPlan(ImportRowAction.Create, warnings, null, planned);
        }

        if (byNumber is null || byNationalId is null || byNumber.Id != byNationalId.Id)
        {
            var reasons = new List<string>();
            if (byNumber is not null && byNumber.NationalIdHash != nationalIdHash)
            {
                reasons.Add("Bu öğrenci numarası sistemde farklı bir TC kimlik numarasıyla kayıtlı.");
            }

            if (byNationalId is not null && byNationalId.StudentNumber != school.StudentNumber)
            {
                reasons.Add($"Bu TC kimlik numarası sistemde başka bir öğrenci numarasıyla kayıtlı ({byNationalId.StudentNumber}).");
            }

            return new ImportPlan(ImportRowAction.Conflict, reasons, (byNumber ?? byNationalId)!.Id, planned);
        }

        if (byNumber.RegistrationStatus != RegistrationStatus.Approved)
        {
            return new ImportPlan(
                ImportRowAction.PendingRegistration,
                ["Öğrencinin onay bekleyen kendi kaydı var. Öğrenci detayındaki 'okul kaydıyla karşılaştır' ile kontrol edip onaylayın."],
                byNumber.Id,
                planned);
        }

        // 4) Var olan onaylı öğrenci: yalnızca kimlik ve okul bilgileri okuldan güncellenir (iletişim/veli öğrencinindir)
        var existing = await db.Students.AsNoTracking().SingleAsync(s => s.Id == byNumber.Id, cancellationToken);
        planned = planned with { Personal = personal with { BirthPlace = personal.BirthPlace ?? existing.BirthPlace } };
        var changes = DescribeChanges(existing, planned, reference);
        return changes.Count == 0
            ? new ImportPlan(ImportRowAction.Unchanged, [], existing.Id, planned)
            : new ImportPlan(ImportRowAction.Update, changes, existing.Id, planned);
    }

    private async Task<IReadOnlyList<GuardianDetails>> PlanGuardiansAsync(
        IReadOnlyList<RegistryGuardian> guardians, List<string> warnings, CancellationToken cancellationToken)
    {
        var result = new List<GuardianDetails>();
        foreach (var guardian in guardians)
        {
            var input = new GuardianInput(guardian.Relationship, guardian.FullName ?? string.Empty, guardian.Phone ?? string.Empty, guardian.Email, result.Count == 0);
            if (result.Count >= Student.MaxGuardians || !(await guardianValidator.ValidateAsync(input, cancellationToken)).IsValid)
            {
                warnings.Add($"Veli bilgisi '{guardian.FullName}' eksik/hatalı olduğu için aktarılmadı.");
                continue;
            }

            result.Add(new GuardianDetails(
                input.Relationship, Text.Clean(input.FullName), PhoneNumber.Normalize(input.Phone), Text.CleanOptional(input.Email), input.IsEmergencyContact));
        }

        return result;
    }

    private Task<StudentKey?> FindAsync(System.Linq.Expressions.Expression<Func<Student, bool>> predicate, CancellationToken cancellationToken) =>
        db.Students.IgnoreQueryFilters().AsNoTracking()
            .Where(predicate)
            .Select(s => new StudentKey(s.Id, s.StudentNumber, s.NationalIdHash, s.RegistrationStatus, s.DeletedAt != null))
            .FirstOrDefaultAsync(cancellationToken);

    private static List<string> DescribeChanges(Student existing, PlannedStudent planned, ImportReferenceData reference)
    {
        var changes = new List<string>();
        void Compare(string label, string? current, string? incoming)
        {
            if (!string.Equals(current, incoming, StringComparison.Ordinal))
            {
                changes.Add($"{label}: {current ?? "-"} → {incoming ?? "-"}");
            }
        }

        string Department(Guid id) => reference.DepartmentNamesById.TryGetValue(id, out var name) ? name : id.ToString();
        string Date(DateOnly date) => date.ToString("dd.MM.yyyy", Turkish);
        string Gender(Gender gender) => gender == Domain.Entities.Gender.Female ? "Kadın" : "Erkek";

        var personal = planned.Personal;
        var school = planned.School;
        Compare("Ad", existing.FirstName, personal.FirstName);
        Compare("Soyad", existing.LastName, personal.LastName);
        Compare("Doğum tarihi", Date(existing.BirthDate), Date(personal.BirthDate));
        Compare("Doğum yeri", existing.BirthPlace, personal.BirthPlace);
        Compare("Cinsiyet", Gender(existing.Gender), Gender(personal.Gender));
        Compare("Uyruk", existing.Nationality, personal.Nationality);
        Compare("Bölüm", Department(existing.DepartmentId), Department(school.DepartmentId));
        Compare("Sınıf", existing.ClassYear.ToString(Turkish), school.ClassYear.ToString(Turkish));
        Compare("Kayıt tarihi", Date(existing.EnrollmentDate), Date(school.EnrollmentDate));
        Compare("Akademik durum", existing.AcademicStatus.ToDisplayName(), planned.Status.ToDisplayName());
        return changes;
    }

    private sealed record StudentKey(Guid Id, string StudentNumber, string NationalIdHash, RegistrationStatus RegistrationStatus, bool IsDeleted);
}
