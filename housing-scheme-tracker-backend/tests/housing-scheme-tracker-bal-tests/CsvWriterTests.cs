using System.Text;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Export;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_dal.Documents;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

/// <summary>CSV formatting and the formula-injection guard (FSD §7), UK time, and the pipeline query (FSD §10.5).</summary>
public sealed class CsvWriterTests
{
    [Theory]
    [InlineData("Riverside Quarter", "Riverside Quarter")]
    [InlineData("Flat 1, Wharf Road", "\"Flat 1, Wharf Road\"")]
    [InlineData("The \"Old\" Mill", "\"The \"\"Old\"\" Mill\"")]
    [InlineData("Line\nbreak", "\"Line\nbreak\"")]
    [InlineData("", "")]
    public void Text_is_quoted_only_when_needed(String value, String expected) =>
        CsvWriter.Format(CsvCell.Text(value)).ShouldBe(expected);

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+44 113", "'+44 113")]
    [InlineData("-1", "'-1")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("\tTabbed", "'\tTabbed")]
    [InlineData("=1,2", "\"'=1,2\"")]
    public void Text_that_a_spreadsheet_would_run_gets_a_leading_quote(String value, String expected) =>
        CsvWriter.Format(CsvCell.Text(value)).ShouldBe(expected);

    [Fact]
    public void Numbers_are_plain_with_fixed_decimals_and_never_guarded()
    {
        CsvWriter.Format(CsvCell.Money(150000m)).ShouldBe("150000.00");
        CsvWriter.Format(CsvCell.Money(-5m)).ShouldBe("-5.00");
        CsvWriter.Format(CsvCell.Number(1250)).ShouldBe("1250");
        CsvWriter.Format(CsvCell.Percent(32.6960m)).ShouldBe("32.7");
        CsvWriter.Format(CsvCell.Percent(12.25m)).ShouldBe("12.3");
        CsvWriter.Format(CsvCell.Percent(null)).ShouldBe("");
    }

    [Fact]
    public async Task Files_start_with_a_byte_order_mark_and_use_crlf()
    {
        using MemoryStream stream = new();
        await using (CsvWriter csv = new(stream))
        {
            await csv.WriteRowAsync([CsvCell.Text("a"), CsvCell.Text("£")]);
            await csv.WriteRowAsync([CsvCell.Number(1), CsvCell.Text(null)]);
        }

        Byte[] bytes = stream.ToArray();
        bytes.Take(3).ShouldBe(new Byte[] { 0xEF, 0xBB, 0xBF });
        Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).ShouldBe("a,£\r\n1,\r\n");
    }

    [Fact]
    public void Rows_follow_the_fsd_columns()
    {
        SchemeDocument scheme = new()
        {
            Name = "=Riverside",
            AddressLine1 = "12 Wharf Road",
            Town = "Leeds",
            Postcode = "LS1 4AP",
            Status = SchemeStatus.OnHold,
            OnHoldFromStatus = SchemeStatus.Planning,
            Tenures = new SchemeTenuresDocument
            {
                SocialRent = new TenureLineDocument { Homes = 20, AverageValue = 150000m },
                AffordableRent = new TenureLineDocument { Homes = 10, AverageValue = 180000m },
                SharedOwnership = new TenureLineDocument { Homes = 15, AverageValue = 250000m },
                MarketSale = new TenureLineDocument { Homes = 55, AverageValue = 320000m },
            },
            UpdatedAt = new DateTime(2026, 7, 1, 9, 30, 0, DateTimeKind.Utc),
        };

        String row = CsvWriter.FormatRow(ExportService.Row(scheme));

        row.ShouldBe(
            "'=Riverside,12 Wharf Road,,Leeds,LS1 4AP,On hold,Planning," +
            "20,150000.00,3000000.00,10,180000.00,1800000.00,15,250000.00,3750000.00,55,320000.00,17600000.00," +
            "100,26150000.00,45,45.0,32.7,2026-07-01 10:30");
        ExportService.Headers.Count.ShouldBe(25);
        ExportService.Headers[7].ShouldBe("Social rent homes");
        ExportService.Headers[^1].ShouldBe("Last updated");
    }

    [Theory]
    [InlineData("2026-01-15T12:00:00Z", "2026-01-15 12:00")]
    [InlineData("2026-03-29T00:59:00Z", "2026-03-29 00:59")] // BST starts at 01:00 UTC on the last Sunday of March
    [InlineData("2026-03-29T01:00:00Z", "2026-03-29 02:00")]
    [InlineData("2026-10-25T00:59:00Z", "2026-10-25 01:59")] // and ends at 01:00 UTC on the last Sunday of October
    [InlineData("2026-10-25T01:00:00Z", "2026-10-25 01:00")]
    [InlineData("2026-11-27T23:30:00Z", "2026-11-27 23:30")]
    public void Uk_time_follows_british_summer_time(String utc, String expected) =>
        UkTime.FromUtc(DateTime.Parse(utc, null, System.Globalization.DateTimeStyles.AdjustToUniversal))
            .ToString("yyyy-MM-dd HH:mm").ShouldBe(expected);

    [Fact]
    public void The_pipeline_view_defaults_to_active_statuses_last_updated_newest_first()
    {
        PipelineView view = PipelineView.Parse(null, "  ", null, null);
        view.ShouldBe(PipelineView.Default with { Statuses = view.Statuses });
        view.Statuses.ShouldBe(SchemeStatusExtensions.Active);

        PipelineView chosen = PipelineView.Parse(["on_site", "APPRAISAL", "ON_SITE"], " ls1 ", "totalGdv", "ASC");
        chosen.Statuses.ShouldBe([SchemeStatus.Appraisal, SchemeStatus.OnSite]);
        chosen.Search.ShouldBe("ls1");
        chosen.Sort.ShouldBe(SchemeSort.TotalGdv);
        chosen.Descending.ShouldBeFalse();
    }

    [Theory]
    [InlineData("BUILDING", null, null)]
    [InlineData(null, "size", null)]
    [InlineData(null, null, "up")]
    public void Unknown_query_values_are_bad_requests(String? status, String? sort, String? order) =>
        Should.Throw<BadRequestException>(() => PipelineView.Parse(status is null ? null : [status], null, sort, order));

    [Fact]
    public void Very_long_searches_are_bad_requests() =>
        Should.Throw<BadRequestException>(() => PipelineView.Parse(null, new String('a', PipelineView.SearchMaxLength + 1), null, null));
}
