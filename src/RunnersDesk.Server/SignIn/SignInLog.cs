using System.Net;

namespace RunnersDesk.Server.SignIn;

/// <summary>Log messages around signing in. They never contain names or anything typed.</summary>
internal static partial class SignInLog
{
    /// <summary>Records that the club was set up.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "The club was set up")]
    public static partial void SetUp(ILogger logger);

    /// <summary>Records a wrong name or password.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="address">Where it came from.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "A sign-in from {Address} was refused")]
    public static partial void Refused(ILogger logger, IPAddress? address);

    /// <summary>Records that a recovery key was confirmed; an earlier one no longer works.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "The recovery key was confirmed")]
    public static partial void RecoveryKeySaved(ILogger logger);

    /// <summary>Records a new link for choosing a password.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="user">The user, by number.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "A link for choosing a password was made for user {User}")]
    public static partial void UserInvited(ILogger logger, Guid user);

    /// <summary>Records that a user was removed.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="user">The user, by number.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "User {User} was removed")]
    public static partial void UserRemoved(ILogger logger, Guid user);

    /// <summary>Records a new password.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="user">The user, by number.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "User {User} has a new password")]
    public static partial void PasswordChanged(ILogger logger, Guid user);

    /// <summary>Records that the club has changed its rules for passwords and locked computers.</summary>
    /// <param name="logger">The logger to write to.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "The rules for signing in were changed")]
    public static partial void RulesChanged(ILogger logger);
}
