namespace Starling.Retries;

/// <summary>Serializes application-owned retry payloads for durable retry stores.</summary>
public interface IRetryPayloadSerializer<TProfile, TContext>
{
    string Serialize(TContext context);

    TContext Deserialize(string payload);
}
