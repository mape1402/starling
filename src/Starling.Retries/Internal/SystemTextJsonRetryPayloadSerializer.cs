using System.Text.Json;

namespace Starling.Retries.Internal;

internal sealed class SystemTextJsonRetryPayloadSerializer<TProfile, TContext> : IRetryPayloadSerializer<TProfile, TContext>
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Serialize(TContext context) => JsonSerializer.Serialize(context, Options);

    public TContext Deserialize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return JsonSerializer.Deserialize<TContext>(payload, Options)
            ?? throw new InvalidOperationException($"Retry payload for '{typeof(TContext).FullName}' deserialized to null.");
    }
}
