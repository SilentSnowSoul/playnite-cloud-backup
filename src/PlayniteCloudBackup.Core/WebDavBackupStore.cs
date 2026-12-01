using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace PlayniteCloudBackup.Core
{
    /// HttpClient-based WebDAV store; the remote is a flat zip list under baseUrl/remoteDir/.
    public sealed class WebDavBackupStore : IBackupStore
    {
        private static readonly XNamespace Dav = "DAV:";
        private readonly HttpClient client;
        private readonly string rootUrl;

        public WebDavBackupStore(string baseUrl, string remoteDir, string username, string password)
        {
            var handler = new HttpClientHandler
            {
                PreAuthenticate = true,
                Credentials = new NetworkCredential(username ?? "", password ?? "")
            };
            client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(10) };
            if (!string.IsNullOrEmpty(username))
            {
                var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(username + ":" + password));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
            }

            rootUrl = baseUrl.TrimEnd('/') + "/" + (remoteDir ?? "").Trim('/') + "/";
        }

        public async Task<IReadOnlyList<CloudBackupEntry>> ListAsync(CancellationToken ct = default)
        {
            var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), rootUrl);
            request.Headers.Add("Depth", "1");
            var response = await client.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new List<CloudBackupEntry>();
            }

            await EnsureSuccess(response, "PROPFIND");
            var xml = await response.Content.ReadAsStringAsync();
            return ParsePropfind(xml);
        }

        public async Task UploadAsync(string name, string filePath, CancellationToken ct = default)
        {
            await EnsureDirectory(ct);
            var response = await client.PutAsync(rootUrl + Uri.EscapeDataString(name), new StreamContent(File.OpenRead(filePath)), ct);
            await EnsureSuccess(response, "PUT " + name);
        }

        public async Task DownloadAsync(string name, string destinationPath, CancellationToken ct = default)
        {
            var response = await client.GetAsync(rootUrl + Uri.EscapeDataString(name), HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureSuccess(response, "GET " + name);
            using (var src = await response.Content.ReadAsStreamAsync())
            using (var dst = File.Create(destinationPath))
            {
                await src.CopyToAsync(dst, 81920, ct);
            }
        }

        public async Task DeleteAsync(string name, CancellationToken ct = default)
        {
            var response = await client.DeleteAsync(rootUrl + Uri.EscapeDataString(name), ct);
            await EnsureSuccess(response, "DELETE " + name);
        }

        private async Task EnsureDirectory(CancellationToken ct)
        {
            var request = new HttpRequestMessage(new HttpMethod("MKCOL"), rootUrl);
            var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.MethodNotAllowed)
            {
                throw new HttpRequestException("MKCOL failed: " + (int)response.StatusCode);
            }
        }

        private static async Task EnsureSuccess(HttpResponseMessage response, string operation)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException(operation + " failed: " + (int)response.StatusCode + " " + body);
            }
        }

        public static List<CloudBackupEntry> ParsePropfind(string xml)
        {
            var result = new List<CloudBackupEntry>();
            var doc = XDocument.Parse(xml);
            foreach (var response in doc.Descendants(Dav + "response"))
            {
                var href = response.Element(Dav + "href")?.Value ?? "";
                if (string.IsNullOrEmpty(href) || href.EndsWith("/"))
                {
                    continue;
                }

                var name = WebUtility.UrlDecode(href.Split('/').Last());
                var modified = DateTime.TryParse(
                    response.Element(Dav + "propstat")?.Element(Dav + "prop")?.Element(Dav + "getlastmodified")?.Value,
                    CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                    out var lastModified)
                    ? lastModified
                    : DateTime.MinValue;
                long.TryParse(
                    response.Element(Dav + "propstat")?.Element(Dav + "prop")?.Element(Dav + "getcontentlength")?.Value,
                    out var size);
                result.Add(new CloudBackupEntry { Name = name, Size = size, LastModifiedUtc = lastModified });
            }

            return result;
        }
    }
}
