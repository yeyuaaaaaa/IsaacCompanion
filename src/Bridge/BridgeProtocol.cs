using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

internal static class BridgeFields
{
    static readonly Regex Word = new Regex(@"^[A-Za-z][A-Za-z0-9_]*=[A-Za-z0-9_,.?:-]+$", RegexOptions.CultureInvariant);
    public static Dictionary<string, string> Parse(string payload)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (payload.Length > 9000) return values;
        foreach (string word in payload.Split(' '))
        {
            if (!Word.IsMatch(word)) { values.Clear(); return values; }
            int split = word.IndexOf('=');
            string key = word.Substring(0, split);
            if (values.ContainsKey(key)) { values.Clear(); return values; }
            values.Add(key, word.Substring(split + 1));
        }
        return values;
    }
    public static string Get(IDictionary<string, string> values, string key)
    {
        string text;
        return values.TryGetValue(key, out text) ? text : "";
    }
    // DATA_V3, the fresh token/run and live safety heartbeat authorize mutations.
    // The human-readable bridge release number never grants or denies permission.
    public static bool IsProtocolHello(IDictionary<string,string> values,bool tokenVerified)
    {
        return tokenVerified&&Get(values,"event")=="hello"&&Regex.IsMatch(Get(values,"run"),@"^[0-9]{1,10}-[0-9]{1,10}$");
    }
    public static int Number(IDictionary<string, string> values, string key, int fallback)
    {
        int number;
        return Int32.TryParse(Get(values, key), NumberStyles.None, CultureInfo.InvariantCulture, out number) ? number : fallback;
    }
}

internal sealed partial class PanelWindow
{
    string bridgeV3Run = "";
    AdvancedRoom advancedRoom, renderedRoomAdvice;
    DateTime advancedRoomSeen, grantFeedbackUntil;
    string recentGrantFeedback = "";

    void PublishGrantFeedback()
    {
        recentGrantFeedback = grantMessage;
        grantFeedbackUntil = DateTime.UtcNow.AddSeconds(7);
        RefreshConnectionState();
    }

    string FooterHint(string normal)
    {
        return DateTime.UtcNow < grantFeedbackUntil ? recentGrantFeedback : normal;
    }
    bool HasV3 { get { return bridgeV3Run.Length != 0 && bridgeV3Run == grantRunKey; } }

    void ResetAdvancedBridge()
    {
        ResetSafety();
        ClearRoomIntel();
        modCatalog.ResetLive();
        bridgeV3Run = "";
        bridgeFireRateSupported=false;
        runConditions=new RunConditions();runCharacterNotice="";runCharacterNoticeUntil=DateTime.MinValue;
        menuPlayer = -1; menuSeen = DateTime.MinValue;
        advancedRoom = renderedRoomAdvice = null;
        advancedRoomSeen = DateTime.MinValue;
    }

    bool ReadAdvancedBridge(string text)
    {
        const string prefix = "DATA_V3 ";
        if (!text.StartsWith(prefix, StringComparison.Ordinal)) return false;
        var data = BridgeFields.Parse(text.Substring(prefix.Length));
        if (BridgeFields.Get(data,"event") == "menu") { ReadMenuTelemetry(data); if(linked&&!readingInitialLog)ObserveSaveMenu(); return true; }
        string key = BridgeFields.Get(data, "run");
        string eventName = BridgeFields.Get(data, "event");
        bool currentToken = linked && !readingInitialLog && nonce.Length == 8 && BridgeFields.Get(data, "token") == nonce;
        if (BridgeFields.IsProtocolHello(data,currentToken))
        {
            if (bridgeV3Run != key)
            {
                ResetAdvancedBridge();
                grantRunKey = key;
                ClearGrant("");
            }
            bridgeV3Run = key;
            bridgeEdition = BridgeFields.Get(data, "edition");
            bridgeFireRateSupported=BridgeFields.Get(data,"fireRate")=="1";
            ObserveAutomaticTrackingRun(key,BridgeFields.Get(data,"continuing")=="1");
            ObserveSaveRun(key);
            RefreshSafetyControls();
        }
        if (key.Length == 0 || key != grantRunKey) return true;
        bool live = currentToken;
        switch (eventName)
        {
            case "summary":
                if (live) { ObserveFinalRunReport(data); ObserveSaveSummary(key); }
                break;
            case "safety":
                if (live && HasV3) { ObserveRunConditions(data); ObserveSafety(BridgeFields.Get(data, "mode")); }
                break;
            case "modbegin":
                if (live) modCatalog.Begin(BridgeFields.Number(data, "count", -1));
                break;
            case "modend":
                if (live && BridgeFields.Get(data, "complete") == "1") FinishModReport(BridgeFields.Number(data, "count", -1));
                break;
            case "moditem":
                if (live) ReadModEntry(data);
                break;
            case "action":
                if (live) ReadActionReply(data);
                break;
            case "intel":
                if (live && ready) ObserveRoomIntel(data);
                break;
            case "room":
                if (linked && ready && !readingInitialLog && BridgeFields.Get(data, "token") == nonce)
                {
                    RoomSnapshot snapshot = RoomSnapshot.ParseNamed(data, nonce, grantRunKey);
                    if (snapshot == null) return true;
                    if (snapshot.RevealedBlind && (!MutationAllowed || userSettings.RespectBlind || !revealBlind)) snapshot = snapshot.Concealed();
                    ObserveRoom(snapshot);
                    var observed = AdvancedRoom.Read(data);
                    if (advancedRoom == null || advancedRoom.Signature != observed.Signature) advancedRoom = observed;
                    advancedRoomSeen = DateTime.UtcNow;
                }
                break;
            case "grant":
                if (linked && BridgeFields.Get(data, "token") == nonce)
                    ReadGrantReply(new[] { nonce, "GRANT", BridgeFields.Get(data, "ticket"), BridgeFields.Get(data, "result") });
                break;
        }
        return true;
    }

