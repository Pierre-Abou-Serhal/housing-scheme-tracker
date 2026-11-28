using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_dal.Stores;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>
/// What the pipeline shows (FSD §5.4, §10.5): statuses in lifecycle order (the active ones by default), an
/// optional search, and the sort (last updated, newest first, by default). Shared by the list and the export,
/// so a download always matches the screen.
/// </summary>
public sealed record PipelineView(IReadOnlyList<SchemeStatus> Statuses, String? Search, SchemeSort Sort, Boolean Descending)
{
    public const Int32 SearchMaxLength = 200;

    public static PipelineView Default { get; } = new(SchemeStatusExtensions.Active, null, SchemeSort.UpdatedAt, true);

    /// <summary>Reads the query string values. Anything not recognised is a <c>BAD_REQUEST</c>.</summary>
    public static PipelineView Parse(IEnumerable<String>? status, String? q, String? sort, String? order)
    {
        HashSet<SchemeStatus> chosen = [];
        foreach (String code in status ?? [])
        {
            if (!SchemeStatusExtensions.TryParseCode(code, out SchemeStatus parsed))
            {
                throw new BadRequestException($"'{code}' is not a scheme status.");
            }

            chosen.Add(parsed);
        }

        SchemeSort sortBy = SchemeSort.UpdatedAt;
        if (!String.IsNullOrWhiteSpace(sort) && !SchemeSortExtensions.TryParseCode(sort, out sortBy))
        {
            String allowed = String.Join(", ", Enum.GetValues<SchemeSort>().Select(value => value.Code()));
            throw new BadRequestException($"sort must be one of: {allowed}.");
        }

        Boolean descending = order?.Trim().ToLowerInvariant() switch
        {
            null or "" or "desc" => true,
            "asc" => false,
            _ => throw new BadRequestException("order must be asc or desc."),
        };

        String? search = String.IsNullOrWhiteSpace(q) ? null : q.Trim();
        if (search is { Length: > SearchMaxLength })
        {
            throw new BadRequestException($"The search can be up to {SearchMaxLength} characters.");
        }

        IReadOnlyList<SchemeStatus> statuses = chosen.Count > 0
            ? SchemeStatusExtensions.All.Where(chosen.Contains).ToList()
            : SchemeStatusExtensions.Active;

        return new PipelineView(statuses, search, sortBy, descending);
    }

    public SchemeQuery ToQuery(Guid organisationId) => new(organisationId, Statuses, Search, Sort, Descending);
}
