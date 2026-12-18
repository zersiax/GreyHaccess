using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GreyHaccessInstaller
{
    /// <summary>
    /// Downloads the official MelonLoader release and checks its SHA-256.
    /// </summary>
    internal sealed class Downloader : IDisposable
    {
        private readonly HttpClient _client;

        internal Downloader()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            _client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            _client.DefaultRequestHeaders.UserAgent.ParseAdd("GreyHaccess-Installer");
        }

        /// <summary>
        /// Downloads MelonLoader to the path, reporting progress in percent, and throws unless the file matches the expected SHA-256.
        /// </summary>
        internal async Task DownloadMelonLoader(string path, IProgress<int> progress, CancellationToken token)
        {
            using (var response = await _client.GetAsync(InstallEngine.MelonLoaderUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                    throw new IOException("GitHub did not provide MelonLoader (" + (int)response.StatusCode + "). Check your internet connection and try again.");
                long? length = response.Content.Headers.ContentLength;
                if (length > InstallEngine.MaximumDownload) throw new InvalidDataException("The MelonLoader download is larger than expected.");
                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[65536];
                    long total = 0;
                    int count, lastPercent = -1;
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) != 0)
                    {
                        total += count;
                        if (total > InstallEngine.MaximumDownload) throw new InvalidDataException("The MelonLoader download is larger than expected.");
                        await output.WriteAsync(buffer, 0, count, token).ConfigureAwait(false);
                        if (length > 0)
                        {
                            int percent = (int)(total * 100 / length.Value);
                            if (percent != lastPercent) progress?.Report(percent);
                            lastPercent = percent;
                        }
                    }
                    if (length.HasValue && total != length.Value) throw new IOException("The MelonLoader download is incomplete. Try again.");
                }
            }
            token.ThrowIfCancellationRequested();
            InstallEngine.VerifyMelonLoader(path);
        }

        public void Dispose() => _client.Dispose();
    }
}
