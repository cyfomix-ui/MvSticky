using System;

namespace MvSticky.Models;

public sealed class BrowserExtensionRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
    public string ExtensionId { get; set; } = string.Empty;
    public string WebViewFolderPath { get; set; } = string.Empty;
    public DateTime InstalledAt { get; set; } = DateTime.Now;
}
