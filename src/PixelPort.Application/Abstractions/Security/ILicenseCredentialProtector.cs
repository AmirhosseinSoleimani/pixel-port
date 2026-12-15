namespace PixelPort.Application.Abstractions.Security;

public interface ILicenseCredentialProtector
{
    string Protect(string plaintext, string purpose);
    string Unprotect(string ciphertext, string purpose);
}
