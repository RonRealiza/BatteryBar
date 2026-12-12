using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BatteryBar;

internal enum UpdateState { Idle, Checking, UpToDate, Available, UnsupportedWindows, Downloading, Installing, Failed }

/// <summary>Последний релиз на GitHub и его файлы (с контрольными суммами SHA-256, если GitHub их отдал).</summary>
internal sealed record UpdateInfo(Version Version, string PageUrl, string? SetupUrl, string? SetupSha256, string? PortableUrl, string? PortableSha256);

/// <summary>
/// Проверка и установка обновлений с GitHub Releases. Один запрос к открытому API GitHub, без аккаунта и без
/// отправки данных о пользователе. Обычная версия обновляется установщиком в тихом режиме, портативная —
/// заменой своего exe. Скачанный файл сверяется с контрольной суммой, которую публикует GitHub.
/// Если API исчерпало лимит запросов (он общий на внешний адрес), версию узнаём с обычной страницы релиза,
/// а суммы — из файла SHA256SUMS.txt рядом с установщиком.
/// </summary>
internal sealed class Updater
{
    private const string LatestReleaseApi = "https://api.github.com/repos/RonRealiza/BatteryBar/releases/latest";
    private const string LatestReleasePage = DeviceReport.RepoUrl + "/releases/latest";
    private const string SumsFile = "SHA256SUMS.txt";
    // Держать в соответствии с MinVersion в installer/BatteryBar.iss.
    internal const int MinimumSetupWindowsBuild = 19041;

    internal static bool CanInstallUpdate(bool portable, int windowsBuild) =>
        portable || windowsBuild >= MinimumSetupWindowsBuild;

    /// <summary>Версия запущенной программы (без номера сборки). Объявлена до Http: её использует User-Agent.</summary>
    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    private static readonly HttpClient Http = CreateClient();
    private readonly SynchronizationContext _ui;

    public Updater(SynchronizationContext ui) => _ui = ui;

    public UpdateState State { get; private set; } = UpdateState.Idle;
    public UpdateInfo? Available { get; private set; }
    public int Progress { get; private set; }
    public string? Error { get; private set; }

    /// <summary>Состояние изменилось. Вызывается в UI-потоке.</summary>
    public event Action? Changed;

    public bool IsBusy => State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    public async Task CheckAsync()
    {
        if (IsBusy) return;
        Set(UpdateState.Checking);
        try
        {
            var info = await Task.Run(FetchLatestOrWebAsync);
            Available = null;
            Log.Write($"update: current {Current}, latest {info.Version}");
            if (info.Version <= Current)
            {
                Set(UpdateState.UpToDate);
                return;
            }

            int windowsBuild = Environment.OSVersion.Version.Build;
            if (!CanInstallUpdate(Log.IsPortable, windowsBuild))
            {
                Log.Write($"update: setup requires Windows build {MinimumSetupWindowsBuild}; current build {windowsBuild}");
                Set(UpdateState.UnsupportedWindows);
                return;
            }

            Available = info;
            Set(UpdateState.Available);
        }
        catch (RateLimitException ex)
        {
            Log.Write($"update check: GitHub rate limit, resets at {ex.ResetsAt:HH:mm:ss}");
            Error = L.UpdateRateLimited(Math.Max(1, (int)Math.Ceiling((ex.ResetsAt - DateTime.Now).TotalMinutes)));
            Set(UpdateState.Failed);
        }
        catch (Exception ex)
        {
            Log.Error("update check", ex);
            Error = ex is HttpRequestException or TaskCanceledException ? L.UpdateNoConnection : ex.Message;
            Set(UpdateState.Failed);
        }
    }

    /// <summary>
    /// GitHub ограничил запросы без аккаунта (60 в час с одного адреса — общий лимит для всех программ на этом адресе).
    /// Это не обрыв связи, поэтому и сообщение другое: когда можно повторить.
    /// </summary>
    private sealed class RateLimitException(DateTime resetsAt) : Exception("GitHub rate limit")
    {
        public DateTime ResetsAt { get; } = resetsAt;
    }

