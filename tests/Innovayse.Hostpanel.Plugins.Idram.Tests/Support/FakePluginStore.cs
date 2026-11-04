using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Idram.Tests.Support;

/// <summary>
/// The host's plugin data store as a test double: the store is an external port (the host owns it), so a dictionary
/// stands in for it. Two gateways handed the same instance behave like two host instances over one database.
/// </summary>
internal sealed class FakePluginStore : IPluginStore
{
    /// <summary>The values by key.</summary>
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <summary>Gets a copy of what is stored, for assertions.</summary>
    public IReadOnlyDictionary<string, string> Values => new Dictionary<string, string>(_values);

    /// <inheritdoc/>
    public Task<string?> GetAsync(string key, CancellationToken ct)
    {
        Validate(key);
        return Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, CancellationToken ct)
    {
        Validate(key);
        _values[key] = value;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> RemoveAsync(string key, CancellationToken ct)
    {
        Validate(key);
        return Task.FromResult(_values.Remove(key));
    }

    /// <summary>Applies the store contract's key rule, so a test fails on a key the real store would refuse.</summary>
    /// <param name="key">The key.</param>
    /// <exception cref="ArgumentException">The key is empty, longer than 200 characters or holds a character outside letters, digits and <c>.-_:</c>.</exception>
    private static void Validate(string key)
    {
        if (key.Length is 0 or > 200 || !key.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_' or ':'))
        {
            throw new ArgumentException($"Invalid store key '{key}'.", nameof(key));
        }
    }
}
