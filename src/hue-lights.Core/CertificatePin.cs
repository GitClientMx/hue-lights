using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace hue_lights.Core;

/// <summary>
/// De bridge gebruikt een certificaat dat Windows niet vertrouwt. Bij de eerste verbinding onthouden we de vingerafdruk;
/// daarna is alleen dat ene certificaat nog goed, zodat een ander apparaat zich niet als de bridge kan voordoen.
/// </summary>
public sealed class CertificatePin(string? fingerprint = null)
{
    private readonly Lock gate = new();

    public string? Fingerprint { get; private set; } = fingerprint;

    /// <summary>Of het laatst aangeboden certificaat is geweigerd.</summary>
    public bool Rejected { get; private set; }

    public bool Accept(X509Certificate? certificate)
    {
        if (certificate is null)
        {
            return false;
        }

        string offered = certificate.GetCertHashString(HashAlgorithmName.SHA256);

        // Verbindingen worden naast elkaar opgezet; alleen de eerste mag de vingerafdruk vastleggen.
        lock (gate)
        {
            Fingerprint ??= offered;
            Rejected = !string.Equals(Fingerprint, offered, StringComparison.OrdinalIgnoreCase);

            return !Rejected;
        }
    }
}
