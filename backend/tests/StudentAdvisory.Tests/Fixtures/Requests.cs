using StudentAdvisory.Application.Registration;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Tests.Fixtures;

/// <summary>Geçerli istek gövdeleri; testler yalnızca denedikleri alanı değiştirir.</summary>
public static class Requests
{
    public static PersonalInfoInput Personal(string? nationalId = null, string firstName = "Ayşe", string lastName = "Yıldız") =>
        new(firstName, lastName, nationalId ?? TestData.NewNationalId(), new DateOnly(2005, 1, 15), "İzmir", Gender.Female, "TR");

    public static SchoolInfoInput School(Guid departmentId, string? studentNumber = null) =>
        new(studentNumber ?? TestData.NewStudentNumber(), departmentId, 1, new DateOnly(2025, 9, 15));

    public static ContactInfoInput Contact(string phone = "0532 123 45 67") =>
        new(
            phone,
            new AddressInput("İzmir", "Bornova", "Test Mahallesi 1. Sokak No: 5", "35040"),
            [new GuardianInput(GuardianRelationship.Father, "Mehmet Yıldız", "0533 765 43 21", "mehmet@test.local", true)]);

    public static RegisterStudentRequest Registration(
        Guid departmentId,
        string? email = null,
        PersonalInfoInput? personal = null,
        ContactInfoInput? contact = null,
        bool kvkkConsent = true,
        string kvkkVersion = ApiFactory.KvkkVersion) =>
        new(
            email ?? $"kayit-{Guid.NewGuid():N}@test.local",
            ApiFactory.DefaultPassword,
            personal ?? Personal(),
            School(departmentId),
            contact ?? Contact(),
            kvkkConsent,
            kvkkVersion);
}
