using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace PlaylistFetcher.Infrastructure.Settings;

/// <summary>
/// Chiffrement DPAPI lié à la session Windows de l'utilisateur courant :
/// le secret n'est déchiffrable que par ce compte, sur cette machine.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretProtector : ISecretProtector
{
    // Entropie propre à l'application : un autre programme du même utilisateur
    // appelant DPAPI sans cette valeur ne peut pas déchiffrer.
    private static readonly byte[] Entropy = "PlaylistFetcher.v1"u8.ToArray();

    public string Protect(string plaintext)
    {
        var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plaintext), Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(cipher);
    }

    public string Unprotect(string protectedValue)
    {
        var plain = ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(plain);
    }
}