    /// <param name="exitApp">Закрыть программу — установщику и замене exe нужны свободные файлы.</param>
    public async Task InstallAsync(Action exitApp)
    {
        if (IsBusy || Available is not { } info) return;
        bool portable = Log.IsPortable;
        string? url = portable ? info.PortableUrl : info.SetupUrl;
        string? sha = portable ? info.PortableSha256 : info.SetupSha256;
        if (url == null)
        {
            Error = L.UpdateNoFile;
            Set(UpdateState.Failed);
            return;
        }
        // Без контрольной суммы файл не запускаем.
        if (sha == null)
        {
            Error = L.UpdateNoChecksum;
            Set(UpdateState.Failed);
            return;
        }

        try
        {
            Progress = 0;
            Set(UpdateState.Downloading);
            string dir = Path.Combine(Path.GetTempPath(), "BatteryBar-update");
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, Path.GetFileName(new Uri(url).LocalPath));

            await Task.Run(() => DownloadAsync(url, file));
            if (!string.Equals(await Task.Run(() => Sha256(file)), sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(L.UpdateBadChecksum);

            Set(UpdateState.Installing);
            Log.Write($"update: installing {info.Version} ({(portable ? "portable" : "setup")})");
            if (portable)
                ReplacePortableExe(file, dir);
            else
                // Установщик закроет нас сам, поставит новую версию в ту же папку и запустит её (см. installer\BatteryBar.iss).
                Process.Start(new ProcessStartInfo(file, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = true });
            exitApp();
        }
        catch (Exception ex)
        {
            Log.Error("update install", ex);
            Error = ex is HttpRequestException or TaskCanceledException ? L.UpdateNoConnection : ex.Message;
            Set(UpdateState.Failed);
        }
    }

    /// <summary>
    /// Портативная версия: запущенный exe нельзя перезаписать, но можно переименовать. Старый становится
    /// BatteryBar.exe.old (его удалит новая версия при запуске), на его место кладём новый и запускаем.
    /// </summary>
    private static void ReplacePortableExe(string zip, string dir)
    {
        string extracted = Path.Combine(dir, "unpacked");
        ZipFile.ExtractToDirectory(zip, extracted);
        string newExe = Directory.GetFiles(extracted, "BatteryBar.exe", SearchOption.AllDirectories).FirstOrDefault()
                        ?? throw new FileNotFoundException("BatteryBar.exe");
        string current = Environment.ProcessPath ?? throw new InvalidOperationException("process path");
        string old = current + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(current, old);
        try
        {
            File.Copy(newExe, current);
        }
        catch
        {
            File.Move(old, current); // вернуть как было
            throw;
        }
        Process.Start(new ProcessStartInfo(current, "--updated") { UseShellExecute = false });
    }

    private async Task<UpdateInfo> FetchLatestOrWebAsync()
    {
        try
        {
            return await FetchLatestAsync();
        }
        catch (RateLimitException)
        {
            try
            {
                var info = await FetchFromWebAsync();
                Log.Write("update: GitHub API rate limit, used the release page instead");
                return info;
            }
            catch (Exception ex)
            {
                Log.Error("update release page", ex);
            }
            throw; // страница тоже не помогла — скажем про лимит
        }
    }

    /// <summary>
    /// Последний релиз без API: страница releases/latest перенаправляет на страницу тега, имена файлов известны,
    /// суммы — в SHA256SUMS.txt. Нет файла с суммами — версию покажем, но установить не дадим (см. InstallAsync).
    /// </summary>
    private async Task<UpdateInfo> FetchFromWebAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, LatestReleasePage);
        request.Headers.Accept.ParseAdd("text/html");
        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        string page = response.RequestMessage?.RequestUri?.ToString() ?? "";
        var tag = Regex.Match(page, @"/releases/tag/(v?(\d+\.\d+\.\d+))$");
        if (!tag.Success) throw new InvalidDataException($"unexpected release page: {page}");

        string files = $"{DeviceReport.RepoUrl}/releases/download/{tag.Groups[1].Value}/";
        string number = tag.Groups[2].Value;
        string setup = $"BatteryBar-{number}-Setup.exe", portable = $"BatteryBar-{number}-Portable.zip";

        using var sumsResponse = await Http.GetAsync(files + SumsFile);
        var sums = sumsResponse.IsSuccessStatusCode
            ? ParseSums(await sumsResponse.Content.ReadAsStringAsync())
            : new Dictionary<string, string>();
        return new UpdateInfo(Normalize(Version.Parse(number)), page,
            files + setup, sums.GetValueOrDefault(setup), files + portable, sums.GetValueOrDefault(portable));
    }

    /// <summary>Строки «сумма  имя файла» (формат sha256sum); всё остальное пропускаем.</summary>
    private static Dictionary<string, string> ParseSums(string text)
    {
        var sums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(text, @"^([0-9a-fA-F]{64})[ \t]+\*?([^\s].*?)[ \t]*\r?$", RegexOptions.Multiline))
            sums[m.Groups[2].Value] = m.Groups[1].Value;
        return sums;
    }

    private async Task<UpdateInfo> FetchLatestAsync()
    {
        using var response = await Http.GetAsync(LatestReleaseApi);
        // Лимит: 403 или 429 и «осталось 0 запросов»; время сброса — в секундах Unix.
        if ((int)response.StatusCode is 403 or 429
            && response.Headers.TryGetValues("X-RateLimit-Remaining", out var left) && left.FirstOrDefault() == "0")
        {
            var resets = response.Headers.TryGetValues("X-RateLimit-Reset", out var r) && long.TryParse(r.FirstOrDefault(), out long unix)
                ? DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime
                : DateTime.Now.AddHours(1);
            throw new RateLimitException(resets);
        }
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        var version = Normalize(Version.Parse(tag.TrimStart('v', 'V')));
        string page = root.GetProperty("html_url").GetString() ?? DeviceReport.RepoUrl;

        string? setupUrl = null, setupSha = null, portableUrl = null, portableSha = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            string? link = asset.GetProperty("browser_download_url").GetString();
            // GitHub отдаёт «digest»: "sha256:…" — по нему сверяем скачанный файл.
            string? digest = asset.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            string? sha = digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true ? digest[7..] : null;
            if (name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase)) (setupUrl, setupSha) = (link, sha);
            else if (name.EndsWith("-Portable.zip", StringComparison.OrdinalIgnoreCase)) (portableUrl, portableSha) = (link, sha);
        }
        return new UpdateInfo(version, page, setupUrl, setupSha, portableUrl, portableSha);
    }

    private async Task DownloadAsync(string url, string file)
    {
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? 0;
        await using var input = await response.Content.ReadAsStreamAsync();
        await using var output = File.Create(file);
        var buffer = new byte[81920];
        long done = 0;
        int read, lastReported = -1;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read));
            done += read;
            int percent = total > 0 ? (int)(done * 100 / total) : 0;
            if (percent != lastReported)
            {
                lastReported = percent;
                _ui.Post(_ =>
                {
                    Progress = percent;
                    Changed?.Invoke();
                }, null);
            }
        }
    }

    private static string Sha256(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private void Set(UpdateState state)
    {
        if (state != UpdateState.Failed) Error = null;
        _ui.Post(_ =>
        {
            State = state;
            Changed?.Invoke();
        }, null);
        State = state;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        // GitHub API требует User-Agent.
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"BatteryBar/{Current}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
