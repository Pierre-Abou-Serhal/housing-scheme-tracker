using Common.Enums;

namespace Common.Contracts.Auth;

/// <summary>Body of <c>POST /auth/sign-in</c> (FSD §10.4).</summary>
public sealed record SignInRequest(String? Email, String? Password);

/// <summary>
/// Body of <c>POST /auth/change-password</c> (FSD §10.4). <see cref="CurrentPassword"/> may be left out
/// only while the user must replace a temporary password (FSD S-02), because they proved it by signing in.
/// </summary>
public sealed record ChangePasswordRequest(String? CurrentPassword, String? NewPassword);

/// <summary>Returned by sign-in and <c>GET /auth/me</c> (FSD §10.4).</summary>
public sealed record SessionResponse(SessionUser User, SessionOrganisation Organisation, String CsrfToken);

public sealed record SessionUser(Guid Id, String Name, String Email, Role Role, Boolean MustChangePassword);

public sealed record SessionOrganisation(Guid Id, String Name);
