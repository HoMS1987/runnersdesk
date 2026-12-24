using RunnersDesk.Server.Backup;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves that nobody uses the database while it is replaced, and that nobody waits forever.</summary>
public sealed class DatabaseGateTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Close_WaitsForThoseInsideAndKeepsNewcomersOut()
    {
        var gate = new DatabaseGate();
        var first = await gate.EnterAsync(Token);
        var second = await gate.EnterAsync(Token);

        var closing = gate.CloseAsync(Long);
        var newcomer = gate.EnterAsync(Token).AsTask();
        first.Dispose();
        first.Dispose();
        await Task.Delay(50, Token);
        closing.IsCompleted.Should().BeFalse("the second one is still inside");

        second.Dispose();
        var closed = await closing.WaitAsync(Long, Token);
        await Task.Delay(50, Token);
        newcomer.IsCompleted.Should().BeFalse("the gate is closed");

        closed!.Dispose();
        (await newcomer.WaitAsync(Long, Token)).Dispose();
        (await gate.CloseAsync(Long)).Should().NotBeNull("everybody has left");
    }

    [Fact]
    public async Task Close_SomebodyStaysInside_GivesUpAndOpensAgain()
    {
        var gate = new DatabaseGate();
        using var inside = await gate.EnterAsync(Token);

        (await gate.CloseAsync(TimeSpan.FromMilliseconds(50))).Should().BeNull();

        (await gate.EnterAsync(Token).AsTask().WaitAsync(Long, Token)).Dispose();
    }
}
