using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace OdectyStat1.Identity;

internal sealed class IdentityService : IIdentityService
{
    private readonly IdentityDbContext context;
    private readonly IPasswordHasher<Account> hasher;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<IdentityService> logger;

    public IdentityService(
        IdentityDbContext context,
        IPasswordHasher<Account> hasher,
        TimeProvider timeProvider,
        ILogger<IdentityService> logger)
    {
        this.context = context;
        this.hasher = hasher;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task<Verification> Verify(string name, string password, CancellationToken cancellationToken)
    {
        var account = await Find(name, cancellationToken);
        if (account == null)
        {
            return new Verification(VerificationStatus.Unknown, []);
        }
        if (!account.Enabled)
        {
            logger.LogWarning("Disabled account {Account} attempted to authenticate", account.Name);
            return new Verification(VerificationStatus.Rejected, []);
        }

        if (Matches(account, account.PasswordHash, password))
        {
            if (account.PreviousPasswordHash != null)
            {
                account.PreviousPasswordHash = null;
                logger.LogInformation("Account {Account} switched to its new password", account.Name);
            }
        }
        else if (account.PreviousPasswordHash != null && Matches(account, account.PreviousPasswordHash, password))
        {
            logger.LogInformation("Account {Account} still uses its previous password", account.Name);
        }
        else
        {
            logger.LogWarning("Account {Account} sent an invalid password", account.Name);
            return new Verification(VerificationStatus.Rejected, []);
        }

        account.LastSeenAt = timeProvider.GetUtcNow();
        await context.SaveChangesAsync(cancellationToken);
        return new Verification(VerificationStatus.Accepted, account.Roles);
    }

    private Task<Account?> Find(string name, CancellationToken cancellationToken)
    {
        return context.Accounts.SingleOrDefaultAsync(d => d.Name == name, cancellationToken);
    }

    private bool Matches(Account account, string hash, string password)
    {
        return hasher.VerifyHashedPassword(account, hash, password) != PasswordVerificationResult.Failed;
    }
}
