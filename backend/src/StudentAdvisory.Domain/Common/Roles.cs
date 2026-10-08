namespace StudentAdvisory.Domain.Common;

/// <summary>Sistemdeki roller. Veritabanında bu adlarla saklanır, arayüzde Türkçe karşılıkları gösterilir.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string SchoolOfficial = "SchoolOfficial";
    public const string Advisor = "Advisor";
    public const string Student = "Student";

    public static IReadOnlyList<string> All { get; } = [Admin, SchoolOfficial, Advisor, Student];
}
