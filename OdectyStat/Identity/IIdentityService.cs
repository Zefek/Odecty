namespace OdectyStat1.Identity;

public interface IIdentityService
{
    Task<Verification> Verify(string name, string password, CancellationToken cancellationToken);
}

public enum VerificationStatus
{
    Accepted,
    Rejected,
    Unknown
}

public record Verification(VerificationStatus Status, IReadOnlyList<string> Roles);
