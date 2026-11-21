using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

/// <summary>
/// The host facts of a call on a host that offers <see cref="IPluginHostPaymentApi"/>: it records every order read the
/// plugin asks for, and can be told to fail the request.
/// </summary>
internal sealed class RecordingPaymentHostApi : UnusedHostApi, IPluginHostPaymentApi
{
    /// <summary>The order ids the plugin asked the host to read, in order.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>The failure to throw from every request; <see langword="null"/> for a request that succeeds.</summary>
    public Exception? Failure { get; init; }

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        Requests.Add(gatewayOrderId);
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
