using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Security;

internal sealed class FakeGitHub : IDisposable
{
    private readonly TcpListener listener;
    private readonly string installerPath;
    private readonly string version;
    private readonly ConcurrentBag<string> urls = new();
    private readonly ConcurrentBag<string> errors = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Task accepting;
    public string ProxyUrl { get; }
    public X509Certificate2 Certificate { get; }
    public bool Corrupt { get; set; }
    public string[] Urls => urls.ToArray();
    public string[] Errors => errors.ToArray();

    public FakeGitHub(string installerPath, string version)
    {
        this.installerPath = installerPath;
        this.version = version;
        using RSA rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=ReversiForm test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("api.github.com"); san.AddDnsName("github.com"); request.CertificateExtensions.Add(san.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, true));
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using X509Certificate2 generated = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
        Certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pfx), null);
        listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        ProxyUrl = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
        accepting = AcceptLoop();
    }

    private async Task AcceptLoop()
    {
        while (!stop.IsCancellationRequested)
        {
            try { TcpClient client = await listener.AcceptTcpClientAsync(stop.Token); _ = Handle(client); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex) { errors.Add("error: " + ex.Message); }
        }
    }
    private static async Task<string> ReadHeader(Stream stream)
    {
        var bytes = new MemoryStream(); var one = new byte[1];
        while (bytes.Length < 65536)
        {
            int n = await stream.ReadAsync(one); if (n == 0) break; bytes.WriteByte(one[0]);
            if (bytes.Length >= 4 && bytes.GetBuffer()[bytes.Length - 4] == 13 && bytes.GetBuffer()[bytes.Length - 3] == 10 && bytes.GetBuffer()[bytes.Length - 2] == 13 && bytes.GetBuffer()[bytes.Length - 1] == 10) break;
        }
        return Encoding.ASCII.GetString(bytes.ToArray());
    }
    private async Task Handle(TcpClient client)
    {
        using (client)
        try
        {
            NetworkStream network = client.GetStream(); string connect = await ReadHeader(network);
            string first = connect.Split("\r\n", StringSplitOptions.None)[0];
            string[] parts = first.Split(' ');
            if (parts.Length < 2 || parts[0] != "CONNECT" || !parts[1].EndsWith(":443", StringComparison.Ordinal)) throw new IOException("expected CONNECT host:443: " + first);
            string host = parts[1][..^4];
            byte[] ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n"); await network.WriteAsync(ok);
            using var ssl = new SslStream(network, false);
            await ssl.AuthenticateAsServerAsync(Certificate, false, System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13, false);
            string header = await ReadHeader(ssl); string request = header.Split("\r\n", StringSplitOptions.None)[0];
            string[] requestParts = request.Split(' '); if (requestParts.Length < 2) throw new IOException("invalid request header");
            string[] lines = header.Split("\r\n", StringSplitOptions.None);
            bool userAgent = lines.Any(line => line.StartsWith("User-Agent:", StringComparison.OrdinalIgnoreCase));
            string url = "https://" + host + requestParts[1]; urls.Add(url);
            byte[] body = null; FileStream downloadStream = null; long contentLength = 0; int status = 200;
            string latest = "https://api.github.com/repos/yuta-yoshinaga/reversiform/releases/latest";
            string download = "https://github.com/yuta-yoshinaga/reversiform/releases/download/" + version + "/ReversiForm-Setup-" + version + ".exe";
            if (!userAgent) { status = 403; body = Encoding.UTF8.GetBytes("Forbidden"); }
            else if (url == latest)
            {
                string hash; using (var file = File.OpenRead(installerPath)) hash = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
                body = Encoding.UTF8.GetBytes("{\"tag_name\":\"" + version + "\",\"assets\":[{\"name\":\"ReversiForm-Setup-" + version + ".exe\",\"digest\":\"sha256:" + hash + "\"}]}"); contentLength = body.Length;
            }
            else if (url == download)
            {
                downloadStream = File.OpenRead(installerPath); contentLength = downloadStream.Length;
            }
            else { status = 404; body = Encoding.UTF8.GetBytes("Not Found"); contentLength = body.Length; }
            if (status == 403) contentLength = body.Length;
            byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + (status == 200 ? " OK" : status == 403 ? " Forbidden" : " Not Found") + "\r\nContent-Length: " + contentLength + "\r\nConnection: close\r\nContent-Type: application/octet-stream\r\n\r\n");
            await ssl.WriteAsync(response);
            if (downloadStream != null)
            {
                using (downloadStream)
                {
                    if (!Corrupt || downloadStream.Length == 0) await downloadStream.CopyToAsync(ssl);
                    else
                    {
                        byte[] buffer = new byte[81920]; long remaining = downloadStream.Length - 1;
                        while (remaining > 0) { int count = await downloadStream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining))); if (count == 0) throw new EndOfStreamException(); await ssl.WriteAsync(buffer.AsMemory(0, count)); remaining -= count; }
                        int last = downloadStream.ReadByte(); await ssl.WriteAsync(new[] { (byte)(last ^ 1) });
                    }
                }
            }
            else await ssl.WriteAsync(body);
            await ssl.FlushAsync();
        }
        catch (Exception ex) { errors.Add("error: " + ex.Message); }
    }
    public void Dispose()
    {
        stop.Cancel(); listener.Stop(); try { accepting.GetAwaiter().GetResult(); } catch { }
        Certificate.Dispose(); stop.Dispose();
    }
}
