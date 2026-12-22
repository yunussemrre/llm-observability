using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace LlmObservability.Server.Query;

/// <summary>
/// Position in the trace list: the last row of the previous page. The list is ordered by
/// (StartTime DESC, Id DESC), so the next page is "everything after this pair" (keyset pagination).
/// Unlike OFFSET, new rows arriving meanwhile cannot shift the pages. The text is opaque to clients.
/// </summary>
internal readonly record struct TraceListCursor(DateTime StartTime, Guid Id)
{
    public string Encode() =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $"{StartTime.Ticks}:{Id:N}")));

    public static bool TryDecode(string? text, out TraceListCursor cursor)
    {
        cursor = default;
        if (string.IsNullOrEmpty(text) || !Base64Url.IsValid(text))
        {
            return false;
        }

        var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(text)).Split(':');
        if (parts.Length != 2
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks > DateTime.MaxValue.Ticks
            || !Guid.TryParseExact(parts[1], "N", out var id))
        {
            return false;
        }

        cursor = new TraceListCursor(new DateTime(ticks, DateTimeKind.Utc), id);
        return true;
    }
}
