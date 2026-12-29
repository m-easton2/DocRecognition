using StratusDocRecognition.Shared.DocumentRecognition;

namespace StratusDocRecognition.Client.Services;

/// <summary>
/// The navigation badge counts (In Progress, Requires Validation, Failed). Loaded when the app opens, then refreshed on a
/// timer and after any Upload, Approve, Reject, Retry or Reopen. It returns three numbers, not documents.
/// </summary>
public class CountsState : IDisposable
{
    private readonly DocumentApiClient _api;
    private CancellationTokenSource? _cts;

    public DocumentCounts Counts { get; private set; } = new();

    /// <summary>Raised after the counts change so the drawer can redraw.</summary>
    public event Action? Changed;

    public CountsState(DocumentApiClient api) => _api = api;

    /// <summary>Refreshes once. A failure leaves the previous counts in place (the badges simply don't change).</summary>
    public async Task RefreshAsync()
    {
        try
        {
            Counts = await _api.GetCountsAsync();
            Changed?.Invoke();
        }
        catch (DocumentApiException ex)
        {
            Console.Error.WriteLine($"Could not refresh the counts: {ex.Message}");
        }
    }

    /// <summary>Starts the periodic refresh. Calling it again restarts it with the new interval.</summary>
    public void StartTimer(int seconds)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _ = RunAsync(TimeSpan.FromSeconds(Math.Max(5, seconds)), _cts.Token);
    }

    private async Task RunAsync(TimeSpan interval, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                await RefreshAsync();
        }
        catch (OperationCanceledException)
        {
            // stopped
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
