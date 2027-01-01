namespace OdectyStat1.Identity;

public class Account
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string PasswordHash { get; set; }
    public string? PreviousPasswordHash { get; set; }
    public bool Enabled { get; set; } = true;
    public List<string> Roles { get; set; } = new();
    public DateTimeOffset? LastSeenAt { get; set; }
}
