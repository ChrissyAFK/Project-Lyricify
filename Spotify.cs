using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Net.Sockets;

namespace Lyricify
{
    internal class Playback
    {
        public class Artist { public string name { get; set; } }
        public class Track
        {
            public string id { get; set; }
            public string name { get; set; }
            public Artist[] artists { get; set; }
            public long duration_ms { get; set; }
            public bool Valid { get { return Regex.IsMatch(id ?? "", @"\A[a-zA-Z0-9]{22}\z") && duration_ms > 0; } }
            public string By { get { return string.Join(", ", (artists ?? new Artist[0]).Select(a => a.name)); } }
        }
        public Track item { get; set; }
        public bool is_playing { get; set; }
        public long? progress_ms { get; set; }
    }

    internal sealed class Spotify : IDisposable
    {
        public const string Redirect = "http://127.0.0.1:43821/callback";
        const string TokenUrl = "https://accounts.spotify.com/api/token";
        const string PlayingUrl = "https://api.spotify.com/v1/me/player/currently-playing";
        readonly string client, tokenFile;
        readonly HttpClient http;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        string access, refresh;
        DateTime expires;
        public int RetrySeconds = 3;

        public Spotify(string clientId, string file, HttpMessageHandler handler = null)
        {
            client = clientId;
            tokenFile = file;
            http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
            http.Timeout = TimeSpan.FromSeconds(12);
        }

        static string Url64(byte[] bytes) { return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_'); }
        static string RandomText()
        {
            var bytes = new byte[48];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Url64(bytes);
        }
        internal static string Challenge(string verifier)
        {
            using (var sha = SHA256.Create()) return Url64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }

        public async Task Connect()
        {
            string verifier = RandomText(), state = RandomText();
            string url = "https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(client)
                + "&scope=user-read-currently-playing&redirect_uri=" + Uri.EscapeDataString(Redirect)
                + "&code_challenge_method=S256&code_challenge=" + Challenge(verifier) + "&state=" + state;
            var listener = new TcpListener(IPAddress.Loopback, new Uri(Redirect).Port);
            listener.ExclusiveAddressUse = true;
            string code;
            listener.Start();
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                using (timeout.Token.Register(listener.Stop))
                {
                    timeout.CancelAfter(TimeSpan.FromMinutes(3));
                    code = await GetCode(listener, state, timeout.Token);
                }
            }
            finally { listener.Stop(); }
            await Token(new Dictionary<string,string> { {"grant_type","authorization_code"}, {"code",code},
                {"redirect_uri",Redirect}, {"code_verifier",verifier} });
        }

        static async Task<string> GetCode(TcpListener listener, string state, CancellationToken cancel)
        {
            while (true)
            {
                cancel.ThrowIfCancellationRequested();
                using (var socket = await listener.AcceptTcpClientAsync())
                using (var stream = socket.GetStream())
                {
                    var buf = new byte[8192];
                    int n = 0;
                    string request = "";
                    using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    using (deadline.Token.Register(socket.Close))
                    {
                        deadline.CancelAfter(5000);
                        while (n < buf.Length && !request.Contains("\r\n\r\n"))
                        {
                            int count = await stream.ReadAsync(buf,n,buf.Length-n);
                            if (count == 0) break;
                            n += count;
                            request = Encoding.ASCII.GetString(buf,0,n);
                        }
                    }
                    if (n == 0) continue;
                    string path = request.Split(' ').ElementAtOrDefault(1) ?? "";
                    var query = HttpUtility.ParseQueryString(path.Substring(path.IndexOf('?') + 1));
                    bool valid = request.StartsWith("GET /callback?", StringComparison.Ordinal) && query["state"] == state;
                    string code = valid ? query["code"] : null;
                    string message = code == null ? "Connection not approved." : "Return to Lyricify to finish connecting.";
                    var reply = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\n\r\n" + message);
                    await stream.WriteAsync(reply,0,reply.Length);
                    if (!valid) continue;
                    if (string.IsNullOrEmpty(code)) throw new InvalidOperationException("Spotify sign-in cancelled.");
                    return code;
                }
            }
        }

        public void Restore()
        {
            refresh = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(tokenFile), Encoding.UTF8.GetBytes(client), DataProtectionScope.CurrentUser));
        }

        void Check(HttpResponseMessage res)
        {
            int status = (int)res.StatusCode;
            if (status == 429)
            {
                var after = res.Headers.RetryAfter;
                RetrySeconds = after != null && after.Delta.HasValue ? Math.Max(3,(int)after.Delta.Value.TotalSeconds + 1) : 60;
                throw new InvalidOperationException("Spotify rate limit. Retrying in " + RetrySeconds + "s.");
            }
            if (status == 403) { RetrySeconds = 60; throw new InvalidOperationException("Check Spotify Premium and app access."); }
            if (status == 400 || status == 401) throw new UnauthorizedAccessException("Reconnect Spotify to renew access.");
            res.EnsureSuccessStatusCode();
        }

        async Task Token(Dictionary<string,string> form)
        {
            form.Add("client_id",client);
            using (var res = await http.PostAsync(TokenUrl,new FormUrlEncodedContent(form),stop.Token))
            {
                Check(res);
                var data = json.Deserialize<Dictionary<string,object>>(await res.Content.ReadAsStringAsync());
                stop.Token.ThrowIfCancellationRequested();
                access = (string)data["access_token"];
                expires = DateTime.UtcNow.AddSeconds(Convert.ToInt32(data["expires_in"]) - 60);
                if (data.ContainsKey("refresh_token"))
                {
                    refresh = (string)data["refresh_token"];
                    File.WriteAllBytes(tokenFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(refresh), Encoding.UTF8.GetBytes(client), DataProtectionScope.CurrentUser));
                }
            }
        }

        public async Task<Playback> Read()
        {
            RetrySeconds = 3;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (DateTime.UtcNow >= expires)
                    await Token(new Dictionary<string,string> { {"grant_type","refresh_token"},{"refresh_token",refresh} });
                using (var req = new HttpRequestMessage(HttpMethod.Get, PlayingUrl))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
                    using (var res = await http.SendAsync(req,stop.Token))
                    {
                        if (res.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) { expires = DateTime.MinValue; continue; }
                        Check(res);
                        if (res.StatusCode == HttpStatusCode.NoContent) return null;
                        var p = json.Deserialize<Playback>(await res.Content.ReadAsStringAsync());
                        return p != null && p.item != null && p.item.Valid && p.progress_ms.HasValue ? p : null;
                    }
                }
            }
            return null;
        }

        public void Dispose() { stop.Cancel(); http.Dispose(); stop.Dispose(); }
    }
}
