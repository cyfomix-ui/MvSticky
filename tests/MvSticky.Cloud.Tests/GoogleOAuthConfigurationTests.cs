using MvSticky.Cloud;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class GoogleOAuthConfigurationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" value.apps.googleusercontent.com")]
    [InlineData("value.apps.googleusercontent.com ")]
    [InlineData("value\n.apps.googleusercontent.com")]
    [InlineData("not-a-google-client.example.com")]
    [InlineData("YOUR_DESKTOP_CLIENT_ID.apps.googleusercontent.com")]
    [InlineData("PLACEHOLDER.apps.googleusercontent.com")]
    public void Invalid_client_ids_are_rejected(string? value)
        => Assert.False(GoogleOAuthConfiguration.IsValidDesktopClientId(value));

    [Fact]
    public void Form_valid_test_client_id_is_accepted()
        => Assert.True(GoogleOAuthConfiguration.IsValidDesktopClientId("000000000000-test-desktop-client.apps.googleusercontent.com"));


    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" secret-value")]
    [InlineData("secret-value ")]
    [InlineData("secret\nvalue")]
    [InlineData("YOUR_SECRET")]
    [InlineData("PLACEHOLDER_SECRET")]
    public void Invalid_client_secrets_are_rejected(string? value)
        => Assert.False(GoogleOAuthConfiguration.IsValidDesktopClientSecret(value));

    [Fact]
    public void Form_valid_test_client_secret_is_accepted()
        => Assert.True(GoogleOAuthConfiguration.IsValidDesktopClientSecret("test_secret-value~123"));
}
