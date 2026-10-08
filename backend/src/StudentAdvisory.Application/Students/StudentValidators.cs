using FluentValidation;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Students;

public sealed class PersonalInfoInputValidator : AbstractValidator<PersonalInfoInput>
{
    public const int MinAge = 15;
    public const int MaxAge = 100;

    public PersonalInfoInputValidator(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        RuleFor(x => x.FirstName).PersonName().WithName("Ad");
        RuleFor(x => x.LastName).PersonName().WithName("Soyad");
        RuleFor(x => x.NationalId).NationalId().WithName("TC kimlik no");
        RuleFor(x => x.BirthDate)
            .Must(date =>
            {
                var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
                return date <= today.AddYears(-MinAge) && date >= today.AddYears(-MaxAge);
            })
            .WithMessage($"Doğum tarihi geçersiz (yaş {MinAge}-{MaxAge} arasında olmalı).")
            .WithName("Doğum tarihi");
        RuleFor(x => x.BirthPlace).MaximumLength(100).WithName("Doğum yeri");
        RuleFor(x => x.Gender).IsInEnum().WithName("Cinsiyet");
        RuleFor(x => x.Nationality)
            .NotEmpty()
            .Matches("^[A-Za-z]{2}$")
            .WithMessage("'{PropertyName}' iki harfli ülke kodu olmalı (ör. TR).")
            .WithName("Uyruk");
    }
}

public sealed class SchoolInfoInputValidator : AbstractValidator<SchoolInfoInput>
{
    public SchoolInfoInputValidator(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        RuleFor(x => x.StudentNumber)
            .NotEmpty()
            .Matches("^[0-9A-Za-z]{4,20}$")
            .WithMessage("'{PropertyName}' 4-20 karakter, yalnızca harf ve rakam olmalı.")
            .WithName("Öğrenci no");
        RuleFor(x => x.DepartmentId).NotEmpty().WithName("Bölüm");
        RuleFor(x => x.ClassYear).InclusiveBetween(0, Student.MaxClassYear).WithName("Sınıf");
        RuleFor(x => x.EnrollmentDate)
            .Must(date =>
            {
                var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
                return date >= new DateOnly(1950, 1, 1) && date <= today.AddYears(1);
            })
            .WithMessage("Kayıt tarihi geçersiz.")
            .WithName("Kayıt tarihi");
    }
}

public sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(x => x.City).MaximumLength(100).WithName("İl");
        RuleFor(x => x.District).MaximumLength(100).WithName("İlçe");
        RuleFor(x => x.AddressLine).MaximumLength(500).WithName("Açık adres");
        RuleFor(x => x.PostalCode)
            .Matches(@"^\d{5}$")
            .When(x => !string.IsNullOrWhiteSpace(x.PostalCode))
            .WithMessage("'{PropertyName}' 5 haneli olmalı.")
            .WithName("Posta kodu");
    }
}

public sealed class GuardianInputValidator : AbstractValidator<GuardianInput>
{
    public GuardianInputValidator()
    {
        RuleFor(x => x.Relationship).IsInEnum().WithName("Yakınlık");
        RuleFor(x => x.FullName).PersonName(200).WithName("Veli adı soyadı");
        RuleFor(x => x.Phone).Phone().WithName("Veli telefonu");
        RuleFor(x => x.Email).OptionalEmail().WithName("Veli e-postası");
    }
}

public sealed class ContactInfoInputValidator : AbstractValidator<ContactInfoInput>
{
    public ContactInfoInputValidator(IValidator<AddressInput> address, IValidator<GuardianInput> guardian)
    {
        RuleFor(x => x.Phone).Phone().WithName("Telefon");
        RuleFor(x => x.Address).NotNull().SetValidator(address).WithName("Adres");
        RuleFor(x => x.Guardians)
            .NotNull()
            .Must(list => list is { Count: >= Student.MinGuardians and <= Student.MaxGuardians })
            .WithMessage($"En az {Student.MinGuardians}, en fazla {Student.MaxGuardians} veli / yakın bilgisi girilmeli.")
            .WithName("Veliler");
        RuleForEach(x => x.Guardians).SetValidator(guardian);
    }
}

