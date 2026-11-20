using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Idram.Infrastructure.Storage;

/// <summary>Writes and reads the records the plugin keeps in the host's data store as JSON text.</summary>
internal static class IdramStoreCodec
{
    /// <summary>Serializes a record for the store.</summary>
    /// <typeparam name="T">The record type.</typeparam>
    /// <param name="record">The record.</param>
    /// <returns>The JSON text.</returns>
    public static string Write<T>(T record)
        where T : class
    {
        return JsonSerializer.Serialize(record);
    }

    /// <summary>Reads a stored record.</summary>
    /// <typeparam name="T">The record type.</typeparam>
    /// <param name="stored">The stored text.</param>
    /// <returns>The record, or <see langword="null"/> when the text is not a record this plugin wrote.</returns>
    public static T? Read<T>(string stored)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
