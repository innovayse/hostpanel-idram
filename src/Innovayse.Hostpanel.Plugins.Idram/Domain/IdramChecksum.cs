using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Idram.Domain;

/// <summary>
/// The <c>EDP_CHECKSUM</c> Idram signs a payment confirmation with: the MD5 of the colon-joined values
/// <c>EDP_REC_ACCOUNT:EDP_AMOUNT:SECRET_KEY:EDP_BILL_NO:EDP_PAYER_ACCOUNT:EDP_TRANS_ID:EDP_TRANS_DATE</c>.
/// </summary>
/// <remarks>
/// MD5 is weak, but it is the algorithm Idram's merchant API prescribes and the plugin cannot choose another.
/// The secret key is part of the hashed text, so the checksum is a keyed digest only as long as the key stays secret.
/// The amount is hashed exactly as Idram sent it, never re-formatted.
/// </remarks>
internal static class IdramChecksum
{
    /// <summary>Length of an MD5 digest in bytes.</summary>
    private const int DigestLength = 16;

    /// <summary>Computes the checksum for a confirmation.</summary>
    /// <param name="recAccount">The merchant account, <c>EDP_REC_ACCOUNT</c>.</param>
    /// <param name="amount">The amount text exactly as received, <c>EDP_AMOUNT</c>.</param>
    /// <param name="secretKey">The merchant secret key.</param>
    /// <param name="billNo">The order number, <c>EDP_BILL_NO</c>.</param>
    /// <param name="payerAccount">The payer's account, <c>EDP_PAYER_ACCOUNT</c>.</param>
    /// <param name="transId">Idram's transaction id, <c>EDP_TRANS_ID</c>.</param>
    /// <param name="transDate">The transaction date text, <c>EDP_TRANS_DATE</c>.</param>
    /// <returns>The 16-byte digest.</returns>
    public static byte[] Compute(
        string recAccount,
        string amount,
        string secretKey,
        string billNo,
        string payerAccount,
        string transId,
        string transDate)
    {
        var text = string.Join(':', recAccount, amount, secretKey, billNo, payerAccount, transId, transDate);
        return MD5.HashData(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Tells whether a received checksum matches the one computed from the received fields.</summary>
    /// <param name="received">The <c>EDP_CHECKSUM</c> text, hexadecimal in either case.</param>
    /// <param name="expected">The digest from <see cref="Compute"/>.</param>
    /// <returns><see langword="true"/> when they are equal; <see langword="false"/> for a malformed or different value.</returns>
    public static bool Matches(string? received, byte[] expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (received is null || received.Length != DigestLength * 2)
        {
            return false;
        }

        byte[] actual;
        try
        {
            actual = Convert.FromHexString(received);
        }
        catch (FormatException)
        {
            return false;
        }

        // Constant time: a mismatch must not reveal how many leading bytes were right.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
