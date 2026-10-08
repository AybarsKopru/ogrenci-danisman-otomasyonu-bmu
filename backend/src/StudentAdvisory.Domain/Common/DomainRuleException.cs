namespace StudentAdvisory.Domain.Common;

/// <summary>
/// Bir iş kuralı ihlal edildiğinde fırlatılır (ör. onaylanmış kaydı tekrar onaylamak).
/// API katmanı bunu 409 Conflict yanıtına çevirir; <see cref="Code"/> istemcinin hatayı tanıması içindir.
/// </summary>
public sealed class DomainRuleException : Exception
{
    public DomainRuleException()
        : this("domain.rule_violation", "İş kuralı ihlali.")
    {
    }

    public DomainRuleException(string message)
        : this("domain.rule_violation", message)
    {
    }

    public DomainRuleException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "domain.rule_violation";
    }

    public DomainRuleException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
