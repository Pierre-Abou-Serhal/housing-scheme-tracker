using System.Globalization;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Export;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using MongoDB.Driver;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// The pipeline CSV export (FSD §6.7, §7): every scheme matching the view, in its order, all pages. All roles.
/// Rows are read from a database cursor and written straight out, so memory use stays flat (TSD §4.4).
/// </summary>
public sealed class ExportService(SchemeStore schemes, OrganisationStore organisations, ICurrentUser currentUser, TimeProvider time)
{
    /// <summary>The header row, in the order of FSD §7.</summary>
    public static IReadOnlyList<String> Headers { get; } = BuildHeaders();

    /// <summary><c>{organisation-slug}_pipeline_{YYYY-MM-DD}.csv</c>, dated in UK time (FSD §7).</summary>
    public async Task<String> FileNameAsync(CancellationToken cancellationToken = default)
    {
        OrganisationDocument organisation = await organisations.GetAsync(currentUser.OrganisationId, cancellationToken)
                                            ?? throw new UnauthenticatedException();
        String date = UkTime.FromUtc(time.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"{organisation.Slug}_pipeline_{date}.csv";
    }

    /// <summary>Writes the header and one row per matching scheme to <paramref name="output"/>.</summary>
    public async Task WriteAsync(PipelineView view, Stream output, CancellationToken cancellationToken = default)
    {
        await using CsvWriter csv = new(output);
        await csv.WriteRowAsync(Headers.Select(CsvCell.Text), cancellationToken);

        using IAsyncCursor<SchemeDocument> cursor = await schemes.StreamAsync(view.ToQuery(currentUser.OrganisationId), cancellationToken);
        while (await cursor.MoveNextAsync(cancellationToken))
        {
            foreach (SchemeDocument scheme in cursor.Current)
            {
                await csv.WriteRowAsync(Row(scheme), cancellationToken);
            }

            await csv.FlushAsync(cancellationToken);
        }

        await csv.FlushAsync(cancellationToken);
    }

    /// <summary>One scheme's row (FSD §7). The figures are recalculated from the tenure lines, as on screen.</summary>
    public static IEnumerable<CsvCell> Row(SchemeDocument scheme)
    {
        TenureMix mix = SchemeMapper.ToMix(scheme.Tenures);
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        yield return CsvCell.Text(scheme.Name);
        yield return CsvCell.Text(scheme.AddressLine1);
        yield return CsvCell.Text(scheme.AddressLine2);
        yield return CsvCell.Text(scheme.Town);
        yield return CsvCell.Text(scheme.Postcode);
        yield return CsvCell.Text(scheme.Status.Label());
        yield return CsvCell.Text(scheme.Status == SchemeStatus.OnHold ? scheme.OnHoldFromStatus?.Label() : null);

        foreach (Tenure tenure in TenureExtensions.All)
        {
            yield return CsvCell.Number(mix[tenure].Homes);
            yield return CsvCell.Money(mix[tenure].AverageValue);
            yield return CsvCell.Money(metrics.Tenures[tenure].Gdv);
        }

        yield return CsvCell.Number(metrics.TotalHomes);
        yield return CsvCell.Money(metrics.TotalGdv);
        yield return CsvCell.Number(metrics.AffordableHomes);
        yield return CsvCell.Percent(metrics.AffordablePercentHomes);
        yield return CsvCell.Percent(metrics.AffordablePercentValue);
        yield return CsvCell.Text(UkTime.FromUtc(scheme.UpdatedAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
    }

    private static List<String> BuildHeaders()
    {
        List<String> headers = ["Scheme name", "Address line 1", "Address line 2", "Town", "Postcode", "Status", "On hold from"];
        foreach (Tenure tenure in TenureExtensions.All)
        {
            headers.Add($"{tenure.Label()} homes");
            headers.Add($"{tenure.Label()} average value");
            headers.Add($"{tenure.Label()} GDV");
        }

        headers.AddRange(["Total homes", "Total GDV", "Affordable homes", "Affordable % (homes)", "Affordable % (value)", "Last updated"]);
        return headers;
    }
}
