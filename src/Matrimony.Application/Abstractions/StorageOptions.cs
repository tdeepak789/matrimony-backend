namespace Matrimony.Application.Abstractions;

public enum StorageProvider
{
    Local,
    AzureBlob
}

/// <summary>Bound from the <c>Storage</c> configuration section.</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; set; } = StorageProvider.Local;

    /// <summary>Root folder for the Local provider. Relative paths resolve against the content root.</summary>
    public string LocalRootPath { get; set; } = "App_Data/files";

    /// <summary>Connection string for the AzureBlob provider. Supply through secrets or environment variables only.</summary>
    public string? AzureConnectionString { get; set; }

    public string AzureContainer { get; set; } = "photos";
}
