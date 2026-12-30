namespace ClarissaBot.Api.Middleware;

using System.Net;
using System.Net.Sockets;

/// <summary>
/// Identifies the visitor behind a request, for the usage limits.
/// </summary>
public static class ClientIdentifier
{
    /// <summary>
    /// Uses CF-Connecting-IP, which Cloudflare sets and visitors cannot override.
    /// X-Forwarded-For is ignored on purpose: its first value comes from the visitor.
    /// </summary>
    public static string Get(HttpContext context)
    {
        if (!IPAddress.TryParse(context.Request.Headers["CF-Connecting-IP"].ToString(), out var address))
        {
            address = context.Connection.RemoteIpAddress;
        }

        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        // One IPv6 connection usually gets a whole /64, so count that as one visitor.
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }
}
