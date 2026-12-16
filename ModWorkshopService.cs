using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class IsaacWorkshopPage
{
    public readonly ManagedIsaacMod[] Items;
    public readonly bool HasNext;
    public IsaacWorkshopPage(IEnumerable<ManagedIsaacMod> items, bool next) { Items = items.ToArray(); HasNext = next; }
}

internal static partial class ModInstallerService
{
    const string SteamDetailsApi = "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";
    static readonly HttpClient ModHttp = OpenHttp();
    public static readonly ManagedIsaacMod[] Featured = {
        Pick("eid", "外部道具图鉴", "External Item Descriptions", "功能辅助", "836319872", "直接在游戏中显示道具、饰品、卡牌、符文和胶囊的说明。", "https://github.com/wofsauge/External-Item-Descriptions/archive/refs/heads/master.zip", both: true),
        Pick("mcm", "Mod 配置菜单", "Mod Config Menu Pure", "功能辅助", "2681875787", "为支持 Mod Config Menu 的模组提供统一的游戏内设置界面。", "https://github.com/Zamiell/isaac-mod-config-menu/archive/refs/heads/main.zip"),
        Pick("goodtrip", "地图快速移动", "GoodTrip", "功能辅助", "1630477831", "在地图上选择已经清理的房间并快捷返回，减少折返时间。"),
        Pick("character-menu", "角色菜单美化汉化版", "better character menu[cn]", "界面增强", "3845843583", "保留中文角色名艺术字与彩色头像，不覆盖原生中文。"),
        Pick("folio", "恶魔图鉴", "Fiend Folio: Reheated", "大型扩展", "2851063440", "增加怪物、房间和首领。该工坊页面标注 REP- ONLY。", legacy: true),
        Pick("epiphany", "主显节", "The Binding of Isaac: Epiphany", "大型扩展", "3835082821", "加入多名污秽角色、独立解锁目标、道具和机制。"),
        Pick("revelations", "启示录", "Revelations Ch. 2", "大型扩展", "2880387531", "探索全新的楼层主题、首领与角色。安装时请核对工坊列出的依赖。"),
        Pick("retribution", "惩戒", "Retribution", "大型扩展", "2881008017", "扩展道具池，加入被动道具、主动道具、饰品和新的协同。"),
        Pick("andromeda", "仙女座", "Andromeda", "大型扩展", "2722017893", "加入以星体为主题的新角色与成就。当前工坊条目标注 REP+。", plus: true),
        Pick("samael", "萨麦尔", "Samael", "大型扩展", "897795840", "加入使用镰刀近战的角色和一套不同的房间战斗节奏。")
    };

    static ManagedIsaacMod Pick(string id, string zh, string name, string category, string workshop, string description, string url = "", bool both = false, bool plus = false, bool legacy = false)
    {
        return new ManagedIsaacMod { Id = id, ChineseName = zh, EnglishName = name, Category = category,
            WorkshopId = workshop, Description = description, DirectZipUrl = url, SupportsBoth = both, PlusClaim = plus, LegacyClaim = legacy };
    }

