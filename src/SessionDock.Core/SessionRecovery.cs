namespace SessionDock.Core;

public static class SessionRecovery
{
    public const int MaxAttempts = 3;

    public static bool CanResume(SessionState state, bool loggedOn, bool reconnectAllowed, int attempt) =>
        state is SessionState.Connected or SessionState.Reconnecting &&
        loggedOn && reconnectAllowed && attempt is >= 0 and <= MaxAttempts;

    public static bool SameDestination(ConnectionProfile original, ConnectionProfile current) =>
        current.Id == original.Id && current.Host == original.Host && current.Port == original.Port &&
        current.CredentialId == original.CredentialId && current.CertificatePolicy == original.CertificatePolicy &&
        current.AdminSession == original.AdminSession && current.GatewayId == original.GatewayId &&
        current.GatewayBypass == original.GatewayBypass;

    public static IEnumerable<Guid> ConnectionsUsingCredential(LibrarySnapshot library, Guid credentialId)
    {
        var gateways = library.Gateways.Where(g => g.CredentialId == credentialId).Select(g => g.Id).ToHashSet();
        return library.Connections.Where(pc => pc.CredentialId == credentialId ||
            pc.GatewayId is { } gatewayId && gateways.Contains(gatewayId)).Select(pc => pc.Id);
    }

    // The library may change while a session window is open, including during a modal prompt.
    public static bool MatchesDestination(ConnectionProfile original, GatewayProfile? gateway, LibrarySnapshot library)
    {
        var pc = library.Connections.FirstOrDefault(candidate => candidate.Id == original.Id);
        if (pc is null || !SameDestination(original, pc)) return false;
        if (pc.GatewayId is null) return gateway is null;
        return gateway is not null && gateway.Id == pc.GatewayId &&
            library.Gateways.Any(current => current.Id == gateway.Id &&
                current.Host == gateway.Host && current.CredentialId == gateway.CredentialId);
    }
}
