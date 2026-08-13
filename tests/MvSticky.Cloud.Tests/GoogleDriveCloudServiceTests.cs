using System.Net;
using System.Net.Http;
using System.Text;
using MvSticky.Cloud;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class GoogleDriveCloudServiceTests
{
    [Fact]
    public async Task FilesListSuccessCompletesPreflight()
    {
        var handler = new SequenceHandler(_ => Json(HttpStatusCode.OK, "{\"files\":[]}"));
        var service = CreateService(handler);
        await service.VerifyDriveAccessAsync("access-token", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
    }

    [Theory]
    [InlineData("accessNotConfigured", "CLOUD_GOOGLE_DRIVE_API_DISABLED")]
    [InlineData("serviceDisabled", "CLOUD_GOOGLE_DRIVE_API_DISABLED")]
    [InlineData("insufficientPermissions", "CLOUD_GOOGLE_DRIVE_SCOPE_INSUFFICIENT")]
    [InlineData("insufficientAuthenticationScopes", "CLOUD_GOOGLE_DRIVE_SCOPE_INSUFFICIENT")]
    [InlineData("insufficientFilePermissions", "CLOUD_GOOGLE_DRIVE_FILE_PERMISSION_DENIED")]
    [InlineData("notSupportedForAppDataFolderFiles", "CLOUD_GOOGLE_APPDATA_OPERATION_UNSUPPORTED")]
    [InlineData("storageQuotaExceeded", "CLOUD_GOOGLE_DRIVE_STORAGE_FULL")]
    [InlineData("unknownReason", "CLOUD_GOOGLE_DRIVE_FORBIDDEN")]
    public async Task PermanentForbiddenIsParsedAndNotRetried(string reason, string expectedCode)
    {
        var handler = new SequenceHandler(_ => DriveError(HttpStatusCode.Forbidden, reason, "diagnostic message"));
        var service = CreateService(handler);
        var ex = await Assert.ThrowsAsync<GoogleDriveApiException>(
            () => service.VerifyDriveAccessAsync("access-token", CancellationToken.None));
        Assert.Equal(expectedCode, ex.ApplicationErrorCode);
        Assert.Contains(reason, ex.Message);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task UnauthorizedIsReturnedWithoutRetry()
    {
        var handler = new SequenceHandler(_ => DriveError(HttpStatusCode.Unauthorized, "authError", "Unauthorized"));
        var service = CreateService(handler);
        var ex = await Assert.ThrowsAsync<GoogleDriveApiException>(
            () => service.VerifyDriveAccessAsync("access-token", CancellationToken.None));
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Equal(1, handler.CallCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public void RetryableStatusesAreRecognized(HttpStatusCode statusCode)
    {
        Assert.True(GoogleDriveCloudService.IsRetryable(statusCode, "{}"));
    }

    [Fact]
    public void RateLimitForbiddenIsRetryable()
    {
        Assert.True(GoogleDriveCloudService.IsRetryable(
            HttpStatusCode.Forbidden,
            DriveErrorBody("rateLimitExceeded", "Rate limit")));
    }

    [Fact]
    public void ApiDisabledForbiddenIsNotRetryable()
    {
        Assert.False(GoogleDriveCloudService.IsRetryable(
            HttpStatusCode.Forbidden,
            DriveErrorBody("accessNotConfigured", "API disabled")));
    }

    [Fact]
    public void NonJsonBodyIsLimited()
    {
        var parsed = GoogleDriveDiagnostics.ParseError(new string('x', 5000));
        Assert.True(parsed.SafeBody.Length <= 2001);
    }

    [Fact]
    public void SensitiveValuesAreMasked()
    {
        var body = "{\"error\":{\"code\":403,\"message\":\"denied\",\"access_token\":\"token-value\",\"client_secret\":\"secret-value\",\"errors\":[{\"reason\":\"forbidden\",\"message\":\"code=authorization-code\"}]}}";
        var parsed = GoogleDriveDiagnostics.ParseError(body);
        Assert.DoesNotContain("token-value", parsed.SafeBody);
        Assert.DoesNotContain("secret-value", parsed.SafeBody);
        Assert.DoesNotContain("authorization-code", parsed.SafeBody);
        Assert.Contains("***", parsed.SafeBody);
    }

    [Fact]
    public async Task RateLimitIsRetriedOnlyUpToLimit()
    {
        var handler = new SequenceHandler(_ => DriveError(HttpStatusCode.Forbidden, "rateLimitExceeded", "Rate limit"));
        var service = CreateService(handler);
        await Assert.ThrowsAsync<GoogleDriveApiException>(
            () => service.VerifyDriveAccessAsync("access-token", CancellationToken.None));
        Assert.Equal(4, handler.CallCount);
    }

    private static GoogleDriveCloudService CreateService(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        var oauth = new GoogleOAuthService(http, new GoogleTokenStore());
        return new GoogleDriveCloudService(http, oauth, static (_, _) => Task.CompletedTask);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage DriveError(HttpStatusCode status, string reason, string message) =>
        Json(status, DriveErrorBody(reason, message));

    private static string DriveErrorBody(string reason, string message) =>
        $"{{\"error\":{{\"code\":403,\"message\":\"{message}\",\"errors\":[{{\"reason\":\"{reason}\",\"message\":\"{message}\"}}]}}}}";

    private sealed class SequenceHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;
        internal SequenceHandler(Func<HttpRequestMessage, HttpResponseMessage> factory) => _factory = factory;
        internal int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_factory(request));
        }
    }
}
