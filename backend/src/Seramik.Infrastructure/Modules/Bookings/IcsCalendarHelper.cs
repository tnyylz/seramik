using System.Text;

namespace Seramik.Infrastructure.Modules.Bookings;

public static class IcsCalendarHelper
{
    public static string BuildEvent(
        string uid,
        string summary,
        string description,
        string? location,
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc)
    {
        static string Escape(string value) =>
            value.Replace("\\", "\\\\", StringComparison.Ordinal)
                 .Replace(";", "\\;", StringComparison.Ordinal)
                 .Replace(",", "\\,", StringComparison.Ordinal)
                 .Replace("\r\n", "\\n", StringComparison.Ordinal)
                 .Replace("\n", "\\n", StringComparison.Ordinal);

        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//Toprak & Sir//Seramik Workshop//TR\r\n");
        sb.Append("METHOD:REQUEST\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        sb.Append($"UID:{Escape(uid)}@topraksir.local\r\n");
        sb.Append($"DTSTAMP:{DateTimeOffset.UtcNow:yyyyMMdd'T'HHmmss'Z'}\r\n");
        sb.Append($"DTSTART:{startsAtUtc.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\n");
        sb.Append($"DTEND:{endsAtUtc.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\n");
        sb.Append($"SUMMARY:{Escape(summary)}\r\n");
        sb.Append($"DESCRIPTION:{Escape(description)}\r\n");
        if (!string.IsNullOrWhiteSpace(location))
        {
            sb.Append($"LOCATION:{Escape(location)}\r\n");
        }
        sb.Append("STATUS:CONFIRMED\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }
}
