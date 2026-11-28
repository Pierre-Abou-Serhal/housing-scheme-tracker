namespace Common.Enums;

/// <summary>A user's role within their organisation (BRD §5, FSD §3.3). Sent as <c>ADMIN</c>, <c>EDITOR</c>, <c>VIEWER</c>.</summary>
public enum Role
{
    Admin,
    Editor,
    Viewer,
}

/// <summary>Whether a user can sign in (FSD §3.3). Sent as <c>ACTIVE</c> or <c>REMOVED</c>.</summary>
public enum UserState
{
    Active,
    Removed,
}
