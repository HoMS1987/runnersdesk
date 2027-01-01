using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks the one door to the PDF library.</summary>
public sealed class DocumentFontsTests
{
    // The library shares its fonts between all threads and does not say whether that is safe.
    [Fact]
    public void Create_FromSeveralThreads_LetsInOneAtATime()
    {
        int inside = 0, most = 0;

        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ => DocumentFonts.Create<byte[]>(() =>
        {
            int now = Interlocked.Increment(ref inside);
            // Long enough for another thread to come in if nothing holds it back.
            Thread.Sleep(20);
            most = Math.Max(most, now);
            Interlocked.Decrement(ref inside);
            return [];
        }, parallel: false));

        most.Should().Be(1);
    }
}
