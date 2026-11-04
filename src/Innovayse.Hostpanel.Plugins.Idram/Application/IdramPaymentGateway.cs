using System.Text;
using Innovayse.Hostpanel.Plugins.Idram.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Idram.Application;

/// <summary>
/// Idram wallet gateway plugin. The payer is sent to Idram's merchant payment form; Idram then calls the
/// merchant result address twice (pre-check, then confirmation) and the plugin verifies both with
/// <see cref="HandleAsync"/>. Configured from the admin Integrations page via <c>integration:idram:*</c> settings.
/// </summary>
public sealed class IdramPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "idram";

    /// <summary>The one currency Idram settles in: Armenian dram, ISO 4217 numeric.</summary>
    public const string ArmenianDram = "051";

    /// <summary>The longest order number accepted; a guard, not a documented Idram limit.</summary>
    private const int MaxBillNoLength = 64;

    /// <summary>The longest description sent; a guard, not a documented Idram limit.</summary>
    private const int MaxDescriptionLength = 255;

    /// <summary>
    /// The book shared by every instance in the process. The host may build the plugin more than once, and the
    /// callback must see the payment the start call registered, so the memory cannot belong to one instance.
    /// </summary>
    private static readonly IdramOrderBook SharedBook = new(TimeProvider.System);

    /// <summary>Structured logger.</summary>
    private readonly ILogger<IdramPaymentGateway> _logger;

    /// <summary>The payments started and confirmed so far.</summary>
    private readonly IIdramOrderBook _orders;

    /// <summary>Initializes the gateway; called by the plugin resolver via ActivatorUtilities.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    public IdramPaymentGateway(IConfiguration configuration, ILogger<IdramPaymentGateway> logger)
        : this(configuration, logger, SharedBook)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit order book. Internal on purpose, so the activator only
    /// ever sees the public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="orders">The order book to use instead of the process-wide one.</param>
    internal IdramPaymentGateway(IConfiguration configuration, ILogger<IdramPaymentGateway> logger, IIdramOrderBook orders)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _orders = orders;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ArmenianDram;

    /// <inheritdoc/>
    public Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var form = BuildRedirectForm(instruction);
        _orders.Register(instruction.OrderNumber, instruction.AmountMinor);

        // Idram has no order registration call: the order number we send is the only identifier both sides share.
        return Task.FromResult(new PaymentSession(instruction.OrderNumber, form.ToQueryUrl()));
    }

    /// <summary>Builds the merchant form for a payment without registering it.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <returns>The form: Idram's address and the <c>EDP_*</c> fields.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The order number is blank or too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">
    /// A required setting is missing, or <c>PAYMENT_URL</c> is not an absolute https address on an Idram host.
    /// </exception>
    public IdramRedirectForm BuildRedirectForm(PaymentInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.OrderNumber);
        if (instruction.OrderNumber.Length > MaxBillNoLength)
        {
            throw new ArgumentException($"The order number is longer than {MaxBillNoLength} characters.", nameof(instruction));
        }

        var recAccount = Require(IdramConfigKeys.RecAccount);
        var language = IdramLanguageCodes.FromIso(instruction.Language)
            ?? IdramLanguageCodes.FromWire(GetConfig(IdramConfigKeys.Language))
            ?? IdramLanguage.Armenian;

        var fields = new List<KeyValuePair<string, string>>
        {
            new(IdramFormFields.Language, IdramLanguageCodes.ToWire(language)),
            new(IdramFormFields.RecAccount, recAccount),
            new(IdramFormFields.Description, CleanDescription(instruction.Description, instruction.OrderNumber)),
            new(IdramFormFields.Amount, IdramAmount.ToWire(instruction.AmountMinor)),
            new(IdramFormFields.BillNo, instruction.OrderNumber),
        };

        return new IdramRedirectForm(ResolvePaymentUrl(), fields);
    }

    /// <summary>
    /// Answers one request the host forwards from the callback addresses declared under <c>api.callbacks</c> in
    /// <c>plugin.json</c>: Idram's pre-check and its payment confirmation. The host authenticates nothing for a
    /// callback, so the answer rests on the form fields and the checksum alone (see <see cref="IdramCallbackProcessor"/>).
    /// The reply is the plain text Idram waits for, <c>OK</c> or a refusal, with HTTP 200.
    /// </summary>
    /// <param name="call">The callback call: the posted form is its body, and its store is the plugin-wide data store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A raw plain-text reply; a problem (403) only for a call that is not a callback.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> is <see langword="null"/>.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        // The manifest declares no client or admin route, so such a call is not one the plugin expects.
        if (call.Area != PluginArea.Callback)
        {
            return PluginReply.Problem(403, "idram_callback_only");
        }

        var form = IdramFormBody.Parse(call.Body.Span);
        var result = await HandleCallbackAsync(form, call.Store, ct);
        return PluginReply.Raw(200, Encoding.UTF8.GetBytes(result.ResponseBody), "text/plain; charset=utf-8");
    }

    /// <summary>
    /// Verifies and decides one of Idram's callbacks over already decoded form fields.
    /// </summary>
    /// <param name="form">The decoded form fields Idram posted, by name.</param>
    /// <param name="store">The host's data store of the call, where confirmed payments are recorded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict and the plain-text body to answer with.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="form"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    internal async Task<IdramCallbackResult> HandleCallbackAsync(
        IReadOnlyDictionary<string, string> form, IPluginStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(store);

        var recAccount = GetConfig(IdramConfigKeys.RecAccount);
        var secretKey = GetConfig(IdramConfigKeys.SecretKey);
        if (string.IsNullOrWhiteSpace(recAccount) || string.IsNullOrWhiteSpace(secretKey))
        {
            _logger.LogError("Idram callback refused: {Key} and {Secret} settings are not both configured.", IdramConfigKeys.RecAccount, IdramConfigKeys.SecretKey);
            return IdramCallbackResult.Reject("plugin is not configured");
        }

        var processor = new IdramCallbackProcessor(_orders, new IdramPaidLedger(store), recAccount, secretKey);
        var result = await processor.ProcessAsync(form, ct);
        if (result.Verdict == IdramCallbackVerdict.Rejected)
        {
            // The reason is a fixed phrase; the form values are never logged because they include the checksum.
            _logger.LogWarning("Idram callback refused: {Reason}.", result.Reason);
        }

        return result;
    }

    /// <inheritdoc/>
    public Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        // Idram offers no status query, so the answer is only what a verified confirmation recorded. An order we
        // do not know is Pending, never Declined: after a restart the memory is empty and a paid order must not be
        // reported as failed.
        var order = _orders.Find(gatewayOrderId);
        var status = order is { State: IdramOrderState.Paid }
            ? new GatewayPaymentStatus(
                GatewayPaymentState.Paid, order.TransactionId, IdramRawStatus.Paid, order.AmountMinor, ArmenianDram)
            : new GatewayPaymentStatus(
                GatewayPaymentState.Pending, null, order is null ? IdramRawStatus.Unknown : IdramRawStatus.Registered);
        return Task.FromResult(status);
    }

    /// <summary>
    /// Refund under the host's stable refund id. Idram's merchant API has no refund call, and so no idempotency key
    /// to pass <see cref="RefundInstruction.RefundId"/> to: nothing is sent and nothing can be repeated.
    /// </summary>
    /// <param name="instruction">The order, the amount and the host's refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Never returns normally.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Always: Idram's merchant API has no refund call.</exception>
    public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        return RefundAsync(instruction.GatewayOrderId, instruction.AmountMinor, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: Idram's merchant API has no refund call.</exception>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        throw new NotSupportedException(
            "Idram's merchant API has no refund operation. Refund the payer in the Idram merchant cabinet or through Idram support.");
    }

    /// <summary>Reads a required integration setting.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or blank.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Idram: '{key}' setting is required.")
            : value;
    }

    /// <summary>
    /// Reads the payment form address: the production one when nothing is configured, otherwise the configured one
    /// if it passes <see cref="IdramPaymentUrl.IsAllowed"/>. The refusal names the setting, never the value.
    /// </summary>
    /// <returns>The address to send the payer to.</returns>
    /// <exception cref="InvalidOperationException">The configured address is not an absolute https address on an Idram host.</exception>
    private string ResolvePaymentUrl()
    {
        var configured = GetConfig(IdramConfigKeys.PaymentUrl)?.Trim();
        if (string.IsNullOrEmpty(configured))
        {
            return IdramPaymentUrl.Production;
        }

        return IdramPaymentUrl.IsAllowed(configured)
            ? configured
            : throw new InvalidOperationException(
                $"Idram: '{IdramConfigKeys.PaymentUrl}' setting must be an absolute https address on an Idram host.");
    }

    /// <summary>Makes the description safe to send: no control characters, bounded length, never empty.</summary>
    /// <param name="description">The host's description, possibly <see langword="null"/>.</param>
    /// <param name="fallback">The text used when the description is blank.</param>
    /// <returns>The text to send as <c>EDP_DESCRIPTION</c>.</returns>
    private static string CleanDescription(string? description, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var character in description ?? string.Empty)
        {
            builder.Append(char.IsControl(character) ? ' ' : character);
        }

        var text = builder.ToString().Trim();
        if (text.Length == 0)
        {
            text = fallback;
        }

        if (text.Length <= MaxDescriptionLength)
        {
            return text;
        }

        // A cut between the two halves of a surrogate pair would leave a lone half, which is not valid text; step
        // back so the whole character is dropped instead.
        var end = char.IsHighSurrogate(text[MaxDescriptionLength - 1]) ? MaxDescriptionLength - 1 : MaxDescriptionLength;
        return text[..end];
    }
}
