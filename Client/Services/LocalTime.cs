using Microsoft.JSInterop;

namespace StratusDocRecognition.Client.Services;

/// <summary>
/// Formats the UTC dates the server returns as dd/MM/yyyy HH:mm:ss in the browser's local time. .NET WebAssembly can't
/// see the browser's time zone, so the work is done by a small function in wwwroot/app.js.
/// </summary>
public class LocalTime
{
    private readonly IJSInProcessRuntime? _js;

    public LocalTime(IJSRuntime js) => _js = js as IJSInProcessRuntime;

    public string Format(DateTime? utc)
    {
        if (utc is null) return "";

        var value = utc.Value.Kind == DateTimeKind.Local
            ? utc.Value.ToUniversalTime()
            : DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc);

        try
        {
            return _js?.Invoke<string>("docRecog.formatLocal", value.ToString("o"))
                   ?? value.ToString("dd/MM/yyyy HH:mm:ss") + " UTC";
        }
        catch (JSException)
        {
            return value.ToString("dd/MM/yyyy HH:mm:ss") + " UTC";
        }
    }
}
