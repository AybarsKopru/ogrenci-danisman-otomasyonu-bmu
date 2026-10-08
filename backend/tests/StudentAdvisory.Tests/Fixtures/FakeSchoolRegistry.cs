using System.Runtime.CompilerServices;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>Testlerin içeriğini belirlediği sahte okul öğrenci bilgi sistemi.</summary>
public sealed class FakeSchoolRegistry : ISchoolRegistryClient
{
    private IReadOnlyList<RegistryStudent> _students = [];

    /// <summary>true ise okul sistemine ulaşılamıyormuş gibi davranır.</summary>
    public bool Unavailable { get; set; }

    public string DisplayName => "Test okul sistemi";

    public void SetStudents(params RegistryStudent[] students)
    {
        _students = students;
        Unavailable = false;
    }

    public async IAsyncEnumerable<RegistryStudent> GetStudentsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new SchoolRegistryException("Okul sistemine bağlanılamadı (test).");
        }

        foreach (var student in _students)
        {
            yield return student;
        }

        await Task.CompletedTask;
    }

    public Task<RegistryStudent?> FindByStudentNumberAsync(string studentNumber, CancellationToken cancellationToken) =>
        Unavailable
            ? throw new SchoolRegistryException("Okul sistemine bağlanılamadı (test).")
            : Task.FromResult(_students.FirstOrDefault(s => s.StudentNumber == studentNumber));

    /// <summary>Geçerli bir okul kaydı; testler yalnızca denedikleri alanı değiştirir.</summary>
    public static RegistryStudent Record(
        string departmentCode,
        string? studentNumber = null,
        string? nationalId = null,
        string firstName = "Okul",
        string lastName = "Öğrencisi",
        int classYear = 1,
        AcademicStatus status = AcademicStatus.Active,
        string? email = null) =>
        new(
            studentNumber ?? TestData.NewStudentNumber(),
            nationalId ?? TestData.NewNationalId(),
            firstName,
            lastName,
            new DateOnly(2005, 5, 20),
            "Ankara",
            Gender.Female,
            "TR",
            email ?? $"okul-{Guid.NewGuid():N}@test.local",
            "0532 111 22 33",
            departmentCode,
            classYear,
            new DateOnly(2024, 9, 16),
            status,
            [new RegistryGuardian(GuardianRelationship.Mother, "Okul Velisi", "05321112233", null)]);

    /// <summary>Sistemdeki bir öğrencinin okuldaki birebir karşılığı.</summary>
    public static RegistryStudent RecordOf(Student student, string departmentCode) =>
        new(
            student.StudentNumber,
            student.NationalId,
            student.FirstName,
            student.LastName,
            student.BirthDate,
            student.BirthPlace,
            student.Gender,
            student.Nationality,
            student.Email,
            student.Phone,
            departmentCode,
            student.ClassYear,
            student.EnrollmentDate,
            student.AcademicStatus,
            []);
}
