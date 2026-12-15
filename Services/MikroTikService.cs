using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OdooPosLogin;

public class MikroTikService
{
    private static readonly Lazy<MikroTikService> _instance = new(() => new MikroTikService());
    public static MikroTikService Instance => _instance.Value;

    private readonly HttpClient _restClient;

    private MikroTikService()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };
        _restClient = new HttpClient(handler);
    }

    public static string GenerateVoucherCode(MikroTikSettingsRecord settings)
    {
        string charset = settings.CodeComposition.ToLowerInvariant() switch
        {
            "numbers" => "0123456789",
            "letters" => "ABCDEFGHJKLMNPQRSTUVWXYZ",
            _ => "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
        };

        int len = Math.Clamp(settings.CodeLength, 4, 16);
        var sb = new StringBuilder(len);
        for (int i = 0; i < len; i++)
        {
            sb.Append(charset[RandomNumberGenerator.GetInt32(charset.Length)]);
        }
        string prefix = settings.CodePrefix?.Trim() ?? string.Empty;
        return string.IsNullOrEmpty(prefix) ? sb.ToString() : $"{prefix}{sb}";
    }

    private static string FormatRouterOsDuration(decimal hours)
    {
        int totalMinutes = Math.Max(1, (int)Math.Round(hours * 60m));
        int h = totalMinutes / 60;
        int m = totalMinutes % 60;
        if (h > 0 && m > 0) return $"{h}h{m}m";
        if (h > 0) return $"{h}h";
        return $"{m}m";
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(MikroTikSettingsRecord settings)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(settings.PosTimeoutSeconds, 3, 15)));
        try
        {
            if (string.Equals(settings.Protocol, "RestApi", StringComparison.OrdinalIgnoreCase))
            {
                string scheme = settings.Port == 443 ? "https" : "http";
                string url = $"{scheme}://{settings.Host.Trim()}:{settings.Port}/rest/system/identity";
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = BuildBasicAuth(settings.Username, settings.Password);
                using var resp = await _restClient.SendAsync(req, cts.Token);
                if (!resp.IsSuccessStatusCode)
                    return (false, $"HTTP {(int)resp.StatusCode}: {resp.ReasonPhrase}");
                string json = await resp.Content.ReadAsStringAsync(cts.Token);
                using var doc = JsonDocument.Parse(json);
                string name = doc.RootElement.TryGetProperty("name", out var n) ? n.GetString() ?? "MikroTik" : "MikroTik";
                return (true, $"Connected to {name} (REST API)");
            }
            else
            {
                using var client = new RouterOsBinaryClient(settings.Host.Trim(), settings.Port);
                await client.ConnectAndLoginAsync(settings.Username, settings.Password, cts.Token);
                var reply = await client.ExecuteAsync(["/system/identity/print"], cts.Token);
                string identity = reply.FirstOrDefault(r => r.ContainsKey("name"))?.GetValueOrDefault("name") ?? "MikroTik";
                return (true, $"Connected to {identity} (Binary API)");
            }
        }
        catch (OperationCanceledException)
        {
            return (false, $"Connection timed out after {settings.PosTimeoutSeconds}s.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<WifiVoucherData?> GenerateVoucherWithTimeoutAsync(MikroTikSettingsRecord settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Host))
            return null;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(settings.PosTimeoutSeconds, 1, 30)));
        try
        {
            string code = GenerateVoucherCode(settings);
            string password = string.Equals(settings.AuthMode, "username_and_password", StringComparison.OrdinalIgnoreCase)
                ? code
                : string.Empty;
            string uptimeStr = FormatRouterOsDuration(settings.DurationHours);
            string profileName = $"pos-wifi-{settings.SharedUsers}u";
            string comment = $"POS Voucher ({settings.DurationMode}, {uptimeStr})";
            bool isValidity = string.Equals(settings.DurationMode, "validity", StringComparison.OrdinalIgnoreCase);

            if (string.Equals(settings.Protocol, "RestApi", StringComparison.OrdinalIgnoreCase))
            {
                await CreateVoucherRestAsync(settings, code, password, profileName, uptimeStr, comment, isValidity, cts.Token);
            }
            else
            {
                await CreateVoucherBinaryAsync(settings, code, password, profileName, uptimeStr, comment, isValidity, cts.Token);
            }

            return new WifiVoucherData(
                code,
                settings.DurationHours,
                settings.DurationMode,
                settings.SharedUsers,
                settings.LoginUrl,
                DateTime.Now);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MikroTikService] Voucher skipped (timeout/error): {ex.Message}");
            return null;
        }
    }

    private async Task CreateVoucherRestAsync(
        MikroTikSettingsRecord s, string code, string password, string profileName,
        string uptimeStr, string comment, bool isValidity, CancellationToken ct)
    {
        string scheme = s.Port == 443 ? "https" : "http";
        string baseUrl = $"{scheme}://{s.Host.Trim()}:{s.Port}/rest";

        async Task<JsonDocument> SendJsonAsync(HttpMethod method, string path, object? body = null)
        {
            using var req = new HttpRequestMessage(method, $"{baseUrl}{path}");
            req.Headers.Authorization = BuildBasicAuth(s.Username, s.Password);
            if (body != null)
                req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var resp = await _restClient.SendAsync(req, ct);
            string txt = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException($"MikroTik REST {(int)resp.StatusCode}: {txt}");
            return string.IsNullOrWhiteSpace(txt) ? JsonDocument.Parse("{}") : JsonDocument.Parse(txt);
        }

        // 1. Ensure profile exists with configured shared-users
        using (var profDoc = await SendJsonAsync(HttpMethod.Get, $"/ip/hotspot/user/profile?name={Uri.EscapeDataString(profileName)}"))
        {
            if (profDoc.RootElement.ValueKind == JsonValueKind.Array && profDoc.RootElement.GetArrayLength() > 0)
            {
                string? id = profDoc.RootElement[0].TryGetProperty(".id", out var idEl) ? idEl.GetString() : null;
                if (!string.IsNullOrEmpty(id))
                {
                    using var _ = await SendJsonAsync(HttpMethod.Patch, $"/ip/hotspot/user/profile/{id}",
                        new Dictionary<string, object> { ["shared-users"] = s.SharedUsers.ToString(CultureInfo.InvariantCulture) });
                }
            }
            else
            {
                using var _ = await SendJsonAsync(HttpMethod.Put, "/ip/hotspot/user/profile",
                    new Dictionary<string, object>
                    {
                        ["name"] = profileName,
                        ["shared-users"] = s.SharedUsers.ToString(CultureInfo.InvariantCulture),
                        ["add-mac-cookie"] = "yes"
                    });
            }
        }

        // 2. Create hotspot user
        var userPayload = new Dictionary<string, object>
        {
            ["name"] = code,
            ["password"] = password,
            ["profile"] = profileName,
            ["limit-uptime"] = uptimeStr,
            ["comment"] = comment
        };
        if (!string.IsNullOrWhiteSpace(s.HotspotServer) && !string.Equals(s.HotspotServer, "all", StringComparison.OrdinalIgnoreCase))
            userPayload["server"] = s.HotspotServer.Trim();

        using (var _ = await SendJsonAsync(HttpMethod.Put, "/ip/hotspot/user", userPayload)) { }

        // 3. If validity hours mode, schedule automatic removal after {uptimeStr}
        if (isValidity)
        {
            string schedName = $"pos-exp-{code}";
            string script = $"/ip hotspot active remove [find user=\"{code}\"]; /ip hotspot user remove [find name=\"{code}\"]; /system scheduler remove [find name=\"{schedName}\"]";
            using var _ = await SendJsonAsync(HttpMethod.Put, "/system/scheduler",
                new Dictionary<string, object>
                {
                    ["name"] = schedName,
                    ["interval"] = uptimeStr,
                    ["on-event"] = script
                });
        }
    }

    private static async Task CreateVoucherBinaryAsync(
        MikroTikSettingsRecord s, string code, string password, string profileName,
        string uptimeStr, string comment, bool isValidity, CancellationToken ct)
    {
        using var client = new RouterOsBinaryClient(s.Host.Trim(), s.Port);
        await client.ConnectAndLoginAsync(s.Username, s.Password, ct);

        // 1. Ensure profile exists with configured shared-users
        var profRows = await client.ExecuteAsync([
            "/ip/hotspot/user/profile/print",
            $"?name={profileName}"
        ], ct);

        if (profRows.Count > 0 && profRows[0].TryGetValue(".id", out string? profId))
        {
            await client.ExecuteAsync([
                "/ip/hotspot/user/profile/set",
                $"=.id={profId}",
                $"=shared-users={s.SharedUsers}"
            ], ct);
        }
        else
        {
            await client.ExecuteAsync([
                "/ip/hotspot/user/profile/add",
                $"=name={profileName}",
                $"=shared-users={s.SharedUsers}",
                "=add-mac-cookie=yes"
            ], ct);
        }

        // 2. Create hotspot user
        var userCmd = new List<string>
        {
            "/ip/hotspot/user/add",
            $"=name={code}",
            $"=password={password}",
            $"=profile={profileName}",
            $"=limit-uptime={uptimeStr}",
            $"=comment={comment}"
        };
        if (!string.IsNullOrWhiteSpace(s.HotspotServer) && !string.Equals(s.HotspotServer, "all", StringComparison.OrdinalIgnoreCase))
            userCmd.Add($"=server={s.HotspotServer.Trim()}");

        await client.ExecuteAsync(userCmd, ct);

        // 3. If validity hours mode, schedule automatic removal after {uptimeStr}
        if (isValidity)
        {
            string schedName = $"pos-exp-{code}";
            string script = $"/ip hotspot active remove [find user=\"{code}\"]; /ip hotspot user remove [find name=\"{code}\"]; /system scheduler remove [find name=\"{schedName}\"]";
            await client.ExecuteAsync([
                "/system/scheduler/add",
                $"=name={schedName}",
                $"=interval={uptimeStr}",
                $"=on-event={script}"
            ], ct);
        }
    }

    private static AuthenticationHeaderValue BuildBasicAuth(string user, string pass)
    {
        string raw = $"{user}:{pass}";
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)));
    }

    private sealed class RouterOsBinaryClient(string host, int port) : IDisposable
    {
        private readonly TcpClient _tcp = new();
        private NetworkStream? _stream;

        public async Task ConnectAndLoginAsync(string user, string pass, CancellationToken ct)
        {
            await _tcp.ConnectAsync(host, port, ct);
            _stream = _tcp.GetStream();

            var res = await ExecuteSentenceAsync(["/login", $"=name={user}", $"=password={pass}"], ct);
            if (res.Count > 0 && res[0].TryGetValue("ret", out string? challengeHex) && !string.IsNullOrEmpty(challengeHex))
            {
                // Legacy pre-6.43 challenge-response MD5 login
                byte[] challenge = Convert.FromHexString(challengeHex);
                byte[] passBytes = Encoding.UTF8.GetBytes(pass);
                byte[] buf = new byte[1 + passBytes.Length + challenge.Length];
                buf[0] = 0x00;
                Buffer.BlockCopy(passBytes, 0, buf, 1, passBytes.Length);
                Buffer.BlockCopy(challenge, 0, buf, 1 + passBytes.Length, challenge.Length);
                string md5Hex = Convert.ToHexString(MD5.HashData(buf)).ToLowerInvariant();
                await ExecuteSentenceAsync(["/login", $"=name={user}", $"=response=00{md5Hex}"], ct);
            }
        }

        public Task<List<Dictionary<string, string>>> ExecuteAsync(IEnumerable<string> words, CancellationToken ct) =>
            ExecuteSentenceAsync(words, ct);

        private async Task<List<Dictionary<string, string>>> ExecuteSentenceAsync(IEnumerable<string> words, CancellationToken ct)
        {
            if (_stream == null) throw new InvalidOperationException("Not connected.");

            foreach (string w in words)
                await WriteWordAsync(w, ct);
            await WriteLengthAsync(0, ct);
            await _stream.FlushAsync(ct);

            var rows = new List<Dictionary<string, string>>();
            string? trapMsg = null;

            while (true)
            {
                var sentence = await ReadSentenceAsync(ct);
                if (sentence.Count == 0) break;

                string replyType = sentence[0];
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string w in sentence.Skip(1))
                {
                    if (w.StartsWith('='))
                    {
                        int eq = w.IndexOf('=', 1);
                        if (eq > 1) dict[w[1..eq]] = w[(eq + 1)..];
                    }
                }

                if (replyType == "!re") rows.Add(dict);
                else if (replyType == "!trap" || replyType == "!fatal")
                    trapMsg = dict.GetValueOrDefault("message") ?? "MikroTik RouterOS API error";
                else if (replyType == "!done")
                {
                    if (dict.Count > 0) rows.Add(dict);
                    break;
                }
            }

            if (trapMsg != null)
                throw new InvalidOperationException(trapMsg);

            return rows;
        }

        private async Task WriteWordAsync(string word, CancellationToken ct)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(word);
            await WriteLengthAsync(bytes.Length, ct);
            await _stream!.WriteAsync(bytes, ct);
        }

        private async Task WriteLengthAsync(int len, CancellationToken ct)
        {
            byte[] header;
            if (len < 0x80)
                header = [(byte)len];
            else if (len < 0x4000)
                header = [(byte)((len >> 8) | 0x80), (byte)(len & 0xFF)];
            else if (len < 0x200000)
                header = [(byte)((len >> 16) | 0xC0), (byte)((len >> 8) & 0xFF), (byte)(len & 0xFF)];
            else
                header = [(byte)((len >> 24) | 0xE0), (byte)((len >> 16) & 0xFF), (byte)((len >> 8) & 0xFF), (byte)(len & 0xFF)];

            await _stream!.WriteAsync(header, ct);
        }

        private async Task<List<string>> ReadSentenceAsync(CancellationToken ct)
        {
            var words = new List<string>();
            while (true)
            {
                int len = await ReadLengthAsync(ct);
                if (len == 0) break;
                byte[] buf = new byte[len];
                int read = 0;
                while (read < len)
                {
                    int n = await _stream!.ReadAsync(buf.AsMemory(read, len - read), ct);
                    if (n == 0) throw new EndOfStreamException("MikroTik closed connection.");
                    read += n;
                }
                words.Add(Encoding.UTF8.GetString(buf));
            }
            return words;
        }

        private async Task<int> ReadLengthAsync(CancellationToken ct)
        {
            int b1 = await ReadByteAsync(ct);
            if ((b1 & 0x80) == 0) return b1;
            if ((b1 & 0xC0) == 0x80) return ((b1 & 0x3F) << 8) | await ReadByteAsync(ct);
            if ((b1 & 0xE0) == 0xC0) return ((b1 & 0x1F) << 16) | (await ReadByteAsync(ct) << 8) | await ReadByteAsync(ct);
            if ((b1 & 0xF0) == 0xE0) return ((b1 & 0x0F) << 24) | (await ReadByteAsync(ct) << 16) | (await ReadByteAsync(ct) << 8) | await ReadByteAsync(ct);
            return (await ReadByteAsync(ct) << 24) | (await ReadByteAsync(ct) << 16) | (await ReadByteAsync(ct) << 8) | await ReadByteAsync(ct);
        }

        private async Task<int> ReadByteAsync(CancellationToken ct)
        {
            byte[] b = new byte[1];
            int n = await _stream!.ReadAsync(b.AsMemory(0, 1), ct);
            if (n == 0) throw new EndOfStreamException("MikroTik closed connection.");
            return b[0];
        }

        public void Dispose()
        {
            try { _stream?.Dispose(); } catch { }
            try { _tcp.Dispose(); } catch { }
        }
    }
}
