namespace Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

/// <summary>What the plugin decided about one callback Idram sent. Values start at 1; 0 is not a verdict.</summary>
public enum IdramCallbackVerdict
{
    /// <summary>A pre-check: the order exists, is unpaid and the amount matches. Answer <c>OK</c>.</summary>
    PreCheckAccepted = 1,

    /// <summary>A payment confirmation whose checksum, account, order and amount all verified. Answer <c>OK</c>.</summary>
    PaymentConfirmed = 2,

    /// <summary>The callback was refused for any reason. Answer anything but <c>OK</c>.</summary>
    Rejected = 3,
}
