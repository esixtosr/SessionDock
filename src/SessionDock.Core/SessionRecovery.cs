namespace SessionDock.Core;

public static class SessionRecovery
{
    public const int MaxAttempts = 3;

    public static bool CanResume(SessionState state, bool loggedOn, bool reconnectAllowed, int attempt) =>
        state is SessionState.Connected or SessionState.Reconnecting &&
        loggedOn && reconnectAllowed && attempt is >= 0 and <= MaxAttempts;

    // The library may change while a session window is open, including during a modal prompt.
    public static bool MatchesDestination(ConnectionProfile original, GatewayProfile? gateway, LibrarySnapshot library)
    {
        var pc = library.Connections.FirstOrDefault(candidate => candidate.Id == original.Id);
        if (pc is null || pc.Host != original.Host || pc.Port != original.Port ||
            pc.CredentialId != original.CredentialId || pc.CertificatePolicy != original.CertificatePolicy ||
            pc.AdminSession != original.AdminSession || pc.GatewayId != original.GatewayId ||
            pc.GatewayBypass != original.GatewayBypass) return false;
        if (pc.GatewayId is null) return gateway is null;
        return gateway is not null && gateway.Id == pc.GatewayId &&
            library.Gateways.Any(current => current.Id == gateway.Id &&
                current.Host == gateway.Host && current.CredentialId == gateway.CredentialId);
    }
}
