using RagAudit.RagService;
using Xunit;

namespace RagAudit.RagService.Tests;

public sealed class ModelTimeoutTests
{
    [Fact]
    public async Task Model_timeout_cancels_the_provider_call()
    {
        var pending = new TaskCompletionSource<string>();
        var error = await Assert.ThrowsAsync<TimeoutException>(() => ModelTimeouts.CallAsync(
            token => pending.Task.WaitAsync(token), TimeSpan.FromMilliseconds(10), "Embedding", CancellationToken.None));

        Assert.Contains("Embedding", error.Message);
    }

    [Fact]
    public async Task Caller_cancellation_remains_cancellation()
    {
        using var caller = new CancellationTokenSource();
        var pending = new TaskCompletionSource<string>();
        var call = ModelTimeouts.CallAsync(token => pending.Task.WaitAsync(token), TimeSpan.FromMinutes(1),
            "Generation", caller.Token);

        caller.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }
}