    string FormatV3Command(int counter)
    {
        string data = String.Format(CultureInfo.InvariantCulture,
            "ISAAC_PANEL_3 token={0} tick={1} revision={2} mask={3} speed={4}", nonce, counter, revision, mask, pace);
        if (bridgeFireRateSupported) data += " fireRate=" + fireRate;
        if (HasV3 && MutationAllowed && !userSettings.RespectBlind && revealBlind) data += " revealblind=1";
        if (pendingItem == 0 || !HasV3) return AppendActionCommand(data);
        if (!GrantStillPending()) return data;
        string kind = pendingKind == 0 ? "collectible" : pendingKind == 1 ? "trinket" : "card";
        return data + String.Format(CultureInfo.InvariantCulture, " ticket={0} kind={1} id={2} run={3}", grantTicket, kind, pendingItem, grantRunKey);
    }
}

internal sealed partial class RoomSnapshot
{
    public static RoomSnapshot ParseNamed(Dictionary<string, string> fields, string nonce, string runKey)
    {
        if (nonce.Length != 8 || BridgeFields.Get(fields, "token") != nonce || BridgeFields.Get(fields, "run") != runKey) return null;
        var ids = ParseItems(BridgeFields.Get(fields, "ids"), 128, 1000000, true);
        if (ids == null) return null;
        string floorText = BridgeFields.Get(fields, "floor");
        bool revealed = BridgeFields.Get(fields, "revealedblind") == "1";
        if (floorText.Length == 0) return new RoomSnapshot(runKey, ids, revealedBlind: revealed);
        uint floor, seed;
        int index, stage, stageType, bombs, keys, phase, type;
        if (!UInt32.TryParse(floorText, NumberStyles.None, CultureInfo.InvariantCulture, out floor)
            || !Int32.TryParse(BridgeFields.Get(fields, "index"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out index) || index < -1 || index > 2048
            || !UInt32.TryParse(BridgeFields.Get(fields, "seed"), NumberStyles.None, CultureInfo.InvariantCulture, out seed)
            || !ParseBounded(BridgeFields.Get(fields, "stage"), 99, out stage) || !ParseBounded(BridgeFields.Get(fields, "stageType"), 32, out stageType)
            || !ParseBounded(BridgeFields.Get(fields, "bombs"), 9999, out bombs) || !ParseBounded(BridgeFields.Get(fields, "keys"), 9999, out keys)
            || !ParseBounded(BridgeFields.Get(fields, "phase"), 2, out phase) || !ParseBounded(BridgeFields.Get(fields, "roomType"), 128, out type)) return null;
        string ownedText = BridgeFields.Get(fields, "owned");
        int[] owned = ownedText.Length == 0 || ownedText == "?" ? null : ParseItems(ownedText, 732, 732, false);
        if (owned == null && ownedText.Length > 0 && ownedText != "?") return null;
        return new RoomSnapshot(runKey, ids, index, floor, seed, stage, stageType, bombs, keys, owned, phase, type, true, revealed);
    }
}
