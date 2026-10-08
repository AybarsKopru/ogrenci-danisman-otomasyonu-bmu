using System.Net;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Notes;
using StudentAdvisory.Application.Students;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Tests.Fixtures;

namespace StudentAdvisory.Tests.Notes;

[Collection(ApiTestGroup.Name)]
public class NoteTests(ApiFactory factory)
{
    private static readonly DateOnly MeetingDay = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));

    [Fact]
    public async Task CurrentAdvisor_CreatesListsUpdatesAndDeletesNotes()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(advisorUser);
        var url = $"/api/v1/students/{student.Id}/notes";

        using var created = await client.PostJsonAsync(url, new CreateNoteRequest(NoteType.Meeting, MeetingDay, "Ders seçimi", "Bahar dönemi için 5 ders seçildi."));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var note = await created.ReadAsync<NoteDto>();
        Assert.True(note.CanEdit);
        Assert.Equal(advisor.Id, note.Author.AdvisorId);

        using var general = await client.PostJsonAsync(url, new CreateNoteRequest(NoteType.General, null, "Genel", "Burs başvurusu yapacak."));
        Assert.Equal(HttpStatusCode.Created, general.StatusCode);

        using var updated = await client.PutJsonAsync(
            $"{url}/{note.Id}", new UpdateNoteRequest(NoteType.OnlineMeeting, MeetingDay, "Ders seçimi (güncel)", "6 ders seçildi.", note.Version));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var afterUpdate = await updated.ReadAsync<NoteDto>();
        Assert.Equal("6 ders seçildi.", afterUpdate.Content);

        // Eski sürümle güncelleme reddedilir (başkasının değişikliği ezilmez)
        using var stale = await client.PutJsonAsync(
            $"{url}/{note.Id}", new UpdateNoteRequest(NoteType.Meeting, MeetingDay, "x", "y", note.Version));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        using var deleted = await client.DeleteAsync(new Uri($"{url}/{note.Id}?version={afterUpdate.Version}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var list = await client.GetAsync(new Uri(url, UriKind.Relative));
        var page = await list.ReadAsync<PagedResult<NoteDto>>();
        Assert.Equal(["Genel"], page.Items.Select(n => n.Subject));

        // Silinen not veritabanında "silindi" olarak durur (iz kalır)
        var stored = await factory.WithDbContextAsync(db => db.AdvisorNotes.AsNoTracking().SingleAsync(n => n.Id == note.Id));
        Assert.True(stored.IsDeleted);
        Assert.NotNull(stored.DeletedAt);
    }

    [Fact]
    public async Task AfterTransfer_NewAdvisorReadsOldNotesButCannotEdit_OldAdvisorLosesAccess()
    {
        var (oldAdvisorUser, oldAdvisor) = await factory.Data.CreateAdvisorAsync();
        var (newAdvisorUser, newAdvisor) = await factory.Data.CreateAdvisorAsync(oldAdvisor.DepartmentId);
        var (_, student) = await factory.Data.CreateStudentAsync(oldAdvisor.DepartmentId, advisorId: oldAdvisor.Id);
        using var oldClient = await factory.CreateClientForAsync(oldAdvisorUser);
        using var newClient = await factory.CreateClientForAsync(newAdvisorUser);
        using var officialClient = await factory.CreateClientForAsync(await factory.CreateUserAsync(Roles.SchoolOfficial));
        var url = $"/api/v1/students/{student.Id}/notes";

        using var created = await oldClient.PostJsonAsync(url, new CreateNoteRequest(NoteType.PhoneCall, MeetingDay, "Devamsızlık", "Veliyle görüşüldü."));
        var oldNote = await created.ReadAsync<NoteDto>();

        using var transfer = await officialClient.PutJsonAsync($"/api/v1/students/{student.Id}/advisor", new AssignAdvisorRequest(newAdvisor.Id, "Bölüm değişikliği"));
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);

        // Eski danışman artık hiçbir nota erişemez
        using var oldList = await oldClient.GetAsync(new Uri(url, UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, oldList.StatusCode);
        Assert.Equal("note.access_denied", await oldList.ReadErrorCodeAsync());
        using var oldCreate = await oldClient.PostJsonAsync(url, new CreateNoteRequest(NoteType.General, null, "x", "y"));
        Assert.Equal(HttpStatusCode.Forbidden, oldCreate.StatusCode);

        // Yeni danışman eski notu okur ama düzenleyemez; kendi notunu ekleyebilir
        using var newList = await newClient.GetAsync(new Uri(url, UriKind.Relative));
        var inherited = Assert.Single((await newList.ReadAsync<PagedResult<NoteDto>>()).Items);
        Assert.Equal("Veliyle görüşüldü.", inherited.Content);
        Assert.False(inherited.CanEdit);
        Assert.Equal(oldAdvisor.Id, inherited.Author.AdvisorId);

        using var edit = await newClient.PutJsonAsync($"{url}/{oldNote.Id}", new UpdateNoteRequest(NoteType.General, null, "x", "y", oldNote.Version));
        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        Assert.Equal("note.not_author", await edit.ReadErrorCodeAsync());

        using var own = await newClient.PostJsonAsync(url, new CreateNoteRequest(NoteType.Meeting, MeetingDay, "Tanışma", "İlk görüşme yapıldı."));
        Assert.Equal(HttpStatusCode.Created, own.StatusCode);
    }

    [Fact]
    public async Task UnassignedAdvisor_Gets403()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (otherAdvisorUser, _) = await factory.Data.CreateAdvisorAsync(advisor.DepartmentId);
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(otherAdvisorUser);

        using var response = await client.GetAsync(new Uri($"/api/v1/students/{student.Id}/notes", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.SchoolOfficial)]
    public async Task StaffCannotReadNoteContents(string role)
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(await factory.CreateUserAsync(role));

        using var response = await client.GetAsync(new Uri($"/api/v1/students/{student.Id}/notes", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Student_CannotReadNotesAboutThemselves()
    {
        var (_, advisor) = await factory.Data.CreateAdvisorAsync();
        var (studentUser, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(studentUser);

        using var response = await client.GetAsync(new Uri($"/api/v1/students/{student.Id}/notes", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Validation_RequiresMeetingDateForMeetings_AndRejectsFutureDatesAndLongContent()
    {
        var (advisorUser, advisor) = await factory.Data.CreateAdvisorAsync();
        var (_, student) = await factory.Data.CreateStudentAsync(advisor.DepartmentId, advisorId: advisor.Id);
        using var client = await factory.CreateClientForAsync(advisorUser);
        var url = $"/api/v1/students/{student.Id}/notes";

        using var noDate = await client.PostJsonAsync(url, new CreateNoteRequest(NoteType.Meeting, null, "Konu", "İçerik"));
        Assert.Equal(HttpStatusCode.BadRequest, noDate.StatusCode);
        Assert.True((await noDate.ReadValidationErrorsAsync()).ContainsKey("meetingDate"));

        using var future = await client.PostJsonAsync(url, new CreateNoteRequest(NoteType.Meeting, MeetingDay.AddDays(30), "Konu", "İçerik"));
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);

        using var tooLong = await client.PostJsonAsync(url, new CreateNoteRequest(NoteType.General, null, "Konu", new string('a', AdvisorNote.ContentMaxLength + 1)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.True((await tooLong.ReadValidationErrorsAsync()).ContainsKey("content"));
    }
}
