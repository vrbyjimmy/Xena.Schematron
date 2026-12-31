using System.Formats.Tar;
using System.IO.Compression;

namespace Xena.Schematron.Tests.Official;

/// <summary>
/// The official sources the acceptance tests run: repositories of the rule publishers at fixed commits (their unit tests and
/// examples) and example packages of docs.peppol.eu. Each is downloaded once into the local cache folder
/// (<c>XENA_SCHEMATRON_SOURCES</c> names another folder; else <c>QT3_CACHE</c>, the cache folder of the build, holds it).
/// </summary>
internal static class OfficialSources
{
    /// <summary>CEN/TC 434 EN 16931 rules (EUPL 1.2), tag validation-1.3.16.</summary>
    public static readonly Source Cen1316 = new("ConnectingEurope/eInvoicing-EN16931", "b6c9e06a59812fb1a83585da40923b3678a649ad");

    /// <summary>CEN/TC 434 EN 16931 rules, tag validation-1.3.17.</summary>
    public static readonly Source Cen1317 = new("ConnectingEurope/eInvoicing-EN16931", "6e35e0ab8b09eb183f7d84b282e24ef95f9f5715");

    /// <summary>Peppol BIS Billing 3, tag 3.0.22.</summary>
    public static readonly Source Billing3022 = new("OpenPEPPOL/peppol-bis-invoice-3", "3.0.22");

    /// <summary>Peppol BIS Billing 3, tag 3.1.0.</summary>
    public static readonly Source Billing310 = new("OpenPEPPOL/peppol-bis-invoice-3", "35f81dfd97a01043af84e4c546686fd6ff824877");

    /// <summary>Peppol BIS Self-Billing of the November 2026 release (branch fix/selfbilling-mandatory-date-2027-02-22).</summary>
    public static readonly Source SelfBilling310 = new("OpenPEPPOL/peppol-bis-invoice-3", "b47dcf8c3c70aadfff1743bc0874c9d8fe21098b");

    /// <summary>Peppol BIS 3 post-award (upgrade-3).</summary>
    public static readonly Source PostAward = new("OpenPEPPOL/poacc-upgrade-3", "08e0408427c858f7bebc372ea92f34252f799ce9");

    /// <summary>Peppol Logistics.</summary>
    public static readonly Source Logistics = new("OpenPEPPOL/logistics-bis", "2faefb9506e691bf32299e2cd91ff790919c696b");

    private static readonly SemaphoreSlim Lock = new(1, 1);

    /// <summary>The folder of the cache.</summary>
    public static string CacheFolder => Environment.GetEnvironmentVariable("XENA_SCHEMATRON_SOURCES") is { Length: > 0 } dir
        ? dir
        : Environment.GetEnvironmentVariable("QT3_CACHE") is { Length: > 0 } shared
        ? Path.Combine(shared, "xena-schematron")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "xena-schematron");

    /// <summary>The folder of a repository at its commit, downloaded first if need be.</summary>
    public static async Task<string> GetAsync(Source source)
    {
        var dir = Path.Combine(CacheFolder, source.Repository.Replace('/', '_') + "-" + source.Reference);
        return await DownloadOnceAsync(dir, async temp =>
        {
            using var client = NewClient();
            using var response = await client.GetAsync($"https://codeload.github.com/{source.Repository}/tar.gz/{source.Reference}", HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var gzip = new GZipStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
            await TarFile.ExtractToDirectoryAsync(gzip, temp, overwriteFiles: false);

            // the archive holds one folder <repository>-<commit>
            return Directory.GetDirectories(temp).Single();
        });
    }

    /// <summary>The folder of a zip of docs.peppol.eu (as <c>pracc/files/Examples.zip</c>), downloaded first if need be.</summary>
    public static async Task<string> GetZipAsync(string path)
    {
        var dir = Path.Combine(CacheFolder, "docs.peppol.eu-" + path.Replace('/', '_'));
        return await DownloadOnceAsync(dir, async temp =>
        {
            using var client = NewClient();
            var bytes = await client.GetByteArrayAsync("https://docs.peppol.eu/" + path);
            using var zip = new ZipArchive(new MemoryStream(bytes));
            zip.ExtractToDirectory(temp);
            return temp;
        });
    }

    private static HttpClient NewClient()
    {
        return new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
    }

    private static async Task<string> DownloadOnceAsync(string dir, Func<string, Task<string>> download)
    {
        await Lock.WaitAsync();
        try
        {
            if (!Directory.Exists(dir))
            {
                var temp = dir + ".tmp-" + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(temp);
                try
                {
                    var folder = await download(temp);
                    Directory.Move(folder, dir);
                }
                finally
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
            }

            return dir;
        }
        finally
        {
            Lock.Release();
        }
    }

    /// <summary>A repository at a commit or tag.</summary>
    public sealed record Source(string Repository, string Reference);
}
