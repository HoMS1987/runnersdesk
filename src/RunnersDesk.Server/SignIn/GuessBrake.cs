using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace RunnersDesk.Server.SignIn;

/// <summary>
/// Slows down guessing of passwords, recovery keys and the setup password (ADR 0049). After some wrong ones the next has to wait a
/// moment; nobody is ever locked out for good, and phones and timing never come here.
/// </summary>
/// <remarks>
/// Each person or address has a stock of attempts that fills up again by itself. A wrong one uses one up. Strangers also share one stock, because an address can be one of many or, without a proxy that names it, made up. Browsers somebody has signed in on
/// before count for that person, so a stranger cannot keep the club out. In memory only: a restart fills every stock, which nobody outside can cause.
/// </remarks>
/// <param name="time">Clock.</param>
/// <param name="mode">Knows who sits at the laptop.</param>
/// <param name="logger">Says when the brake begins to work.</param>
internal sealed class GuessBrake(TimeProvider time, ServerMode mode, ILogger<GuessBrake> logger)
{
    /// <summary>Wrong attempts in a row for one person or address before each has to wait.</summary>
    public const int OwnAttempts = 10;

    /// <summary>The same for all strangers together.</summary>
    public const int StrangersAttempts = 60;

    /// <summary>Time until one more attempt is there.</summary>
    public static readonly TimeSpan OwnRefill = TimeSpan.FromMinutes(1);

    /// <summary>The same for all strangers together.</summary>
    public static readonly TimeSpan StrangersRefill = TimeSpan.FromSeconds(2);

    private const string Strangers = "strangers";

    // By person or address. Only what is not full is kept. Strangers cannot fill the memory, because each entry of theirs costs an attempt from
    // the shared stock.
    private readonly Dictionary<string, Stock> _stocks = [];
    private readonly Lock _lock = new();

    /// <summary>How many stocks are in memory.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _stocks.Count;
            }
        }
    }

    /// <summary>Uses up an attempt before a secret is checked, so that many at once do not slip through.</summary>
    /// <param name="http">The request.</param>
    /// <param name="visitor">Who sent it.</param>
    /// <returns>The attempt; call <see cref="Attempt.Succeeded"/> if the secret was right. Null if the visitor has to wait: then the
    /// secret must not be checked, and <see cref="Refuse"/> gives the answer.</returns>
    public Attempt? TryStart(HttpContext http, Visitor visitor)
    {
        // Whoever sits there could copy the database and guess without us.
        if (mode.IsAtLaptop(http))
        {
            return new(this, []);
        }

        string[] keys = KeysOf(http, visitor);
        DateTimeOffset now = time.GetUtcNow();
        bool lastOne = false;
        lock (_lock)
        {
            foreach (string full in _stocks.Where(s => Left(s.Key, now) >= Capacity(s.Key)).Select(s => s.Key).ToList())
            {
                _stocks.Remove(full);
            }

            if (keys.Any(k => Left(k, now) < 1))
            {
                return null;
            }

            foreach (string key in keys)
            {
                double left = Left(key, now) - 1;
                _stocks[key] = new(left, now);
                lastOne |= left < 1;
            }
        }

        if (lastOne)
        {
            // Once per use of the last attempt and not for every refused request, so that nobody can fill the disk.
            SignInLog.Slowed(logger, http.Connection.RemoteIpAddress);
        }

        return new(this, keys);
    }

    /// <summary>The answer for a visitor who has to wait.</summary>
    /// <param name="http">The request.</param>
    public static IResult Refuse(HttpContext http)
    {
        // The longest it can take.
        http.Response.Headers.RetryAfter = OwnRefill.TotalSeconds.ToString(CultureInfo.InvariantCulture);
        return Results.StatusCode(StatusCodes.Status429TooManyRequests);
    }

    private static string[] KeysOf(HttpContext http, Visitor visitor) =>
        // Not the browser itself: every sign-in makes it a new one, and with an own password somebody could get new attempts for others like that.
        visitor.PersonId is { } person ? [$"person {person}"]
        : [$"address {Network(http.Connection.RemoteIpAddress)}", Strangers];

    /// <summary>The address; for IPv6 only the part that belongs to one connection, because every device can choose the rest itself.</summary>
    private static string Network(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8)) : address.ToString();
    }

    private static int Capacity(string key) => key == Strangers ? StrangersAttempts : OwnAttempts;

    private double Left(string key, DateTimeOffset now) => !_stocks.TryGetValue(key, out Stock stock) ? Capacity(key)
        // A clock that was set back must not take attempts away.
        : Math.Min(Capacity(key), stock.Left + (Math.Max(0, (now - stock.At).Ticks) / (double)(key == Strangers ? StrangersRefill : OwnRefill).Ticks));

    private void GiveBack(string[] keys)
    {
        DateTimeOffset now = time.GetUtcNow();
        lock (_lock)
        {
            foreach (string key in keys)
            {
                // Only this one. Otherwise somebody with an own password could guess others without end by signing in between.
                _stocks[key] = new(Math.Min(Capacity(key), Left(key, now) + 1), now);
            }
        }
    }

    /// <summary>Attempts that were left at a moment.</summary>
    private readonly record struct Stock(double Left, DateTimeOffset At);

    /// <summary>One attempt that was allowed.</summary>
    /// <param name="brake">Where it came from.</param>
    /// <param name="keys">Whose stocks it was taken from.</param>
    internal sealed class Attempt(GuessBrake brake, string[] keys)
    {
        /// <summary>Gives the attempt back, because the secret was right. Call it once.</summary>
        public void Succeeded() => brake.GiveBack(keys);
    }
}
