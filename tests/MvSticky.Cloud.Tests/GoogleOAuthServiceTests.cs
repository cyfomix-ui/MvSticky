using System.Net;
using System.Text.RegularExpressions;
using MvSticky.Cloud;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class GoogleOAuthServiceTests
{
    [Fact]
    public void SuccessfulTokenJsonIsParsed()
    {
        var token = GoogleOAuthService.ParseToken("{\"access_token\":\"a\",\"refresh_token\":\"r\",\"expires_in\":3600}", null);
        Assert.Equal("a", token.AccessToken);
        Assert.Equal("r", token.RefreshToken);
    }

    [Theory]
    [InlineData("invalid_grant", "Bad Request")]
    [InlineData("invalid_client", "The OAuth client was not found.")]
    [InlineData("invalid_request", null)]
    public void OAuthJsonErrorsAreParsed(string error, string? description)
    {
        var body = description is null
            ? $"{{\"error\":\"{error}\"}}"
            : $"{{\"error\":\"{error}\",\"error_description\":\"{description}\"}}";
        var parsed = GoogleOAuthDiagnostics.ParseError(body);
        Assert.Equal(error, parsed.Error);
        Assert.Equal(description ?? string.Empty, parsed.Description);
    }

    [Fact]
    public void NonJsonResponseIsSafelyLimited()
    {
        var parsed = GoogleOAuthDiagnostics.ParseError(new string('x', 5000));
        Assert.True(parsed.SafeBody.Length <= 2001);
    }

    [Fact]
    public void SensitiveJsonValuesAreMasked()
    {
        var parsed = GoogleOAuthDiagnostics.ParseError("{\"error\":\"invalid_grant\",\"access_token\":\"secretA\",\"code\":\"secretB\",\"client_secret\":\"secretC\"}");
        Assert.DoesNotContain("secretA", parsed.SafeBody);
        Assert.DoesNotContain("secretB", parsed.SafeBody);
        Assert.DoesNotContain("secretC", parsed.SafeBody);
        Assert.Contains("***", parsed.SafeBody);
    }

    [Fact]
    public void ExceptionContainsStatusAndApplicationCode()
    {
        var ex = GoogleOAuthDiagnostics.CreateException(
            "Google OAuthトークンの取得",
            "CLOUD_GOOGLE_TOKEN_EXCHANGE_FAILED",
            HttpStatusCode.BadRequest,
            "Bad Request",
            "{\"error\":\"invalid_grant\"}");
        Assert.Contains("HTTP 400 Bad Request", ex.Message);
        Assert.Contains("CLOUD_GOOGLE_TOKEN_EXCHANGE_FAILED", ex.Message);
    }

    [Fact]
    public void VerifierMeetsRfc7636Requirements()
    {
        var verifier = GoogleOAuthService.CreateCodeVerifier();
        Assert.InRange(verifier.Length, 43, 128);
        Assert.Matches(new Regex("^[A-Za-z0-9._~-]+$"), verifier);
    }

    [Fact]
    public void ChallengeIsBase64UrlWithoutPadding()
    {
        var challenge = GoogleOAuthService.CreateCodeChallenge(GoogleOAuthService.CreateCodeVerifier());
        Assert.Matches(new Regex("^[A-Za-z0-9_-]+$"), challenge);
        Assert.DoesNotContain("=", challenge);
    }

    [Fact]
    public async Task TokenContentUsesExactlyTheSameRedirectUri()
    {
        const string redirectUri = "http://127.0.0.1:54321/";
        using var content = GoogleOAuthService.CreateAuthorizationCodeContent(
            "authorization-code", GoogleOAuthService.CreateCodeVerifier(), redirectUri,
            "000000000000-test.apps.googleusercontent.com", "test-secret-value");
        var form = await content.ReadAsStringAsync();
        Assert.Contains("redirect_uri=" + Uri.EscapeDataString(redirectUri), form);
        Assert.Contains("grant_type=authorization_code", form);
        Assert.Contains("client_secret=test-secret-value", form);
    }

    [Fact]
    public void StateMismatchStopsBeforeTokenExchange()
    {
        Assert.Throws<InvalidOperationException>(() => GoogleOAuthService.ValidateState("expected", "different"));
    }

    [Fact]
    public void InvalidGrantDeletesStoredTokenButServerErrorDoesNot()
    {
        var invalidGrant = GoogleOAuthDiagnostics.CreateException("refresh", "x", HttpStatusCode.BadRequest, "Bad Request", "{\"error\":\"invalid_grant\"}");
        var serverError = GoogleOAuthDiagnostics.CreateException("refresh", "x", HttpStatusCode.InternalServerError, "Error", "{\"error\":\"server_error\"}");
        Assert.True(GoogleOAuthDiagnostics.ShouldDeleteStoredToken(invalidGrant));
        Assert.False(GoogleOAuthDiagnostics.ShouldDeleteStoredToken(serverError));
    }


    [Fact]
    public async Task RefreshContentContainsClientSecret()
    {
        using var content = GoogleOAuthService.CreateRefreshTokenContent(
            "refresh-token", "000000000000-test.apps.googleusercontent.com", "test-secret-value");
        var form = await content.ReadAsStringAsync();
        Assert.Contains("client_secret=test-secret-value", form);
        Assert.Contains("refresh_token=refresh-token", form);
        Assert.Contains("grant_type=refresh_token", form);
    }

    [Fact]
    public void AuthorizationUrlDoesNotContainClientSecret()
    {
        var url = GoogleOAuthService.BuildAuthorizationUrl(
            "http://127.0.0.1:54321/", "state", "challenge");
        Assert.DoesNotContain("client_secret", url, StringComparison.OrdinalIgnoreCase);
    }
}
