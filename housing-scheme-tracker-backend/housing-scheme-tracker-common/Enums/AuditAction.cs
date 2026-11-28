namespace Common.Enums;

/// <summary>What an audit event records (FSD §3.7).</summary>
public enum AuditEntityType
{
    Scheme,
    User,
}

/// <summary>Audit actions (FSD §3.7). Stored and sent as, for example, <c>USER_ADDED</c>.</summary>
public enum AuditAction
{
    SchemeCreated,
    SchemeUpdated,
    StatusChanged,
    SchemeDeleted,
    UserAdded,
    RoleChanged,
    UserRemoved,
    UserRestored,
    PasswordReset,
}
