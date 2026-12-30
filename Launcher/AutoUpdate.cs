namespace Launcher
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading.Tasks;
    using Newtonsoft.Json.Linq;

    public static class AutoUpdate
    {
        public const string TokenFileName = "GITHUB_TOKEN";

        // The supplied build ships without an update repository.
        private const string Repository = "";
        public const bool IsPublic = false;
        private const string ReleaseAssetName = "GameHelper.zip";

        private static readonly HttpClient Client = new();
        private static string version_file_name = "VERSION.txt";
        private static string self_exe_name = AppDomain.CurrentDomain.FriendlyName;

        public static bool HasUpdateSource => Repository.Length > 0;

        public static async Task<(bool, string)> IsNewVersionFoundAsync(string gameHelperDir, string token)
        {
            var versionFile = Path.Combine(gameHelperDir, version_file_name);
            if (!File.Exists(versionFile))
            {
                Console.WriteLine($"{versionFile} is missing, skipping upgrade process.");
                return (false, string.Empty);
            }

            var currentVersion = File.ReadAllText(versionFile).Trim();
            try
            {
                using var request = CreateRequest(
                    $"https://api.github.com/repos/{Repository}/releases/latest", token, "application/vnd.github+json");
                using var response = await Client.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}. " +
                        "Is the token in " + TokenFileName + " valid and allowed to read " + Repository + "?");
                    return (false, string.Empty);
                }

                var release = JObject.Parse(await response.Content.ReadAsStringAsync());
                var latest = (string)release["tag_name"];
                if (latest == currentVersion)
                {
                    return (false, string.Empty);
                }

                foreach (var asset in (IEnumerable<JToken>)release["assets"])
                {
                    if ((string)asset["name"] == ReleaseAssetName)
                    {
                        Console.WriteLine($"Installed version: {currentVersion}, latest release: {latest}.");
                        return (true, (string)asset["url"]);
                    }
                }

                Console.WriteLine($"Release {latest} has no {ReleaseAssetName}, skipping upgrade process.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Failed to determine IsNewVersionFound due to " + ex.Message);
            }

            return (false, string.Empty);
        }

        public static async Task<bool> UpgradeGameHelper(string gameHelperDir, string downloadUrl, string token)
        {
            var releaseFile = Path.Combine(gameHelperDir, "release.zip");
            Console.WriteLine($"Downloading new version from: {downloadUrl}");
            try
            {
                using var request = CreateRequest(downloadUrl, token, "application/octet-stream");
                using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                using var fs = new FileStream(releaseFile, FileMode.Create);
                await response.Content.CopyToAsync(fs);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Failed to download the new version due to " + ex.Message);
                return false;
            }

            var launcher = Path.Combine(gameHelperDir, self_exe_name + ".exe");
            Process.Start("powershell.exe", $"Start-sleep -Seconds 3; " +
                $"Expand-Archive -Force '{releaseFile}' '{gameHelperDir}'; " +
                $"Remove-Item -Force '{releaseFile}'; " +
                $"& '{launcher}' -Force");
            return true;
        }

        private static HttpRequestMessage CreateRequest(string url, string token, string accept)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("GameHelper-Launcher");
            request.Headers.Accept.ParseAdd(accept);
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            return request;
        }
    }
}
