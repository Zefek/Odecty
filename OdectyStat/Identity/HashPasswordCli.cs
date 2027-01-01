using Microsoft.AspNetCore.Identity;

namespace OdectyStat1.Identity;

public class HashPasswordCli
{
    public int Run()
    {
        Console.Error.Write("Heslo: ");
        var password = Console.ReadLine();
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Heslo nesmi byt prazdne.");
            return 2;
        }
        Console.WriteLine(new PasswordHasher<Account>().HashPassword(null!, password));
        return 0;
    }
}
