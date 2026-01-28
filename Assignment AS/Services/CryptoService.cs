using Microsoft.AspNetCore.DataProtection;

namespace Assignment_AS.Services;

public class CryptoService
{
    private readonly IDataProtector _protector;

    public CryptoService(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Assignment_AS.CreditCard.v1");
    }

    public string Encrypt(string plainText)
    {
        return _protector.Protect(plainText);
    }

    public string Decrypt(string cipherText)
    {
        return _protector.Unprotect(cipherText);
    }

    public string Mask(string card)
    {
        if (string.IsNullOrWhiteSpace(card) || card.Length < 4)
            return "****";

        return "**** **** **** " + card[^4..];
    }
}
