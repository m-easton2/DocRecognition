using Microsoft.AspNetCore.Components;
using StratusDocRecognition.Client.Services;
using StratusDocRecognition.Shared.DocumentRecognition;
using Telerik.Blazor.Components;

namespace StratusDocRecognition.Client.Components;

/// <summary>
/// Shared behaviour of the list screens (In Progress, Requires Validation, Failed, Complete, Abandoned): server-side
/// paging, sorting and file-name search through the grid's OnRead, single-row selection, and error handling that leaves
/// the grid showing its current data when the service fails.
///
/// A screen supplies <see cref="Screen"/> and the grid markup; the base does the rest. Nothing is loaded until the
/// grid asks (when the screen opens, or when the user pages, sorts, searches or clicks Refresh).
/// </summary>
public abstract class DocumentListPageBase<TRow> : ComponentBase, IDisposable where TRow : class
{
    [Inject] protected DocumentApiClient Api { get; set; } = default!;
    [Inject] protected CountsState Counts { get; set; } = default!;
    [Inject] protected Notifier Notifier { get; set; } = default!;
    [Inject] protected LocalTime Time { get; set; } = default!;

    /// <summary>The API screen name: in-progress, requires-validation, failed, complete or abandoned.</summary>
    protected abstract string Screen { get; }

    protected abstract string DocumentIdOf(TRow row);
    protected abstract string FileNameOf(TRow row);

    protected TelerikGrid<TRow>? GridRef;
    protected const int PageSize = 25;

    protected string SearchText { get; set; } = "";
    protected DateTime? From { get; set; }
    protected DateTime? To { get; set; }
    protected bool IsLoading { get; private set; }

    /// <summary>Complete and Abandoned default to the last 30 days, because those lists only grow. Other screens return null.</summary>
    protected virtual int? DefaultLastDays => null;

    protected override void OnInitialized()
    {
        if (DefaultLastDays is int days)
        {
            From = DateTime.Today.AddDays(-days);
            To = DateTime.Today.AddDays(1).AddTicks(-1);
        }
    }

    protected TRow? Selected { get; private set; }
    protected IEnumerable<TRow> SelectedItems { get; set; } = Array.Empty<TRow>();

    // The last good page: shown again if a refresh fails, so the grid is never emptied by a service error.
    private List<TRow> _lastItems = new();
    private int _lastTotal;
    private CancellationTokenSource? _readCts;

    protected async Task OnReadAsync(GridReadEventArgs args)
    {
        // A newer read supersedes an older one still in flight.
        _readCts?.Cancel();
        _readCts = new CancellationTokenSource();
        var ct = _readCts.Token;

        var sort = args.Request.Sorts.FirstOrDefault();
        var query = new DocumentQuery
        {
            Search = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
            Skip = args.Request.Skip,
            Take = args.Request.PageSize > 0 ? args.Request.PageSize : PageSize,
            Sort = sort == null ? null : $"{sort.Member} {(sort.SortDirection.ToString() == "Descending" ? "desc" : "asc")}",
            From = From,
            To = To
        };

        IsLoading = true;
        try
        {
            var result = await Api.GetListAsync<TRow>(Screen, query, ct);
            _lastItems = result.Items;
            _lastTotal = result.Total;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (DocumentApiException ex)
        {
            Notifier.Error(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }

        args.Data = _lastItems;
        args.Total = _lastTotal;
    }

    protected void OnSelectedItemsChanged(IEnumerable<TRow> items)
    {
        SelectedItems = items;
        Selected = items.FirstOrDefault();
        SelectionChanged();
    }

    /// <summary>Hook for screens that react to a row being selected or cleared.</summary>
    protected virtual void SelectionChanged() { }

    protected void ClearSelection()
    {
        SelectedItems = Array.Empty<TRow>();
        Selected = null;
        SelectionChanged();
    }

    /// <summary>Reloads the grid (Refresh button, search, or after an action that changed the list).</summary>
    protected void Reload()
    {
        ClearSelection();
        GridRef?.Rebind();
    }

    protected async Task SearchKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
    {
        if (e.Key == "Enter") await ApplySearchAsync();
    }

    protected Task ApplySearchAsync()
    {
        Reload();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _readCts?.Cancel();
        _readCts?.Dispose();
    }
}
