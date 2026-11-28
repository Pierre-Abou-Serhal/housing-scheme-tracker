using System.Text;
using Common.Constants;
using Common.Contracts.Errors;
using Common.Contracts.Operator;
using Common.Enums;
using Common.Exceptions;
using Common.Settings;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using Microsoft.Extensions.Options;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// Platform operator actions (BRD FR-1.8, FSD §10.9): creating an organisation and its first Admin.
/// </summary>
public sealed class OperatorService(
    Dal dal,
    OrganisationStore organisations,
    UserStore users,
    AuditEventStore auditEvents,
    AuditService audit,
    PasswordHashing hashing,
    IOptions<AuthSettings> settings,
    TimeProvider time)
{
    private const Int32 SlugMaxLength = 60;

    /// <summary>
    /// Creates an organisation and its first Admin with a temporary password, in one transaction with the
    /// <c>USER_ADDED</c> audit event (FSD §3.7). The temporary password is returned once and never stored.
    /// </summary>
    public async Task<CreateOrganisationResponse> CreateOrganisationAsync(
        CreateOrganisationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        String organisationName = request.OrganisationName?.Trim() ?? String.Empty;
        String adminName = request.AdminName?.Trim() ?? String.Empty;
        String adminEmail = EmailAddress.Normalise(request.AdminEmail);

        List<FieldError> errors = [];
        RequireText(errors, "organisationName", organisationName, UserLimits.OrganisationNameMaxLength, "an organisation name");
        RequireText(errors, "adminName", adminName, UserLimits.NameMaxLength, "the Admin's name");
        if (!EmailAddress.IsValid(adminEmail))
        {
            errors.Add(new FieldError("adminEmail", FieldRules.Email, "Enter a valid email address."));
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        if (await users.FindByEmailAsync(adminEmail, cancellationToken) is not null)
        {
            throw new DuplicateEmailException();
        }

        DateTime now = time.GetUtcNow().UtcDateTime;
        String temporaryPassword = TemporaryPassword.Generate();
        DateTime expiresAt = now.AddHours(settings.Value.TemporaryPasswordHours);

        OrganisationDocument organisation = new()
        {
            Id = Guid.NewGuid(),
            Name = organisationName,
            Slug = await UniqueSlugAsync(organisationName, cancellationToken),
            CreatedAt = now,
        };

        UserDocument admin = new()
        {
            Id = Guid.NewGuid(),
            OrganisationId = organisation.Id,
            Name = adminName,
            Email = adminEmail,
            Role = Role.Admin,
            State = UserState.Active,
            PasswordHash = hashing.Hash(temporaryPassword),
            SecurityStamp = SecurityStamp.New(),
            MustChangePassword = true,
            TemporaryPasswordExpiresAt = expiresAt,
            CreatedAt = now,
            UpdatedAt = now,
        };

        AuditEventDocument added = audit.Event(
            organisation.Id,
            actorUserId: null,
            AuditService.OperatorName,
            AuditEntityType.User,
            admin.Id,
            admin.Name,
            AuditAction.UserAdded,
            [("name", null, admin.Name), ("email", null, admin.Email), ("role", null, "ADMIN")]);

        try
        {
            await dal.RunInTransactionAsync(async (session, token) =>
            {
                await organisations.InsertAsync(session, organisation, token);
                await users.InsertAsync(session, admin, token);
                await auditEvents.InsertAsync(session, added, token);
                return true;
            }, cancellationToken);
        }
        catch (Exception exception) when (Dal.IsDuplicateKey(exception, UserStore.EmailIndex))
        {
            throw new DuplicateEmailException();
        }
        catch (Exception exception) when (Dal.IsDuplicateKey(exception, OrganisationStore.NameIndex))
        {
            throw new DuplicateNameException($"An organisation called \"{organisationName}\" already exists.");
        }

        return new CreateOrganisationResponse(
            new OrganisationSummary(organisation.Id, organisation.Name, organisation.Slug),
            new AdminSummary(admin.Id, admin.Name, admin.Email, admin.Role),
            temporaryPassword,
            new DateTimeOffset(expiresAt, TimeSpan.Zero));
    }

    /// <summary>Lower-case, hyphenated form of the name, unique across the platform (FSD §3.2).</summary>
    private async Task<String> UniqueSlugAsync(String name, CancellationToken cancellationToken)
    {
        String slug = Slugify(name);
        String candidate = slug;

        for (Int32 suffix = 2; await organisations.SlugExistsAsync(candidate, cancellationToken); suffix++)
        {
            candidate = $"{slug}-{suffix}";
        }

        return candidate;
    }

    public static String Slugify(String name)
    {
        StringBuilder builder = new();
        foreach (Char character in name.ToLowerInvariant())
        {
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        String slug = builder.ToString().Trim('-');
        if (slug.Length > SlugMaxLength)
        {
            slug = slug[..SlugMaxLength].TrimEnd('-');
        }

        return slug.Length == 0 ? "organisation" : slug;
    }

    private static void RequireText(List<FieldError> errors, String field, String value, Int32 maxLength, String description)
    {
        if (value.Length == 0)
        {
            errors.Add(new FieldError(field, FieldRules.Required, $"Enter {description}."));
        }
        else if (value.Length > maxLength)
        {
            errors.Add(new FieldError(field, FieldRules.MaxLength, $"This must be {maxLength} characters or fewer."));
        }
    }
}
