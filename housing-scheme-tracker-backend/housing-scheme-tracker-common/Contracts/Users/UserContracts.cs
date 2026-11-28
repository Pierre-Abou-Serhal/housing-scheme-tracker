using Common.Enums;

namespace Common.Contracts.Users;

// User management shapes (FSD §10.7).

/// <summary>The user object.</summary>
public sealed record UserResponse(Guid Id, String Name, String Email, Role Role, UserState State, DateTimeOffset CreatedAt);

public sealed record UserListResponse(IReadOnlyList<UserResponse> Items);

/// <summary>Body of <c>POST /users</c>.</summary>
public sealed record AddUserRequest(String? Name, String? Email, Role? Role);

/// <summary>Body of <c>PATCH /users/{id}</c>.</summary>
public sealed record ChangeRoleRequest(Role? Role);

/// <summary>
/// Returned when a temporary password is issued: adding, resetting or restoring a user. The password is
/// in this response only and is never available again (FSD §10.7).
/// </summary>
public sealed record TemporaryPasswordResponse(UserResponse User, String TemporaryPassword, DateTimeOffset TemporaryPasswordExpiresAt);
