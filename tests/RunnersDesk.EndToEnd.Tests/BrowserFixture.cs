using Microsoft.Playwright;

namespace RunnersDesk.EndToEnd.Tests;

/// <summary>
/// One Chromium for all tests of a class. Starting a browser takes a second or two, so it is shared; every test
/// still gets its own <see cref="IBrowserContext"/>, which means fresh storage and no service worker left over.
/// </summary>
/// <remarks>The browser itself is downloaded once with <c>playwright.ps1 install chromium</c> (ADR 0030).</remarks>
public sealed class BrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;

    /// <summary>The running browser.</summary>
    public IBrowser Browser { get; private set; } = null!;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        // Retries and reconnects of the phone page take seconds (backoff 1 s, 2 s, 4 s ...); the default of 5 s is too short.
        Assertions.SetDefaultExpectTimeout(45_000);
        _playwright = await Playwright.CreateAsync().ConfigureAwait(false);
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true })
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync().ConfigureAwait(false);
        }

        _playwright?.Dispose();
    }
}