    static HttpClient OpenHttp()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, UseCookies = false });
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "IsaacCompanion/" + CompanionRelease.Version);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
        return client;
    }

    internal static bool WorkshopIdValid(string id) { ulong value; return id != null && Regex.IsMatch(id, @"\A[1-9][0-9]{0,19}\z") && UInt64.TryParse(id, out value) && value > 0; }
    public static string WorkshopUrl(string id)
    {
        if (!WorkshopIdValid(id)) throw new ArgumentException("工坊 ID 无效。");
        return "https://steamcommunity.com/sharedfiles/filedetails/?id=" + id;
    }

    public static async Task<IsaacWorkshopPage> SearchWorkshopAsync(string keyword, int page = 1)
    {
        keyword = (keyword ?? "").Trim();
        if (keyword.Length > 120 || page < 1) throw new ArgumentException("搜索词最多 120 字，页码从 1 开始。");
        string url = "https://steamcommunity.com/workshop/browse/?appid=250900&searchtext=" + Uri.EscapeDataString(keyword) + "&browsesort=trend&section=readytouseitems&p=" + page;
        using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            return ParseWorkshop(await ReadWebText(request, 14).ConfigureAwait(false), page);
    }

    static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 8 * TextLimit, RecursionLimit = 80 }; }
    static object Get(object value, string key)
    {
        var map = value as IDictionary<string, object>;
        object field;
        return map != null && map.TryGetValue(key, out field) ? field : null;
    }
    static string Field(object value, string key) { return Convert.ToString(Get(value, key), System.Globalization.CultureInfo.InvariantCulture) ?? ""; }
    static object[] ArrayAt(object value, string key) { return (Get(value, key) as object[]) ?? new object[0]; }
    static long Number(object value, string key) { long number; return Int64.TryParse(Field(value, key), out number) ? number : 0; }
    static DateTime Timestamp(long seconds)
    {
        return seconds > 0 && seconds < 253402300799L ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds) : DateTime.MinValue;
    }
    static string Plain(string fragment) { return WebUtility.HtmlDecode(Regex.Replace(fragment ?? "", "<[^>]{1,500}>", " ")).Trim(); }

    internal static IsaacWorkshopPage ParseWorkshop(string html, int page)
    {
        var ssr = Regex.Match(html, "<script[^>]*\\bid=[\"']valve-ssr-data[\"'][^>]*>(.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        if (ssr.Success)
        {
            try
            {
                var json = Json();
                object outer = json.DeserializeObject(ssr.Groups[1].Value);
                object payload = Get(Get(outer, "renderContext"), "queryData");
                string encoded = payload as string;
                if (encoded != null) payload = json.DeserializeObject(encoded);
                foreach (var query in ArrayAt(payload, "queries"))
                {
                    object data = Get(Get(query, "state"), "data");
                    if (Get(data, "current_page") == null || Get(data, "total_pages") == null || Get(data, "results") == null) continue;
                    if (Number(data, "current_page") != page && Number(data, "total_pages") > 0)
                        throw new InvalidDataException("Steam 返回的页码不一致，请重新搜索。");
                    var names = new Dictionary<string, string>();
                    foreach (var creator in ArrayAt(data, "creator_player_link_details"))
                    {
                        object pub = Get(creator, "public_data");
                        names[Field(pub, "steamid")] = Field(pub, "persona_name");
                    }
                    var rows = new List<ManagedIsaacMod>();
                    var seen = new HashSet<string>();
                    foreach (var item in ArrayAt(data, "results"))
                    {
                        string id = Field(item, "publishedfileid");
                        if (!WorkshopIdValid(id) || Number(item, "consumer_appid") != 250900 || !seen.Add(id)) continue;
                        string author;
                        if (!names.TryGetValue(Field(item, "creator"), out author)) author = "";
                        rows.Add(RemoteMod(id, Field(item, "title"), author, Field(item, "short_description"), Timestamp(Number(item, "time_updated")), Number(item, "file_size")));
                    }
                    return new IsaacWorkshopPage(rows, page < Number(data, "total_pages"));
                }
            }
            catch (ArgumentException) { /* Older Steam layouts are parsed below. */ }
            catch (InvalidOperationException) { }
        }
        var matches = Regex.Matches(html, "<a[^>]*href=[\"'](?:https://steamcommunity\\.com)?/(?:sharedfiles|workshop)/filedetails/\\?id=(\\d+)[^\"']*[\"'][^>]*>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var results = new Dictionary<string, ManagedIsaacMod>();
        foreach (Match match in matches)
        {
            string id = match.Groups[1].Value;
            string title = Plain(match.Groups[2].Value);
            if (!WorkshopIdValid(id) || title.Length == 0 || results.ContainsKey(id)) continue;
            string nearby = html.Substring(match.Index + match.Length, Math.Min(900, html.Length - match.Index - match.Length));
            var author = Regex.Match(nearby, @"workshopItemAuthorName[^>]*>(.*?)</div>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            var desc = Regex.Match(nearby, @"workshopItemDescription[^>]*>(.*?)</div>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            string summary = Regex.Replace(desc.Groups[1].Value, @"<br\s*/?\s*>", "\n", RegexOptions.IgnoreCase);
            results.Add(id, RemoteMod(id, title, Plain(author.Groups[1].Value), Plain(summary), DateTime.MinValue, 0));
        }
        if (results.Count == 0 && !Regex.IsMatch(html, "no results|no items matching|workshopBrowseNoResults|没有找到|未找到", RegexOptions.IgnoreCase))
            throw new InvalidDataException("Steam 搜索页面无法识别，或暂时限制了公开请求。");
        bool next = Regex.IsMatch(html, "(?:&amp;|[?&])p=" + (page + 1) + "(?:[&'\"])" ) || results.Count >= 30;
        return new IsaacWorkshopPage(results.Values, next);
    }

    static ManagedIsaacMod RemoteMod(string id, string title, string author, string desc, DateTime updated, long size)
    {
        var featured = Featured.FirstOrDefault(x => x.WorkshopId == id);
        var item = new ManagedIsaacMod { WorkshopId = id, EnglishName = title, Author = author, UpdatedUtc = updated, FileSize = size,
            Description = desc, ChineseName = featured == null ? "" : featured.ChineseName, DirectZipUrl = featured == null ? "" : featured.DirectZipUrl };
        ApplyDescription(item);
        item.Description = CleanDescription(desc);
        if (featured != null)
        {
            item.SupportsBoth |= featured.SupportsBoth;
            item.PlusClaim |= featured.PlusClaim;
            item.LegacyClaim |= featured.LegacyClaim;
        }
        return item;
    }

    static void ApplyDescription(ManagedIsaacMod item)
    {
        string text = item.EnglishName + "\n" + item.Description;
        item.RequiresExtension |= Regex.IsMatch(text, @"\b(?:requires?|needs?)\b[^\r\n]{0,48}\bREPENTOGON\b|\[\s*(?:RGON|Rgon)\+?\s*\]|(?:需要|依赖|必装)\s*REPENTOGON", RegexOptions.IgnoreCase);
        item.LegacyClaim |= Regex.IsMatch(text, @"\bREP\s*-\s*ONLY\b|\b(?:for|requires)\s+1\.7\.9b\s+only\b|仅限(?:旧版忏悔|\s*1\.7\.9b)", RegexOptions.IgnoreCase);
        bool plus = Regex.IsMatch(text, @"\bRep(?:entance)?\s*\+|Rep\(\+\)|忏悔\+", RegexOptions.IgnoreCase);
        bool both = Regex.IsMatch(text, @"Rep\(\+\)|(?:Repentance|\bREP)\s*(?:/|&|and)\s*(?:Repentance|\bREP)\s*\+", RegexOptions.IgnoreCase);
        item.SupportsBoth |= both;
        item.PlusClaim |= !both && plus && item.UpdatedUtc >= new DateTime(2024, 12, 1);
    }

    public static async Task<ManagedIsaacMod> WorkshopDetailAsync(ManagedIsaacMod item)
    {
        WorkshopUrl(item.WorkshopId);
        using (var request = new HttpRequestMessage(HttpMethod.Post, SteamDetailsApi))
        {
            request.Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("itemcount", "1"), new KeyValuePair<string, string>("publishedfileids[0]", item.WorkshopId) });
            return ParseWorkshopDetail(await ReadWebText(request, 12).ConfigureAwait(false), item);
        }
    }

    internal static ManagedIsaacMod ParseWorkshopDetail(string json, ManagedIsaacMod original)
    {
        var response = Get(Json().DeserializeObject(json), "response");
        var data = ArrayAt(response, "publishedfiledetails").FirstOrDefault(x => Field(x, "publishedfileid") == original.WorkshopId && Number(x, "result") == 1);
        if (data == null || Number(data, "consumer_app_id") != 250900) throw new InvalidDataException("Steam 未提供该作品的公开详情。");
        var item = RemoteMod(original.WorkshopId, Field(data, "title"), original.Author, Field(data, "description"), Timestamp(Number(data, "time_updated")), Number(data, "file_size"));
        if (item.Author.Length == 0) item.Author = Field(data, "creator");
        item.Category = original.Category;
        return item;
    }

    static async Task<string> ReadWebText(HttpRequestMessage request, int seconds)
    {
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)))
        using (var response = await ModHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
        using (timeout.Token.Register(response.Dispose))
        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
        using (var output = new MemoryStream())
        {
            response.EnsureSuccessStatusCode();
            await CopyWeb(stream, output, 8 * TextLimit, timeout.Token).ConfigureAwait(false);
            return Encoding.UTF8.GetString(output.ToArray());
        }
    }

    public static bool MirrorValid(string prefix)
    {
        Uri url;
        return String.IsNullOrWhiteSpace(prefix) || (Uri.TryCreate(prefix, UriKind.Absolute, out url) && url.Scheme == "https" && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0);
    }

    internal static Uri[] DownloadRoutes(Uri direct, string custom)
    {
        if (direct == null || direct.Scheme != "https" || !direct.Host.Equals("github.com", IgnoreCase) || direct.UserInfo.Length > 0 || !direct.IsDefaultPort)
            throw new ArgumentException("仅支持精选列表中经核对的 GitHub 源码包链接。");
        var prefixes = new List<string>();
        if (!String.IsNullOrWhiteSpace(custom) && MirrorValid(custom)) prefixes.Add(custom.Trim());
        prefixes.AddRange(new[] { "", "https://ghfast.top/", "https://gh-proxy.com/", "https://mirror.ghproxy.com/" });
        return prefixes.Select(x => x.Length == 0 ? direct : new Uri(x.TrimEnd('/') + "/" + direct.AbsoluteUri)).Distinct().ToArray();
    }

    public static async Task<PreparedIsaacMod> DownloadAsync(ManagedIsaacMod mod, string custom, IProgress<string> progress, CancellationToken cancel)
    {
        var routes = DownloadRoutes(new Uri(mod.DirectZipUrl), custom);
        string temp = NewTemp();
        string zip = Path.Combine(temp, mod.Id.Length == 0 ? "download.zip" : Part(mod.Id) + ".zip");
        var errors = new List<string>();
        try
        {
            foreach (Uri route in routes)
            {
                cancel.ThrowIfCancellationRequested();
                if (progress != null) progress.Report("正在下载 · " + route.Host);
                try
                {
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(8));
                        using (var response = await ModHttp.GetAsync(route, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                        using (timeout.Token.Register(response.Dispose))
                        {
                            response.EnsureSuccessStatusCode();
                            if (response.Content.Headers.ContentLength > Limit) throw new InvalidDataException("超过 512 MiB。");
                            using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var output = new FileStream(zip, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                                await CopyWeb(stream, output, Limit, timeout.Token).ConfigureAwait(false);
                        }
                    }
                    var package = await Task.Run(() => PrepareZip(zip), cancel).ConfigureAwait(false);
                    return package;
                }
                catch (Exception error)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (!(error is HttpRequestException || error is IOException || error is InvalidDataException || error is OperationCanceledException || error is ObjectDisposedException)) throw;
                    errors.Add(route.Host + " · " + (error is OperationCanceledException ? "超时" : error.Message));
                    if (progress != null) progress.Report("当前线路不可用，正在切换 · " + route.Host);
                }
            }
            throw new IOException("下载线路均未返回可安装的 ZIP。\n" + String.Join("\n", errors));
        }
        finally { CleanTemp(temp); }
    }

    static async Task CopyWeb(Stream input, Stream output, long max, CancellationToken cancel)
    {
        var buffer = new byte[65536];
        long total = 0;
        int count;
        while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancel).ConfigureAwait(false)) != 0)
        {
            total += count;
            if (total > max) throw new InvalidDataException("数据超过大小限制。");
            await output.WriteAsync(buffer, 0, count, cancel).ConfigureAwait(false);
        }
        cancel.ThrowIfCancellationRequested();
    }
}
