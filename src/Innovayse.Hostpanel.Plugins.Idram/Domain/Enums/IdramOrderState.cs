namespace Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;

/// <summary>The lifecycle of one payment the plugin has started. Values start at 1; 0 is not a state.</summary>
internal enum IdramOrderState
{
    /// <summary>The payer was sent to Idram; no confirmation has arrived yet.</summary>
    Registered = 1,

    /// <summary>Idram confirmed the payment and its checksum was verified.</summary>
    Paid = 2,
}
