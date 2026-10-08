using System.Globalization;
using System.Runtime.CompilerServices;
using StudentAdvisory.Application.SchoolRegistry;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.SchoolRegistry;

/// <summary>
/// Okulun öğrenci bilgi sistemi yerine geçen deneme verisi. Her çağrıda aynı kayıtları üretir; önizlemenin tüm
/// durumlarını göstermek için bilerek hatalı ve çakışan kayıtlar da içerir. Demo verisindeki öğrencilerle
/// (2024001-2025004) eşleşen kayıtlar da vardır.
/// </summary>
public sealed class MockSchoolRegistryClient : ISchoolRegistryClient
{
    private static readonly string[] FirstNames =
    [
        "Ahmet", "Ayşe", "Mehmet", "Zeynep", "Mustafa", "Elif", "Emre", "Merve", "Burak", "Büşra",
        "Oğuz", "Gülşen", "İsmail", "Şeyma", "Çağrı", "Özge", "Hüseyin", "Ece", "Yiğit", "Irmak",
    ];

    private static readonly string[] LastNames =
    [
        "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir",
        "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek",
    ];

    private static readonly string[] DepartmentCodes = ["BLM", "EEM", "MAT"];

    private static readonly Lazy<IReadOnlyList<RegistryStudent>> Students = new(Generate);

    public string DisplayName => "Okul Öğrenci Bilgi Sistemi (deneme verisi)";

    public async IAsyncEnumerable<RegistryStudent> GetStudentsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var student in Students.Value)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return student;
        }

        await Task.CompletedTask;
    }

    public Task<RegistryStudent?> FindByStudentNumberAsync(string studentNumber, CancellationToken cancellationToken) =>
        Task.FromResult(Students.Value.FirstOrDefault(s => string.Equals(s.StudentNumber, studentNumber, StringComparison.OrdinalIgnoreCase)));

    private static List<RegistryStudent> Generate()
    {
        var list = new List<RegistryStudent>
        {
            // Demo verisindeki öğrenciler: biri aynı (değişiklik yok), biri sınıf atlamış (güncellenecek)
            Demo(1, "2024001", "Ali", "Çelik", Gender.Male, "BLM", classYear: 2),
            Demo(2, "2024002", "Elif", "Şahin", Gender.Female, "BLM", classYear: 3),

            // Onay bekleyen kendi kaydı olan öğrenci
            Demo(4, "2025004", "Deniz", "Arslan", Gender.Female, "MAT", classYear: 1, enrollmentYear: 2025),
        };

        // 20 yeni öğrenci
        for (var i = 0; i < 20; i++)
        {
            var firstName = FirstNames[i];
            var lastName = LastNames[(i * 7) % LastNames.Length];
            var number = (2025100 + i).ToString(CultureInfo.InvariantCulture);
            list.Add(new RegistryStudent(
                number,
                TurkishNationalId.Complete((300000000 + (i * 1237)).ToString(CultureInfo.InvariantCulture)),
                firstName,
                lastName,
                new DateOnly(2006, 1 + (i % 12), 1 + (i % 28)),
                i % 3 == 0 ? "İstanbul" : i % 3 == 1 ? "Ankara" : "İzmir",
                i % 2 == 0 ? Gender.Male : Gender.Female,
                "TR",
                $"{SearchText.Fold(firstName)}.{SearchText.Fold(lastName)}{i}@ogr.demo.local".Replace(" ", string.Empty, StringComparison.Ordinal),
                i % 5 == 4 ? "123" : $"+90555100{i:D4}", // her 5 öğrenciden birinin telefonu hatalı: uyarıyla atlanır
                DepartmentCodes[i % DepartmentCodes.Length],
                1 + (i % 4),
                new DateOnly(2025 - (i % 4), 9, 15),
                i == 19 ? AcademicStatus.Frozen : AcademicStatus.Active,
                i % 4 == 0
                    ? []
                    : [new RegistryGuardian(GuardianRelationship.Mother, $"{FirstNames[(i + 5) % FirstNames.Length]} {lastName}", $"+90532200{i:D4}", null)]));
        }

        // Bilerek hatalı ve çakışan kayıtlar
        list.Add(Record("2025200", "12345678901", "Hatalı", "Tckimlik", "BLM", "hatali.tc@ogr.demo.local"));
        list.Add(Record("2025201", TurkishNationalId.Complete("400000001"), "Bilinmeyen", "Bölüm", "HUK", "bilinmeyen.bolum@ogr.demo.local"));
        list.Add(Record("2025202", TurkishNationalId.Complete("400000002"), "Epostasız", "Öğrenci", "MAT", email: null));
        // Demo öğrencisi Can Öztürk'ün numarası, farklı bir TC ile: çakışma
        list.Add(Record("2024003", TurkishNationalId.Complete("400000003"), "Farklı", "Kişi", "BLM", "farkli.kisi@ogr.demo.local"));
        // Listede ikinci kez geçen numara: hatalı
        list.Add(Record("2025100", TurkishNationalId.Complete("400000004"), "Tekrar", "Eden", "BLM", "tekrar.eden@ogr.demo.local"));
        list.Add(Record("2019001", TurkishNationalId.Complete("400000005"), "Eski", "Mezun", "EEM", "eski.mezun@ogr.demo.local", AcademicStatus.Graduated));

        return list;
    }

    private static RegistryStudent Demo(int index, string number, string firstName, string lastName, Gender gender, string department, int classYear, int enrollmentYear = 2024) =>
        new(
            number,
            TurkishNationalId.Complete($"10000000{index}"),
            firstName,
            lastName,
            new DateOnly(2005, 3, index),
            "Ankara",
            gender,
            "TR",
            $"ogrenci{index}@demo.local",
            $"+90555000000{index}",
            department,
            classYear,
            new DateOnly(enrollmentYear, 9, 16),
            AcademicStatus.Active,
            []);

    private static RegistryStudent Record(
        string number, string nationalId, string firstName, string lastName, string department, string? email, AcademicStatus status = AcademicStatus.Active) =>
        new(number, nationalId, firstName, lastName, new DateOnly(2005, 6, 1), null, Gender.Female, "TR", email, null, department, 2, new DateOnly(2024, 9, 15), status, []);
}