public sealed class CreateStudentRequestValidator : AbstractValidator<CreateStudentRequest>
{
    public CreateStudentRequestValidator(
        IValidator<PersonalInfoInput> personal, IValidator<SchoolInfoInput> school, IValidator<ContactInfoInput> contact)
    {
        RuleFor(x => x.Email).Email().WithName("E-posta");
        RuleFor(x => x.Personal).NotNull().SetValidator(personal).WithName("Kimlik bilgileri");
        RuleFor(x => x.School).NotNull().SetValidator(school).WithName("Okul bilgileri");
        RuleFor(x => x.Contact).NotNull().SetValidator(contact).WithName("İletişim bilgileri");
    }
}

public sealed class UpdateStudentRequestValidator : AbstractValidator<UpdateStudentRequest>
{
    public UpdateStudentRequestValidator(
        IValidator<PersonalInfoInput> personal, IValidator<SchoolInfoInput> school, IValidator<ContactInfoInput> contact)
    {
        RuleFor(x => x.Personal).NotNull().SetValidator(personal).WithName("Kimlik bilgileri");
        RuleFor(x => x.School).NotNull().SetValidator(school).WithName("Okul bilgileri");
        RuleFor(x => x.Contact).NotNull().SetValidator(contact).WithName("İletişim bilgileri");
    }
}

public sealed class UpdateMyContactRequestValidator : AbstractValidator<UpdateMyContactRequest>
{
    public UpdateMyContactRequestValidator(IValidator<ContactInfoInput> contact) =>
        RuleFor(x => x.Contact).NotNull().SetValidator(contact).WithName("İletişim bilgileri");
}

public sealed class UpdateMyRegistrationRequestValidator : AbstractValidator<UpdateMyRegistrationRequest>
{
    public UpdateMyRegistrationRequestValidator(IValidator<PersonalInfoInput> personal, IValidator<SchoolInfoInput> school)
    {
        RuleFor(x => x.Personal).NotNull().SetValidator(personal).WithName("Kimlik bilgileri");
        RuleFor(x => x.School).NotNull().SetValidator(school).WithName("Okul bilgileri");
    }
}

public sealed class RejectStudentRequestValidator : AbstractValidator<RejectStudentRequest>
{
    public RejectStudentRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().Length(10, 500).WithName("Ret gerekçesi");
}

public sealed class ChangeAcademicStatusRequestValidator : AbstractValidator<ChangeAcademicStatusRequest>
{
    public ChangeAcademicStatusRequestValidator() => RuleFor(x => x.Status).IsInEnum().WithName("Akademik durum");
}

public sealed class AssignAdvisorRequestValidator : AbstractValidator<AssignAdvisorRequest>
{
    public AssignAdvisorRequestValidator()
    {
        RuleFor(x => x.AdvisorId).NotEmpty().WithName("Danışman");
        RuleFor(x => x.Reason).MaximumLength(500).WithName("Gerekçe");
    }
}

public sealed class StudentListQueryValidator : AbstractValidator<StudentListQuery>
{
    public static readonly IReadOnlySet<string> SortOptions = new HashSet<string>(StringComparer.Ordinal)
    {
        "name", "-name", "studentNumber", "-studentNumber", "submittedAt", "-submittedAt", "classYear", "-classYear",
    };

    public StudentListQueryValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
        RuleFor(x => x.ClassYear).InclusiveBetween(0, Student.MaxClassYear).WithName("Sınıf");
        RuleFor(x => x.AcademicStatus).IsInEnum().WithName("Akademik durum");
        RuleFor(x => x.RegistrationStatus).IsInEnum().WithName("Kayıt durumu");
        RuleFor(x => x.Sort)
            .Must(sort => sort is null || SortOptions.Contains(sort))
            .WithMessage($"Geçersiz sıralama. Kullanılabilir: {string.Join(", ", SortOptions)}")
            .WithName("Sıralama");
    }
}
