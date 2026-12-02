using System.Security.Cryptography;
using System.Text;

namespace Starling.Internal;

internal static class StableHash
{
    public static ulong Of(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return BitConverter.ToUInt64(hash, 0);
    }

    public static double ToUnitInterval(string value)
    {
        var hash = Of(value);
        return (hash + 1d) / (ulong.MaxValue + 1d);
    }
}
