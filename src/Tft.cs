using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnalisadorLoL;

/// <summary>Campeão da composição: estrelas recomendadas e itens (só quem carrega item).</summary>
public record TftUnit(string Key, int Stars, bool Core, string[] Items);
public record TftDeck(string Id, string Name, string Tier, double AvgPlace, double Top4, double Win, double Pick, int Games, TftUnit[] Units, Dictionary<string, int> Traits);
public record TftMeta(string Patch, DateTime Updated, List<TftDeck> Decks);

/// <summary>Role: função no jogo (ADCarry, APTank…).</summary>
public record TftChampInfo(string Name, int Cost, string Icon, string Role);
/// <summary>From: os dois componentes que formam o item.</summary>
public record TftItemInfo(string Name, string Icon, string[] From);
/// <summary>Steps: quantidade mínima e estilo (1 bronze, 3 prata, 4 único, 5 ouro, 6 prismático) de cada nível.</summary>
public record TftTraitInfo(string Name, string Icon, bool Unique, int[][] Steps);
public record TftNames(Dictionary<string, TftChampInfo> Champs, Dictionary<string, TftItemInfo> Items, Dictionary<string, TftTraitInfo> Traits)
{
    public Dictionary<string, TftAugmentInfo> Augments { get; init; } = [];
    /// <summary>Patch dos aprimoramentos (vazio se a lista não pôde ser baixada).</summary>
    public string Patch { get; init; } = "";
}

/// <summary>
/// Teamfight Tactics: composições do op.gg (pela interface que ele publica para outros programas) e nomes/ícones em
/// português do Community Dragon. Só baixa quando a tela do TFT é aberta. Sem taxa de aprimoramentos (a Riot não permite).
/// </summary>
public sealed partial class MetaService
{
    const string OpGgMcp = "https://mcp-api.op.gg/mcp";
    const string CDragonGame = "https://raw.communitydragon.org/latest/game/";

    readonly SemaphoreSlim tftGate = new(1, 1);
    TftNames? tftNames;
    DateTime tftNamesAt = DateTime.MinValue;

    public async Task<object?> GetTftAsync()
    {
        var m = await Cached("tft_composicoes", "", ParseTft, FetchTftAsync);
        if (m == null) return null;
        var names = await TftNamesAsync(m);
        if (names == null) return null;
        var picks = m.Decks.ToDictionary(d => d.Id, d => TftAugments.For(d, names));
        var used = picks.Values.SelectMany(p => p.Values).SelectMany(p => p).Select(p => p.Id).ToHashSet();
        return new
        {
            patch = m.Patch, updated = m.Updated, decks = m.Decks, champs = names.Champs, items = names.Items, traits = names.Traits, picks,
            augments = names.Augments.Where(a => used.Contains(a.Key)).ToDictionary(a => a.Key, a => new { a.Value.Name, a.Value.Icon, a.Value.Desc }),
        };
    }

