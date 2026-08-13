using System.Text;
using MvSticky.Cloud;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class GmailDraftServiceTests
{
    [Fact]
    public void GmailComposeScopeIsOnlyInGmailScopeSet()
    {
        Assert.DoesNotContain(GoogleOAuthConfiguration.GmailComposeScope, GoogleOAuthConfiguration.Scopes);
        Assert.Contains(GoogleOAuthConfiguration.GmailComposeScope, GoogleOAuthConfiguration.GmailComposeScopes);
    }

    [Fact]
    public void StoredScopeDetectionRequiresExactScope()
    {
        var token = new GoogleTokenRecord { GrantedScopes = "openid email https://www.googleapis.com/auth/gmail.compose" };
        Assert.True(GoogleOAuthService.RecordHasScope(token, GoogleOAuthConfiguration.GmailComposeScope));
        Assert.False(GoogleOAuthService.RecordHasScope(token, "https://www.googleapis.com/auth/gmail.modify"));
    }

    [Fact]
    public void VisualDraftContainsInlinePngMimePart()
    {
        var raw = GmailDraftService.BuildRawMessage("題名", "本文", new byte[] { 1, 2, 3, 4 });
        Assert.Contains("multipart/related", raw);
        Assert.Contains("Content-ID: <mvsticky-note>", raw);
        Assert.Contains("Content-Disposition: inline", raw);
        Assert.Contains("image/png", raw);
        Assert.DoesNotContain("drafts.send", raw);
    }

    [Fact]
    public void PlainDraftIsTextOnly()
    {
        var raw = GmailDraftService.BuildRawMessage("Subject", "Body", null);
        Assert.Contains("Content-Type: text/plain", raw);
        Assert.DoesNotContain("image/png", raw);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes("Body")), raw.Replace("\r\n", string.Empty));
    }
}
