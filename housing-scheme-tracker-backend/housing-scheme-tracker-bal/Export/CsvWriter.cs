using System.Globalization;
using System.Text;

namespace housing_scheme_tracker_bal.Export;

/// <summary>
/// Writes CSV as FSD §7 requires: UTF-8 with a byte-order mark, commas, CRLF line endings, quotes only where
/// needed (with quotes inside doubled), and a guard against spreadsheet formulas in text. Rows are written one
/// at a time straight to the output, so memory use stays flat whatever the size (TSD §7.4).
/// </summary>
public sealed class CsvWriter(Stream output) : IAsyncDisposable
{
    private static readonly Char[] NeedsQuotes = [',', '"', '\r', '\n'];
    private static readonly Char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];

    private readonly StreamWriter writer = new(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), bufferSize: 16 * 1024, leaveOpen: true)
    {
        NewLine = "\r\n",
    };

    public Task WriteRowAsync(IEnumerable<CsvCell> cells, CancellationToken cancellationToken = default) =>
        writer.WriteLineAsync(FormatRow(cells).AsMemory(), cancellationToken);

    public Task FlushAsync(CancellationToken cancellationToken = default) => writer.FlushAsync(cancellationToken);

    public ValueTask DisposeAsync() => writer.DisposeAsync();

    /// <summary>One line of CSV, without the line ending.</summary>
    public static String FormatRow(IEnumerable<CsvCell> cells) => String.Join(',', cells.Select(Format));

    /// <summary>
    /// One field. Text starting with <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, tab or carriage return gets a
    /// leading <c>'</c> so a spreadsheet shows it rather than running it (FSD §7). Numbers are never changed.
    /// </summary>
    public static String Format(CsvCell cell)
    {
        String value = cell.Value ?? String.Empty;
        if (cell.IsText && value.Length > 0 && FormulaStarts.Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.IndexOfAny(NeedsQuotes) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}

/// <summary>One CSV field: text (checked for formulas) or a number already formatted.</summary>
public readonly record struct CsvCell(String? Value, Boolean IsText)
{
    public static CsvCell Text(String? value) => new(value, true);

    public static CsvCell Number(Int32 value) => new(value.ToString(CultureInfo.InvariantCulture), false);

    /// <summary>Money: 2 decimal places, no "£" and no thousands separators, for example <c>150000.00</c> (FSD §7).</summary>
    public static CsvCell Money(Decimal value) => new(value.ToString("0.00", CultureInfo.InvariantCulture), false);

    /// <summary>A percentage to 1 decimal place, or empty when it cannot be worked out (FSD §7).</summary>
    public static CsvCell Percent(Decimal? value) =>
        new(value is { } percent ? Math.Round(percent, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture) : null, false);
}