    /// <summary>Chama uma ferramenta da interface pública do op.gg e devolve o texto (JSON) da resposta.</summary>
    async Task<string> AskOpGg(string tool)
    {
        var ask = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"" + tool + "\",\"arguments\":{\"lang\":\"pt_BR\"}}}";
        using var req = new HttpRequestMessage(HttpMethod.Post, OpGgMcp) { Content = new StringContent(ask, System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Accept.ParseAdd("text/event-stream");
        using var resp = await web.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var txt = await resp.Content.ReadAsStringAsync();
        // A resposta pode vir como JSON puro ou como evento ("data: {…}")
        if (!txt.StartsWith('{')) txt = txt.Split('\n').First(l => l.StartsWith("data:"))[5..];
        return JsonNode.Parse(txt)!["result"]!["content"]![0]!["text"]!.GetValue<string>();
    }

    async Task<string> FetchTftAsync()
    {
        var inner = await AskOpGg("tft_list_meta_decks");
        // Resposta de erro ou vazia não vai para o cache (fica valendo a lista anterior)
        if (ParseTft(JsonNode.Parse(inner)!).Decks.Count == 0) throw new InvalidOperationException("lista de composições vazia");
        return inner;
    }

    static TftMeta ParseTft(JsonNode node)
    {
        var md = node["metadata"];
        var decks = new List<TftDeck>();
        foreach (var d in node["data"]!.AsArray())
        {
            var st = d!["stat"]!;
            var l = st["label"]!;
            var units = d["units"]!.AsArray().Select(u => new TftUnit(u!["key"]!.GetValue<string>(), I(u["tier"]), u["isCore"]?.GetValue<bool>() == true,
                (u["items"] as JsonArray ?? []).Select(i => i!.GetValue<string>()).ToArray())).ToArray();
            decks.Add(new TftDeck(d["id"]!.GetValue<string>(), (d["name"] as JsonObject)?.FirstOrDefault().Value?.GetValue<string>() ?? "",
                st["opTier"]?.GetValue<string>() ?? "", D(l["avgPlacement"]), D(l["top4Rate"]), D(l["winRate"]), D(l["pickRate"]), I(l["compsCount"]), units,
                (d["traits"] as JsonObject ?? []).ToDictionary(t => t.Key, t => I(t.Value))));
        }
        return new TftMeta(md?["patch"]?.GetValue<string>() ?? "",
            DateTime.TryParse(md?["gameStatDateTime"]?.GetValue<string>(), out var at) ? at : DateTime.Now, decks);
    }

    /// <summary>
    /// Nomes e ícones só do que as composições usam (mais os aprimoramentos: uns 200 KB em disco). O arquivo de origem é grande (2,7 MB comprimido),
    /// então só é baixado de novo quando aparece algo desconhecido ou no patch novo, no máximo a cada 6 h.
    /// </summary>
    async Task<TftNames?> TftNamesAsync(TftMeta m)
    {
        var champs = m.Decks.SelectMany(d => d.Units).Select(u => u.Key).ToHashSet();
        var items = m.Decks.SelectMany(d => d.Units).SelectMany(u => u.Items).ToHashSet();
        var traits = m.Decks.SelectMany(d => d.Traits.Keys).ToHashSet();
        bool Complete(TftNames n) => n.Patch == m.Patch && champs.All(n.Champs.ContainsKey) && items.All(n.Items.ContainsKey) && traits.All(n.Traits.ContainsKey);

        var file = Path.Combine(Paths.Cache, "tft-nomes.json");
        await tftGate.WaitAsync();
        try
        {
            if (tftNames == null && File.Exists(file))
                try { tftNames = JsonSerializer.Deserialize<TftNames>(await File.ReadAllTextAsync(file), Json.Opts); } catch { }
            if (tftNames != null && (Complete(tftNames) || DateTime.UtcNow - tftNamesAt < MetaTtl)) return tftNames;
            try
            {
                tftNames = await DownloadTftNames(champs, items, traits, m.Patch);
                tftNamesAt = DateTime.UtcNow;
                Directory.CreateDirectory(Paths.Cache);
                await File.WriteAllTextAsync(file, JsonSerializer.Serialize(tftNames, Json.Opts));
            }
            catch (Exception ex) { Log.Write("TFT, nomes: " + ex.Message); }
            return tftNames;
        }
        finally { tftGate.Release(); }
    }

    async Task<TftNames> DownloadTftNames(HashSet<string> champs, HashSet<string> items, HashSet<string> traits, string patch)
    {
        static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static string Icon(string path) => path.Length == 0 ? "" : CDragonGame + path.ToLowerInvariant().Replace(".tex", ".png").Replace(".dds", ".png");
        JsonNode? augs = null;
        try { augs = JsonNode.Parse(await AskOpGg("tft_list_augments")); } catch (Exception ex) { Log.Write("TFT, aprimoramentos: " + ex.Message); }
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var stream = await web.GetStreamAsync("https://raw.communitydragon.org/latest/cdragon/tft/pt_br.json", cts.Token);
        using var doc = await JsonDocument.ParseAsync(stream, default, cts.Token);
        var root = doc.RootElement;
        var r = new TftNames([], [], []);

        var all = new Dictionary<string, JsonElement>();
        foreach (var it in root.GetProperty("items").EnumerateArray()) all[Str(it, "apiName")] = it;
        void AddItem(string id)
        {
            if (r.Items.ContainsKey(id) || !all.TryGetValue(id, out var it)) return;
            var from = it.TryGetProperty("composition", out var c) && c.ValueKind == JsonValueKind.Array ? c.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray() : [];
            r.Items[id] = new TftItemInfo(Str(it, "name"), Icon(Str(it, "icon")), from);
            foreach (var f in from) AddItem(f);
        }
        foreach (var id in items) AddItem(id);

        // O set das composições: o que tem mais campeões delas
        var set = root.GetProperty("setData").EnumerateArray()
            .OrderByDescending(s => s.GetProperty("champions").EnumerateArray().Count(c => champs.Contains(Str(c, "apiName")))).First();
        foreach (var c in set.GetProperty("champions").EnumerateArray())
            if (Str(c, "apiName") is var id && champs.Contains(id))
                r.Champs[id] = new TftChampInfo(Str(c, "name"), c.GetProperty("cost").GetInt32(), Icon(Str(c, "tileIcon") is { Length: > 0 } t ? t : Str(c, "squareIcon")), Str(c, "role"));
        foreach (var t in set.GetProperty("traits").EnumerateArray())
            if (Str(t, "apiName") is var id && traits.Contains(id))
                r.Traits[id] = new TftTraitInfo(Str(t, "name"), Icon(Str(t, "icon")), id.Contains("UniqueTrait"),
                    t.GetProperty("effects").EnumerateArray().Select(e => new[] { e.GetProperty("minUnits").GetInt32(), e.GetProperty("style").GetInt32() }).ToArray());
        if (augs == null) return r;
        try
        {
            return r with
            {
                Patch = patch,
                Augments = TftAugments.Parse(augs, all, set.GetProperty("champions").EnumerateArray().Select(c => Str(c, "name")).Where(x => x.Length > 0).ToArray(),
                    r.Items.ToDictionary(i => i.Key, i => i.Value.Name)),
            };
        }
        catch (Exception ex) { Log.Write("TFT, aprimoramentos: " + ex.Message); return r; } // formato mudou: as composições continuam
    }
}
