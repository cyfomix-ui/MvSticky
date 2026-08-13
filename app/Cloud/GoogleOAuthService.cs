using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Cloud;

internal sealed class GoogleOAuthService
{
    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly HttpClient _http;
    private readonly GoogleTokenStore _store;
    private GoogleTokenRecord? _record;

    public GoogleOAuthService() : this(SharedHttpClient, new GoogleTokenStore()) { }

    internal GoogleOAuthService(HttpClient httpClient, GoogleTokenStore tokenStore)
    {
        _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _store = tokenStore ?? throw new ArgumentNullException(nameof(tokenStore));
    }

    public bool IsAuthenticated => (_record ??= _store.Load()) is { RefreshToken.Length: > 0 };

    public bool HasScope(string scope)
    {
        _record ??= _store.Load();
        return _record is not null && RecordHasScope(_record, scope);
    }

    internal static bool RecordHasScope(GoogleTokenRecord record, string scope)
    {
        if (record is null || string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(record.GrantedScopes)) return false;
        foreach (var granted in record.GrantedScopes.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(granted, scope, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public async Task<GoogleTokenRecord> GetValidTokenAsync(bool interactive, CancellationToken cancellationToken)
    {
        _record ??= _store.Load();
        if (_record is not null && !string.IsNullOrWhiteSpace(_record.AccessToken) && _record.ExpiresAtUtc > DateTime.UtcNow.AddMinutes(2)) return _record;
        if (_record is not null && !string.IsNullOrWhiteSpace(_record.RefreshToken))
        {
            try
            {
                return await RefreshAsync(_record, cancellationToken).ConfigureAwait(false);
            }
            catch (GoogleOAuthException ex) when (interactive && GoogleOAuthDiagnostics.ShouldDeleteStoredToken(ex))
            {
                // invalid_grantだけは保存済み認証を破棄し、明示的操作中なら再ログインへ進む。
            }
        }
        if (!interactive) throw new InvalidOperationException("Googleへのログインが必要です。");
        return await AuthenticateAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<GoogleTokenRecord> AuthenticateAsync(CancellationToken cancellationToken) => AuthenticateAsync(cancellationToken, false);

    public Task<GoogleTokenRecord> AuthenticateAsync(CancellationToken cancellationToken, bool forceAccountSelection) =>
        AuthenticateWithScopesAsync(cancellationToken, forceAccountSelection, GoogleOAuthConfiguration.Scopes, null, null);

    public async Task<GoogleTokenRecord> AuthenticateForGmailAsync(CancellationToken cancellationToken)
    {
        _record ??= _store.Load();
        var expectedAccountId = _record?.AccountId;
        var expectedAccountEmail = _record?.AccountEmail;
        return await AuthenticateWithScopesAsync(
            cancellationToken,
            forceAccountSelection: false,
            GoogleOAuthConfiguration.GmailComposeScopes,
            expectedAccountId,
            expectedAccountEmail).ConfigureAwait(false);
    }

    private async Task<GoogleTokenRecord> AuthenticateWithScopesAsync(
        CancellationToken cancellationToken,
        bool forceAccountSelection,
        IReadOnlyList<string> scopes,
        string? expectedAccountId,
        string? expectedAccountEmail)
    {
        EnsureOfficialCloudConfiguration();

        var state = CreateState();
        var verifier = CreateCodeVerifier();
        var challenge = CreateCodeChallenge(verifier);
        var port = GetFreePort();
        // 認可要求とトークン交換の双方へ、同じインスタンスの文字列を渡す。
        var redirectUri = $"http://127.0.0.1:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(redirectUri);
        listener.Start();

        var authUrl = BuildAuthorizationUrl(
            redirectUri,
            state,
            challenge,
            forceAccountSelection,
            scopes,
            string.IsNullOrWhiteSpace(expectedAccountEmail) ? null : expectedAccountEmail);
        Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        HttpListenerContext context;
        try
        {
            context = await listener.GetContextAsync().WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            // GetContext失敗時も待受を残さない。
            if (timeout.IsCancellationRequested && listener.IsListening) listener.Stop();
        }

        var query = context.Request.QueryString;
        await WriteBrowserResponseAsync(context, timeout.Token).ConfigureAwait(false);
        if (listener.IsListening) listener.Stop();

        var oauthError = query["error"];
        if (!string.IsNullOrWhiteSpace(oauthError))
        {
            if (string.Equals(oauthError, "access_denied", StringComparison.OrdinalIgnoreCase))
                throw new OperationCanceledException("Googleログインまたはアクセス許可がキャンセルされました。");
            throw new InvalidOperationException($"Google認証に失敗しました。Google error: {oauthError}");
        }
        ValidateState(state, query["state"]);

        var code = query["code"];
        if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("Googleから認可コードを受信できませんでした。");

        using var tokenResponse = await _http.PostAsync(
            GoogleOAuthConfiguration.TokenEndpoint,
            CreateAuthorizationCodeContent(code, verifier, redirectUri),
            cancellationToken).ConfigureAwait(false);
        var json = await tokenResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            throw GoogleOAuthDiagnostics.CreateException(
                "Google OAuthトークンの取得",
                "CLOUD_GOOGLE_TOKEN_EXCHANGE_FAILED",
                tokenResponse.StatusCode,
                tokenResponse.ReasonPhrase,
                json);
        }

        var requestedScopes = string.Join(" ", scopes);
        var authenticated = ParseToken(json, null, requestedScopes);
        var profile = await ReadProfileAsync(authenticated.AccessToken, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(expectedAccountId) && !string.IsNullOrWhiteSpace(profile.AccountId) &&
            !string.Equals(expectedAccountId, profile.AccountId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Drive管理で使用中のGoogleアカウントと異なるアカウントが選択されました。同じアカウントでGmail権限を許可してください。");
        }
        if (string.IsNullOrWhiteSpace(expectedAccountId) && !string.IsNullOrWhiteSpace(expectedAccountEmail) && !string.IsNullOrWhiteSpace(profile.Email) &&
            !string.Equals(expectedAccountEmail, profile.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Drive管理で使用中のGoogleアカウントと異なるアカウントが選択されました。同じアカウントでGmail権限を許可してください。");
        }

        authenticated.AccountId = profile.AccountId;
        authenticated.AccountEmail = profile.Email;
        authenticated.AccountName = profile.DisplayName;
        authenticated.AccountPictureUrl = profile.PictureUrl;
        _record = authenticated;
        _store.Save(_record);
        new GoogleAccountProfileStore().Remember(profile);
        return _record;
    }

    public async Task<CloudAccountProfile> GetAccountProfileAsync(CancellationToken cancellationToken)
    {
        var token = await GetValidTokenAsync(false, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(token.AccountId) || !string.IsNullOrWhiteSpace(token.AccountEmail) || !string.IsNullOrWhiteSpace(token.AccountPictureUrl))
        {
            return new CloudAccountProfile
            {
                AccountId = token.AccountId,
                Email = token.AccountEmail,
                DisplayName = token.AccountName,
                PictureUrl = token.AccountPictureUrl,
                LastUsedAtUtc = DateTime.UtcNow
            };
        }
        var profile = await ReadProfileAsync(token.AccessToken, cancellationToken).ConfigureAwait(false);
        token.AccountId = profile.AccountId;
        token.AccountEmail = profile.Email;
        token.AccountName = profile.DisplayName;
        token.AccountPictureUrl = profile.PictureUrl;
        _store.Save(token);
        new GoogleAccountProfileStore().Remember(profile);
        return profile;
    }

    public async Task<GoogleTokenRecord> ForceRefreshAsync(CancellationToken cancellationToken)
    {
        _record ??= _store.Load();
        if (_record is null || string.IsNullOrWhiteSpace(_record.RefreshToken))
            throw new InvalidOperationException("Googleへの再ログインが必要です。");
        return await RefreshAsync(_record, cancellationToken).ConfigureAwait(false);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken)
    {
        _record ??= _store.Load();
        var token = _record?.RefreshToken;
        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                await _http.PostAsync(
                    GoogleOAuthConfiguration.RevokeEndpoint,
                    new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token }),
                    cancellationToken).ConfigureAwait(false);
            }
            catch { }
        }
        _record = null;
        _store.Delete();
    }

    private async Task<GoogleTokenRecord> RefreshAsync(GoogleTokenRecord current, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync(
            GoogleOAuthConfiguration.TokenEndpoint,
            CreateRefreshTokenContent(current.RefreshToken),
            cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var exception = GoogleOAuthDiagnostics.CreateException(
                "Google OAuthトークンの更新",
                "CLOUD_GOOGLE_TOKEN_REFRESH_FAILED",
                response.StatusCode,
                response.ReasonPhrase,
                json);
            if (GoogleOAuthDiagnostics.ShouldDeleteStoredToken(exception))
            {
                _record = null;
                _store.Delete();
            }
            throw exception;
        }

        _record = ParseToken(json, current.RefreshToken, current.GrantedScopes);
        _record.AccountEmail = current.AccountEmail;
        _record.AccountId = current.AccountId;
        _record.AccountName = current.AccountName;
        _record.AccountPictureUrl = current.AccountPictureUrl;
        _store.Save(_record);
        return _record;
    }

    internal static string CreateCodeVerifier() => Base64Url(RandomNumberGenerator.GetBytes(64));
    internal static string CreateCodeChallenge(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    internal static string CreateState() => Base64Url(RandomNumberGenerator.GetBytes(32));

    internal static void ValidateState(string expected, string? actual)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new InvalidOperationException("OAuth stateの検証に失敗しました。トークン交換は実行していません。");
    }

    internal static string BuildAuthorizationUrl(string redirectUri, string state, string challenge) => BuildAuthorizationUrl(redirectUri, state, challenge, false);

    internal static string BuildAuthorizationUrl(string redirectUri, string state, string challenge, bool forceAccountSelection) =>
        BuildAuthorizationUrl(redirectUri, state, challenge, forceAccountSelection, GoogleOAuthConfiguration.Scopes, null);

    internal static string BuildAuthorizationUrl(
        string redirectUri,
        string state,
        string challenge,
        bool forceAccountSelection,
        IReadOnlyList<string> scopes,
        string? loginHint)
    {
        var values = new Dictionary<string, string>
        {
            ["client_id"] = GoogleOAuthConfiguration.ClientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = string.Join(" ", scopes),
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["access_type"] = "offline",
            ["prompt"] = forceAccountSelection ? "select_account consent" : "consent"
        };
        if (!string.IsNullOrWhiteSpace(loginHint)) values["login_hint"] = loginHint;
        return GoogleOAuthConfiguration.AuthorizationEndpoint + "?" + Form(values);
    }

    internal static FormUrlEncodedContent CreateAuthorizationCodeContent(string code, string verifier, string redirectUri) =>
        CreateAuthorizationCodeContent(code, verifier, redirectUri, GoogleOAuthConfiguration.ClientId, GoogleOAuthConfiguration.ClientSecret);

    internal static FormUrlEncodedContent CreateAuthorizationCodeContent(
        string code, string verifier, string redirectUri, string clientId, string clientSecret) =>
        new(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["redirect_uri"] = redirectUri,
            ["grant_type"] = "authorization_code"
        });

