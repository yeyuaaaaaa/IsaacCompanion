using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class V4Checks
{
    public static void Run()
    {
        var state = GuideTelemetry.Read(BridgeFields.Parse("roomtype=1 clear=0 red=4 gsoul=4 blackcount=2 bones=1 rotten=1 owned=118,331,118 trinkets=3,0 cards=1,0 pillslots=2053:28,0:-1 pickups=10:1,20:1 topology=84:1:1:4,86:1:1:1"));
        Check(state.Owned.SequenceEqual(new[] { 118, 331, 118 }) && state.Red == 4, "Guide preserves inventory multiplicity and half-heart units");
        Check(GuideTelemetry.Read(BridgeFields.Parse("pills=- devil=0")) == null, "Legacy intel leaves guide unavailable");
        Check(CompactContextRenderer.Select(state, true, false, false) == CompactContextRenderer.Mode.Combat, "Uncleared normal room collapses");
        Check(RunAdvisorEngine.SafeSpikes(4, 4, 0, 0) == 3, "Sacrifice keeps at least half a heart without counting unknown shields");
        Check(SecretRoomHelper.Rank(state.Map, false).First() == 85, "Secret-room estimate respects opposing walls");
        Check(AiGuidePanel.Endpoint("http://localhost:11434", false, true).AbsolutePath == "/api/tags", "Ollama model endpoint");
        Check(AiGuidePanel.Endpoint("https://example.com/v1", true, false).AbsolutePath == "/v1/chat/completions", "Compatible chat endpoint");
        var catalog = new Catalog();
        var ingredients = GuideTelemetry.Read(BridgeFields.Parse("roomtype=4 startseed=315 owned=118 pickups=" + String.Join(",", Enumerable.Repeat("20:1", 8))));
        bool limited;
        var recipes = TaintedAssistant.Recipes(ingredients, catalog, null, e => 1, false, out limited);
        Check(!limited && recipes.Length == 1 && recipes[0].Item.Id == 177 && recipes[0].Fixed, "Eight pennies match the embedded fixed recipe");
        int item = TaintedAssistant.Roll(new[] { 1, 2, 8, 8, 12, 15, 18, 22 }, 0xA1B2C3D4, id => true);
        Check(item > 0 && item < 733 && item == TaintedAssistant.Roll(new[] { 1, 2, 8, 8, 12, 15, 18, 22 }, 0xA1B2C3D4, id => true), "Mixed ingredients produce a deterministic seeded recipe");
        Check(SynergyScanner.Scan(223, new[] { 52 }).Any(r => !r.Risk) && SynergyScanner.Scan(224, new[] { 149 }).Any(r => r.Risk), "Synergy rules apply regardless of acquisition order");

    }

    public static void CheckNetwork()
    {
        CheckExchange("/api/tags", false, true, "{\"models\":[{\"name\":\"fixture\"}]}");
        CheckExchange("/api/chat", false, false, "{\"message\":{\"content\":\"fixture\"}}");
        CheckExchange("/v1/chat/completions", true, false, "{\"choices\":[{\"message\":{\"content\":\"fixture\"}}]}");
        Console.WriteLine("Guide API loopback checks passed");
    }
    static void CheckExchange(string path, bool compatible, bool tags, string json)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string url = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + (compatible ? "/v1" : "");
        try
        {
            var server = Task.Run(async () => {
                using (var client = await listener.AcceptTcpClientAsync())
                using (var stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, true))
                {
                    stream.ReadTimeout = 5000;
                    string response = reader.ReadLine();
                    Check(response == (tags ? "GET " : "POST ") + path + " HTTP/1.1", "Guide sends the requested endpoint and method");
                    string header;
                    bool auth = false;
                    int length = 0;
                    while (!String.IsNullOrEmpty(header = reader.ReadLine()))
                    {
                        if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = Int32.Parse(header.Substring(15));
                        if (header.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)) auth = header.EndsWith("Bearer fixture", StringComparison.Ordinal);
                    }
                    Check(auth == compatible, "Only compatible chat sends the test authorization header");
                    if (!tags)
                    {
                        var content = new char[length];
                        Check(reader.ReadBlock(content, 0, length) == length && new string(content).Contains("fixture"), "Guide sends serialized chat context");
                    }
                    byte[] body = Encoding.UTF8.GetBytes(json);
                    byte[] headers = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: " + body.Length + "\r\n\r\n");
                    await stream.WriteAsync(headers, 0, headers.Length);
                    await stream.WriteAsync(body, 0, body.Length);
                }
            });
            using (var timeout = new CancellationTokenSource(5000))
            {
                var data = AiGuidePanel.CallAsync(AiGuidePanel.Endpoint(url, compatible, tags), compatible ? "fixture" : "",
                    tags ? null : new { model = "fixture", messages = new[] { new { role = "system", content = "fixture context" } } }, timeout.Token).GetAwaiter().GetResult();
                server.GetAwaiter().GetResult();
                Check(tags ? AiGuidePanel.Value(data, "models") != null : AiGuidePanel.Answer(data, compatible) == "fixture", "Guide reads the fixture response");
            }
        }
        finally { listener.Stop(); }
    }

    static void Check(bool passed, string description)
    {
        if (!passed) throw new InvalidOperationException(description);
    }
}
