namespace StratusDocRecognition.Client.Components;

/// <summary>
/// One choice in a SAP type-ahead list: the SAP code, how it is shown ("code - name"), and the SAP record it came from
/// (a BusinessPartnerRef or an ItemRef) so the editor doesn't have to look it up again.
/// </summary>
public class PickOption
{
    public string Code { get; set; } = "";
    public string Text { get; set; } = "";
    public object? Source { get; set; }
}
