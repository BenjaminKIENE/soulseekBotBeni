namespace PlaylistFetcher.Infrastructure.Settings;

public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
