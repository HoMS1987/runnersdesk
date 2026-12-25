using RunnersDesk.Server.Start;

try
{
    await using WebApplication app = await ServerApplication.CreateAsync(args).ConfigureAwait(false);
    await app.RunAsync().ConfigureAwait(false);
    return 0;
}
catch (StartFailedException e) when (e.Reason == StartFailure.AlreadyRunning)
{
    // Not into the log: that belongs to the program that is running.
    await Console.Error.WriteLineAsync(e.Port is { } port ? $"{e.Message} Open {RunnersDeskServer.AddressOf(port)}" : e.Message).ConfigureAwait(false);
    return 1;
}
