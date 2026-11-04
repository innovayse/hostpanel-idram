using Innovayse.Hostpanel.Plugins.Idram.Application;
using Innovayse.Hostpanel.Plugins.Idram.Domain;
using Innovayse.Hostpanel.Plugins.Idram.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

/// <summary>Builders shared by the test classes: configuration, gateways and signed callback forms.</summary>
internal static class IdramTestData
{
    /// <summary>A made-up merchant account; not a real Idram id.</summary>
    public const string RecAccount = "100000001";

    /// <summary>A made-up secret key; not a real credential.</summary>
    public const string SecretKey = "test-secret-key";

    /// <summary>A made-up payer account.</summary>
    public const string PayerAccount = "100000777";

    /// <summary>A made-up Idram transaction id.</summary>
    public const string TransId = "55501";

    /// <summary>A made-up transaction date in Idram's format.</summary>
    public const string TransDate = "04/11/2026";

    /// <summary>Builds a configuration holding valid plugin settings.</summary>
    /// <param name="overrides">Settings that replace or add to the defaults; a <see langword="null"/> value removes the key.</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Config(Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            [$"integration:idram:{IdramConfigKeys.RecAccount}"] = RecAccount,
            [$"integration:idram:{IdramConfigKeys.SecretKey}"] = SecretKey,
        };
        foreach (var pair in overrides ?? new Dictionary<string, string?>())
        {
            values[$"integration:idram:{pair.Key}"] = pair.Value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Builds a gateway over a private order book, so tests never share state.</summary>
    /// <param name="book">The book the gateway uses.</param>
    /// <param name="overrides">Settings that replace or add to the defaults.</param>
    /// <returns>The gateway.</returns>
    public static IdramPaymentGateway Gateway(IdramOrderBook book, Dictionary<string, string?>? overrides = null)
    {
        return new IdramPaymentGateway(Config(overrides), NullLogger<IdramPaymentGateway>.Instance, book);
    }

    /// <summary>Builds a fresh, empty order book on the system clock.</summary>
    /// <returns>The book.</returns>
    public static IdramOrderBook Book()
    {
        return new IdramOrderBook(TimeProvider.System);
    }

    /// <summary>Builds the pre-check form Idram posts.</summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="amount">The amount text.</param>
    /// <param name="account">The merchant account named in the callback.</param>
    /// <returns>The fields.</returns>
    public static Dictionary<string, string> PreCheckForm(string billNo, string amount, string account = RecAccount)
    {
        return new Dictionary<string, string>
        {
            [IdramFormFields.PreCheck] = IdramFormFields.PreCheckYes,
            [IdramFormFields.BillNo] = billNo,
            [IdramFormFields.RecAccount] = account,
            [IdramFormFields.Amount] = amount,
        };
    }

    /// <summary>Builds a confirmation form signed with <see cref="SecretKey"/> the way Idram signs it.</summary>
    /// <param name="billNo">The order number.</param>
    /// <param name="amount">The amount text.</param>
    /// <param name="transId">The transaction id.</param>
    /// <param name="secretKey">The key the checksum is computed with; differs from <see cref="SecretKey"/> to forge one.</param>
    /// <returns>The fields.</returns>
    public static Dictionary<string, string> ConfirmationForm(
        string billNo, string amount, string transId = TransId, string secretKey = SecretKey)
    {
        var digest = IdramChecksum.Compute(RecAccount, amount, secretKey, billNo, PayerAccount, transId, TransDate);
        return new Dictionary<string, string>
        {
            [IdramFormFields.RecAccount] = RecAccount,
            [IdramFormFields.Amount] = amount,
            [IdramFormFields.BillNo] = billNo,
            [IdramFormFields.PayerAccount] = PayerAccount,
            [IdramFormFields.TransId] = transId,
            [IdramFormFields.TransDate] = TransDate,
            [IdramFormFields.Checksum] = Convert.ToHexString(digest),
        };
    }

    /// <summary>Registers an unpaid order in a book.</summary>
    /// <param name="book">The book.</param>
    /// <param name="billNo">The order number.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    public static void Register(IdramOrderBook book, string billNo, long amountMinor)
    {
        book.Register(billNo, amountMinor);
    }

    /// <summary>Gets the state of an order the test expects to exist.</summary>
    /// <param name="book">The book.</param>
    /// <param name="billNo">The order number.</param>
    /// <returns>The state.</returns>
    public static IdramOrderState StateOf(IdramOrderBook book, string billNo)
    {
        return book.Find(billNo)!.State;
    }

    /// <summary>Encodes fields the way Idram posts them, as an <c>application/x-www-form-urlencoded</c> body.</summary>
    /// <param name="form">The fields.</param>
    /// <returns>The body bytes.</returns>
    public static byte[] Encode(IReadOnlyDictionary<string, string> form)
    {
        var text = string.Join("&", form.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return System.Text.Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Builds the call the host forwards for a callback: the form as the body and the given store.</summary>
    /// <param name="form">The fields Idram posted.</param>
    /// <param name="store">The store bound to the call.</param>
    /// <param name="area">The area of the call; a callback unless a test says otherwise.</param>
    /// <returns>The call.</returns>
    public static PluginCall CallbackCall(
        IReadOnlyDictionary<string, string> form, IPluginStore store, PluginArea area = PluginArea.Callback)
    {
        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = "/confirmation",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = new UnusedHostApi(),
            Store = store,
            Body = Encode(form),
            ContentType = "application/x-www-form-urlencoded",
        };
    }
}