    internal static FormUrlEncodedContent CreateRefreshTokenContent(string refreshToken) =>
        CreateRefreshTokenContent(refreshToken, GoogleOAuthConfiguration.ClientId, GoogleOAuthConfiguration.ClientSecret);

    internal static FormUrlEncodedContent CreateRefreshTokenContent(string refreshToken, string clientId, string clientSecret) =>
        new(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["refresh_token"] = refreshToken,
            ["grant_type"] = "refresh_token"
        });

    private static void EnsureOfficialCloudConfiguration()
    {
        if (GoogleOAuthConfiguration.IsOfficialCloudBuild) return;
        if (GoogleOAuthBuildConfiguration.IsOfficialCloudBuild &&
            (!GoogleOAuthConfiguration.IsConfigured || !GoogleOAuthConfiguration.IsClientSecretConfigured))
        {
            throw new InvalidOperationException(
                "このMvStickyにはGoogle Drive接続設定が完全に組み込まれていません。公式Releaseを再インストールしてください。\n\nエラーコード: CLOUD_GOOGLE_CONFIGURATION_INCOMPLETE");
        }

        throw new InvalidOperationException(
            "CLOUD_GOOGLE_NOT_INCLUDED: このビルドではCloud転送を利用できません。Google Drive連携を含む公式Release版をご利用ください。");
    }

    internal static GoogleTokenRecord ParseToken(string json, string? fallbackRefresh) => ParseToken(json, fallbackRefresh, string.Empty);

    internal static GoogleTokenRecord ParseToken(string json, string? fallbackRefresh, string? fallbackScopes)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        return new GoogleTokenRecord
        {
            AccessToken = root.GetProperty("access_token").GetString() ?? string.Empty,
            RefreshToken = root.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() ?? string.Empty : fallbackRefresh ?? string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddSeconds(root.TryGetProperty("expires_in", out var expires) ? expires.GetInt32() : 3600),
            GrantedScopes = root.TryGetProperty("scope", out var scope) ? scope.GetString() ?? fallbackScopes ?? string.Empty : fallbackScopes ?? string.Empty
        };
    }

    private async Task<CloudAccountProfile> ReadProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, GoogleOAuthConfiguration.UserInfoEndpoint);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return new CloudAccountProfile { LastUsedAtUtc = DateTime.UtcNow };
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var root = doc.RootElement;
        return new CloudAccountProfile
        {
            AccountId = root.TryGetProperty("sub", out var sub) ? sub.GetString() ?? string.Empty : string.Empty,
            Email = root.TryGetProperty("email", out var email) ? email.GetString() ?? string.Empty : string.Empty,
            DisplayName = root.TryGetProperty("name", out var name) ? name.GetString() ?? string.Empty : string.Empty,
            PictureUrl = root.TryGetProperty("picture", out var picture) ? picture.GetString() ?? string.Empty : string.Empty,
            LastUsedAtUtc = DateTime.UtcNow
        };
    }

    private static async Task WriteBrowserResponseAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        const string responseText = "<html><body style='font-family:sans-serif;background:#18181c;color:#eee'><h2>MvSticky</h2><p>Googleから認証結果を受け取りました。<br>MvStickyで確認処理を続けています。このタブを閉じてMvStickyへ戻ってください。</p></body></html>";
        var responseBytes = Encoding.UTF8.GetBytes(responseText);
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = responseBytes.Length;
        await context.Response.OutputStream.WriteAsync(responseBytes, cancellationToken).ConfigureAwait(false);
        context.Response.Close();
    }

    private static int GetFreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string Form(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Join("&", System.Linq.Enumerable.Select(values, x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
