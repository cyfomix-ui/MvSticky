using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace MvSticky.Services;

public static class BrowserExtensionRuntimeService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HashSet<string> AttemptedFolders = new(StringComparer.OrdinalIgnoreCase);
    private static readonly BrowserExtensionStore Store = new();
    private static bool _profilePreparationCompleted;

    public static string LastStatus { get; private set; } = string.Empty;

    public static void ResetInstallAttemptCache()
    {
        lock (AttemptedFolders)
        {
            AttemptedFolders.Clear();
            _profilePreparationCompleted = false;
        }
    }

    public static async Task<int> EnsureSavedExtensionsInstalledAsync(CoreWebView2Profile? profile)
    {
        if (profile is null)
        {
            LastStatus = "WebView2 Profile is null.";
            return 0;
        }

        lock (AttemptedFolders)
        {
            if (_profilePreparationCompleted)
            {
                return 0;
            }
        }

        var records = Store.Load();
        if (records.Count == 0)
        {
            LastStatus = "保存済み拡張機能はありません。";
            lock (AttemptedFolders) _profilePreparationCompleted = true;
            return 0;
        }

        var method = profile.GetType().GetMethod("AddBrowserExtensionAsync", new[] { typeof(string) });
        if (method is null)
        {
            LastStatus = "現在のWebView2 SDK/Runtimeでは AddBrowserExtensionAsync が見つかりません。";
            return 0;
        }

        await Gate.WaitAsync();
        try
        {
            lock (AttemptedFolders)
            {
                if (_profilePreparationCompleted) return 0;
            }

            var installed = 0;
            var skipped = 0;
            var failed = 0;

            foreach (var record in records)
            {
                var folder = record.FolderPath;
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder) || !File.Exists(Path.Combine(folder, "manifest.json")))
                {
                    failed++;
                    continue;
                }

                lock (AttemptedFolders)
                {
                    if (AttemptedFolders.Contains(folder))
                    {
                        skipped++;
                        continue;
                    }

                    AttemptedFolders.Add(folder);
                }

                try
                {
                    var result = method.Invoke(profile, new object[] { folder });
                    if (result is Task task)
                    {
                        await task;
                    }
                    installed++;
                }
                catch (Exception ex)
                {
                    var message = Unwrap(ex).Message;
                    if (LooksLikeAlreadyInstalled(message))
                    {
                        skipped++;
                    }
                    else
                    {
                        failed++;
                    }
                }
            }

            LastStatus = $"保存済み拡張機能の再適用: Install/確認 {installed}件, skip {skipped}件, failed {failed}件";
            lock (AttemptedFolders) _profilePreparationCompleted = true;
            return installed;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static bool LooksLikeAlreadyInstalled(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        return message.Contains("already", StringComparison.OrdinalIgnoreCase)
            || message.Contains("exist", StringComparison.OrdinalIgnoreCase)
            || message.Contains("installed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("既に", StringComparison.OrdinalIgnoreCase)
            || message.Contains("存在", StringComparison.OrdinalIgnoreCase)
            || message.Contains("インストール", StringComparison.OrdinalIgnoreCase);
    }

    private static Exception Unwrap(Exception ex)
    {
        return ex is TargetInvocationException tie && tie.InnerException is not null ? tie.InnerException : ex;
    }
}
