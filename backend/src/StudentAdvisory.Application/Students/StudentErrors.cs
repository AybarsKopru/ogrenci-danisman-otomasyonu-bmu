using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Students;

public static class StudentErrors
{
    public static readonly Error NotFound = Error.NotFound("student.not_found", "Öğrenci bulunamadı.");

    public static readonly Error ProfileNotFound =
        Error.NotFound("student.profile_not_found", "Hesabınıza bağlı bir öğrenci kaydı bulunamadı.");

    public static readonly Error AccessDenied =
        Error.Forbidden("student.access_denied", "Bu öğrenci size atanmış değil; bilgilerini göremezsiniz.");

    public static readonly Error RegistrationLocked = Error.Forbidden(
        "student.registration_locked",
        "Kaydınız onaylandığı için kimlik ve okul bilgilerinizi yalnızca Öğrenci İşleri değiştirebilir.");

    public static readonly Error VersionConflict = Error.Conflict(
        "concurrency.conflict",
        "Kayıt siz düzenlerken başka biri tarafından değiştirildi. Lütfen sayfayı yenileyip tekrar deneyin.");

    public static readonly Error NotPending = Error.Conflict("student.not_pending", "Bu kayıt onay beklemiyor.");

    public static readonly Error NotRejected = Error.Conflict("student.not_rejected", "Yalnızca reddedilmiş kayıtlar tekrar gönderilebilir.");

    public static readonly Error NotApproved = Error.Conflict("student.not_approved", "Kayıt henüz onaylanmadı.");

    public static readonly Error EmailNotConfirmed = Error.Conflict(
        "student.email_not_confirmed",
        "Öğrenci e-posta adresini henüz doğrulamadı. Doğrulama tamamlanmadan kayıt onaylanamaz.");

    public static readonly Error NoAdvisor = Error.NotFound("student.no_advisor", "Henüz bir danışman atanmadı.");

    public static readonly Error DuplicateEmail = Error.Conflict("student.duplicate_email", "Bu e-posta adresiyle kayıtlı bir hesap var.");

    public static readonly Error DuplicateNationalId = Error.Conflict("student.duplicate_national_id", "Bu TC kimlik numarasıyla kayıtlı bir öğrenci var.");

    public static readonly Error DuplicateStudentNumber = Error.Conflict("student.duplicate_student_number", "Bu öğrenci numarası başka bir öğrencide kayıtlı.");

    /// <summary>Öğrencinin kendi işlemlerinde: hangi alanın çakıştığını söylemez (başkasının verisi sızmasın).</summary>
    public static readonly Error DuplicateRegistration = Error.Conflict(
        "registration.duplicate",
        "Bu bilgilerle daha önce kayıt yapılmış. Şifrenizi unuttuysanız şifre sıfırlamayı kullanın veya Öğrenci İşleri ile iletişime geçin.");
}

public static class AssignmentErrors
{
    public static readonly Error AdvisorNotFound = Error.Validation("advisor.not_found", "advisorId", "Danışman bulunamadı.");

    public static readonly Error AdvisorInactive = Error.Conflict("advisor.inactive", "Danışmanın hesabı pasif; öğrenci atanamaz.");

    public static readonly Error StudentNotAssignable = Error.Conflict(
        "assignment.student_not_assignable",
        "Danışman yalnızca onaylanmış ve aktif / kayıt dondurmuş öğrencilere atanabilir.");

    public static readonly Error AlreadyAssigned = Error.Conflict("assignment.already_assigned", "Öğrenci zaten bu danışmana atanmış.");

    public static readonly Error ReasonRequired =
        Error.Validation("assignment.reason_required", "reason", "Danışman değiştirirken (aktarma) gerekçe yazmak zorunludur.");
}
