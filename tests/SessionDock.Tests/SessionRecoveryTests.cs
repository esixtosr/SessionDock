using SessionDock.Core;
using SessionDock.Rdp.Windows;

namespace SessionDock.Tests;

public sealed class SessionRecoveryTests
{
    [Theory]
    [InlineData(SessionState.Connected, true, true, 1, true)]
    [InlineData(SessionState.Reconnecting, true, true, 3, true)]
    [InlineData(SessionState.Reconnecting, true, true, 4, false)]
    [InlineData(SessionState.Reconnecting, true, false, 1, false)]
    [InlineData(SessionState.Reconnecting, false, true, 1, false)]
    [InlineData(SessionState.Authenticating, false, true, 1, false)]
    [InlineData(SessionState.Disconnecting, true, true, 1, false)]
    [InlineData(SessionState.Disconnected, true, true, 1, false)]
    [InlineData(SessionState.Failed, true, true, 1, false)]
    public void ResumeRequiresASignedInSessionWithinRetryBudget(SessionState state, bool loggedOn, bool enabled, int attempt, bool expected)
        => Assert.Equal(expected, SessionRecovery.CanResume(state, loggedOn, enabled, attempt));

    [Fact]
    public void SavedSessionCannotRetryWhenItsDestinationOrSignInPolicyChanged()
    {
        var profile = new ConnectionProfile { Host = "desktop.invalid", CredentialId = Guid.NewGuid() };
        var library = new LibrarySnapshot();
        Assert.False(SessionRecovery.MatchesDestination(profile, null, library));
        foreach (var changed in new[]
        {
            profile with { Host = "new.invalid" },
            profile with { Port = 3390 },
            profile with { CredentialId = null },
            profile with { CertificatePolicy = RdpCertificatePolicy.Interactive },
            profile with { AdminSession = true },
            profile with { GatewayId = Guid.NewGuid() }
        })
        {
            library.Connections = [changed];
            Assert.False(SessionRecovery.MatchesDestination(profile, null, library));
        }
        library.Connections = [profile with { FriendlyName = "Office", Favorite = true }];
        Assert.True(SessionRecovery.MatchesDestination(profile, null, library));
    }

    [Fact]
    public void StaleWindowCannotReuseAChangedOrDeletedGateway()
    {
        var gateway = new GatewayProfile { Host = "gateway.invalid", CredentialId = Guid.NewGuid() };
        var profile = new ConnectionProfile { Host = "desktop.invalid", GatewayId = gateway.Id };
        var library = new LibrarySnapshot { Connections = [profile.DeepClone()], Gateways = [gateway with { }] };
        Assert.True(SessionRecovery.MatchesDestination(profile, gateway, library));
        library.Gateways[0].Host = "other.invalid";
        Assert.False(SessionRecovery.MatchesDestination(profile, gateway, library));
        library.Gateways[0] = gateway with { CredentialId = Guid.NewGuid() };
        Assert.False(SessionRecovery.MatchesDestination(profile, gateway, library));
        library.Gateways.Clear();
        Assert.False(SessionRecovery.MatchesDestination(profile, gateway, library));
        Assert.False(SessionRecovery.MatchesDestination(profile, null, library));
    }

    [Fact]
    public void AccountChangesInvalidateDirectAndGatewayPreviewsOnlyOnce()
    {
        var id = Guid.NewGuid();
        var gateway = new GatewayProfile { CredentialId = id };
        var direct = new ConnectionProfile { CredentialId = id };
        var indirect = new ConnectionProfile { GatewayId = gateway.Id };
        var both = new ConnectionProfile { CredentialId = id, GatewayId = gateway.Id };
        var other = new ConnectionProfile { CredentialId = Guid.NewGuid(), GatewayId = Guid.NewGuid() };
        var library = new LibrarySnapshot { Connections = [direct, indirect, both, other], Gateways = [gateway] };
        Assert.Equal(new[] { direct.Id, indirect.Id, both.Id }, SessionRecovery.ConnectionsUsingCredential(library, id));
        Assert.Empty(SessionRecovery.ConnectionsUsingCredential(library, Guid.NewGuid()));
    }

    [Fact]
    public void AccountPolicyAndPasswordExpiryDoNotRecommendRepeatedSignIn()
    {
        Assert.Contains("Use different credentials", RdpFailureDescriptions.DescribeLogonError(0));
        Assert.Contains("password must be changed", RdpFailureDescriptions.DescribeLogonError(1));
        Assert.Contains("policy", RdpFailureDescriptions.DescribeLogonError(unchecked((int)0xC000006E)));
        Assert.DoesNotContain("password", RdpFailureDescriptions.DescribeLogonError(123456));
    }
}
