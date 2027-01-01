using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace WebFormsUpgrade.Accounts;

// slows down a program that tries many accounts from one address
public sealed class AddressLimiter(int tries) : IDisposable
{
    public const string Message = "Too many tries from your address. Please wait 10 minutes and try again.";

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(address =>
        RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions { PermitLimit = tries, Window = TimeSpan.FromMinutes(10) }));

    public bool IsBlocked(string address) => !_limiter.AttemptAcquire(Partition(address), 0).IsAcquired;

    // false when the address has no tries left
    public bool Count(string address) => _limiter.AttemptAcquire(Partition(address)).IsAcquired;

    public void Dispose() => _limiter.Dispose();

    // one IPv6 customer gets a whole /64 network, so the last half of the address does not count
    private static string Partition(string address) =>
        IPAddress.TryParse(address, out IPAddress? ip) && ip.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(ip.GetAddressBytes(), 0, 8) : address;
}
