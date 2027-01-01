using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.SignIn;

/// <summary>Somebody who is signed in on one browser.</summary>
/// <param name="clubName">Name of the club.</param>
/// <param name="user">The person.</param>
/// <param name="dataKey">The open data key of the club; the session wipes it when it ends.</param>
internal sealed class Session(string clubName, User user, DataKey dataKey)
{
    /// <summary>The club.</summary>
    public Guid ClubId { get; } = user.ClubId;

    /// <summary>The person.</summary>
    public Guid UserId { get; } = user.Id;

    /// <summary>Name of the club.</summary>
    public string ClubName { get; internal set; } = clubName;

    /// <summary>Name of the person.</summary>
    public string UserName { get; private set; } = user.Name;

    /// <summary>Names of the tasks of the person.</summary>
    public IReadOnlyList<string> Tasks { get; private set; } = [.. user.Tasks];

    /// <summary>What the person may do.</summary>
    public IReadOnlySet<Right> Rights { get; private set; } = ClubTasks.RightsOf(user.Tasks);

    /// <summary>Opens the personal data of the club.</summary>
    public DataKey DataKey { get; } = dataKey;

    /// <summary>When the browser sent something last.</summary>
    public DateTimeOffset SeenAt { get; set; }

    /// <summary>Takes over a new name and new tasks.</summary>
    /// <param name="changed">The same person.</param>
    public void Update(User changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        (UserName, Tasks, Rights) = (changed.Name, [.. changed.Tasks], ClubTasks.RightsOf(changed.Tasks));
    }
}

/// <summary>Everybody who is signed in. Only in memory, so the data keys are gone when the program ends (ADR 0009).</summary>
/// <remarks>An open page asks for its session every few minutes, so a session only ends by itself after its last page was closed.</remarks>
internal sealed class Sessions : IDisposable
{
    /// <summary>How long a session outlives its last page.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    private static readonly TimeSpan CleanUpInterval = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Session> _sessions = new();

    // By club. A key that was shown but not confirmed yet; it is stored only then.
    private readonly ConcurrentDictionary<Guid, RecoveryKey> _shownRecoveryKeys = new();
    private readonly TimeProvider _time;
    private readonly ITimer _cleanUp;

    /// <summary>Starts without anybody.</summary>
    /// <param name="time">Clock for the end of a session.</param>
    public Sessions(TimeProvider time)
    {
        _time = time;
        // Nobody might ever ask for an old session again, but its data key has to go.
        _cleanUp = time.CreateTimer(_ => EndOld(), null, CleanUpInterval, CleanUpInterval);
    }

    /// <summary>Starts a session.</summary>
    /// <param name="clubName">Name of the club.</param>
    /// <param name="user">The person.</param>
    /// <param name="dataKey">The open data key; belongs to the session from now on.</param>
    /// <returns>The random key for the cookie, which is not kept, and the session.</returns>
    public (string Key, Session Session) Start(string clubName, User user, DataKey dataKey)
    {
        string key = NewKey();
        Session session = new(clubName, user, dataKey) { SeenAt = _time.GetUtcNow() };
        _sessions[Hash(key)] = session;
        return (key, session);
    }

    /// <summary>Finds a session and notes that its browser is still there.</summary>
    /// <param name="key">The key from the cookie.</param>
    public Session? Find(string? key)
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (string.IsNullOrEmpty(key) || !_sessions.TryGetValue(Hash(key), out Session? session) || now - session.SeenAt > Lifetime)
        {
            return null;
        }

        session.SeenAt = now;
        return session;
    }

    /// <summary>The recovery key to print, the same for everybody in the club until somebody confirms it.</summary>
    /// <remarks>With a key for each page, a sheet that was printed and filed could be worthless without anybody noticing. It stays
    /// when people lock or sign out in between; until it is confirmed it opens nothing.</remarks>
    /// <param name="clubId">The club.</param>
    public RecoveryKey ShowRecoveryKey(Guid clubId) => _shownRecoveryKeys.GetOrAdd(clubId, _ => RecoveryKey.Create());

    /// <summary>The recovery key that waits for its confirmation; null if there is none.</summary>
    /// <param name="clubId">The club.</param>
    public RecoveryKey? ShownRecoveryKey(Guid clubId) => _shownRecoveryKeys.GetValueOrDefault(clubId);

    /// <summary>Forgets the recovery key that was shown, so that the next one is new.</summary>
    /// <param name="clubId">The club.</param>
    public void ForgetRecoveryKey(Guid clubId) => _shownRecoveryKeys.TryRemove(clubId, out _);

    /// <summary>Ends a session, if there is one.</summary>
    /// <param name="key">The key from the cookie.</param>
    public void End(string? key)
    {
        if (!string.IsNullOrEmpty(key))
        {
            Remove(Hash(key));
        }
    }

    /// <summary>Whether a session has not ended and its person may still do something. For requests that had to wait.</summary>
    /// <param name="session">The session the request came with.</param>
    /// <param name="right">The right it needs.</param>
    public bool StillHas(Session session, Right right)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Rights.Contains(right) && _sessions.Values.Contains(session);
    }

    /// <summary>Ends all sessions of a person.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="keep">The key of a session that stays, if any.</param>
    public void EndUser(Guid userId, string? keep = null)
    {
        string kept = Hash(keep ?? "");
        foreach ((string hash, Session session) in _sessions)
        {
            if (session.UserId == userId && hash != kept)
            {
                Remove(hash);
            }
        }
    }

    /// <summary>Gives the sessions of a person the new name and tasks.</summary>
    /// <param name="user">The person.</param>
    public void Update(User user)
    {
        foreach (Session session in _sessions.Values.Where(s => s.UserId == user.Id))
        {
            session.Update(user);
        }
    }

    /// <summary>Gives the sessions of a club its new name.</summary>
    /// <param name="clubId">The club.</param>
    /// <param name="name">The new name.</param>
    public void RenameClub(Guid clubId, string name)
    {
        foreach (Session session in _sessions.Values.Where(s => s.ClubId == clubId)) session.ClubName = name;
    }

    /// <summary>Ends all sessions, for example because another database with other users is there now.</summary>
    public void EndAll()
    {
        foreach (string hash in _sessions.Keys)
        {
            Remove(hash);
        }

        _shownRecoveryKeys.Clear();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cleanUp.Dispose();
        EndAll();
    }

    /// <summary>A random key with 256 bits for a cookie.</summary>
    public static string NewKey() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>What is kept of a key. It is random, so a plain hash is enough.</summary>
    /// <param name="key">The key from the cookie.</param>
    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private void EndOld()
    {
        foreach ((string hash, Session session) in _sessions)
        {
            if (_time.GetUtcNow() - session.SeenAt > Lifetime)
            {
                Remove(hash);
            }
        }
    }

    private void Remove(string hash)
    {
        if (_sessions.TryRemove(hash, out Session? session))
        {
            session.DataKey.Dispose();
        }
    }
}
