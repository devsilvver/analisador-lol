using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AnalisadorLoL;

/// <summary>
/// Aprimoramento do TFT, já com o que interessa para combinar: características que reforça, campeões e itens que cita,
/// quantos campeões da característica exige/aceita, se favorece 3 estrelas (Reroll) ou nível (Xp) e o tipo de dano.
/// </summary>
public record TftAugmentInfo(string Name, string Tier, string Icon, string Desc, string[] Traits, string[] Champs, string[] Items, int Min, int Max, bool Reroll, bool Xp, string Damage);
public record TftAugmentPick(string Id, string Why);

/// <summary>
/// Quais aprimoramentos combinam com cada composição. É só pela descrição e pelos dados do jogo: a Riot não permite
/// mostrar taxa de vitória nem posição média de aprimoramento, e nada aqui usa esse tipo de número.
/// </summary>
public static partial class TftAugments
{
    public static readonly string[] Tiers = ["silver", "gold", "prism"];
    /// <summary>Imagens como aparecem na partida (as do Community Dragon são máscaras em azul e rosa). Liberado na CSP do index.html.</summary>
    const string Images = "https://c-tft-api.op.gg/";
    const int PerTier = 4, PerReason = 2;

    /// <summary>Texto comparável: sem marcação, minúsculo e no singular ("Bastões Desnecessariamente Grandes" = "Bastão … Grande").</summary>
    static string Norm(string s) => " " + string.Join(' ', Word().Matches(Clean(s).ToLowerInvariant()).Select(m => m.Value.Trim('.'))
        .Select(w => w.EndsWith("ões") ? w[..^3] + "ão" : w.TrimEnd('s'))) + " ";
    public static string Clean(string s) => Spaces().Replace(Markup().Replace(s, " ").Replace("%%", "%"), " ").Replace(" .", ".").Trim();

    [GeneratedRegex(@"[\w'./]+")] private static partial Regex Word();
    [GeneratedRegex(@"<[^>]+>|&nbsp;|%i:\w+%")] private static partial Regex Markup();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"\((\d)\) ativa")] private static partial Regex Active();
    [GeneratedRegex(@"em campo (\d) ou menos")] private static partial Regex AtMost();

    /// <param name="rows">Lista do op.gg (id, descrição, nome, raridade, imagem).</param>
    /// <param name="all">Itens e aprimoramentos do Community Dragon.</param>
    public static Dictionary<string, TftAugmentInfo> Parse(JsonNode list, Dictionary<string, JsonElement> all, string[] champNames, Dictionary<string, string> itemNames)
    {
        static string[] Strs(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : [];
        var items = itemNames.Select(i => (i.Key, Text: Norm(i.Value))).ToArray();
        var champs = champNames.Distinct().Select(n => (n, Rx: new Regex($@"(?<!\w){Regex.Escape(n)}(?!\w)"))).ToArray();
        var r = new Dictionary<string, TftAugmentInfo>();
        foreach (var row in list["rows"]!.AsArray())
        {
            var id = row![0]!.GetValue<string>();
            if (!all.TryGetValue(id, out var it)) continue; // fora dos dados do jogo: sem características
            var desc = Clean(row[1]?.GetValue<string>() ?? "");
            var text = Norm(desc);
            var tags = Strs(it, "tags");
            bool ad = text.Contains(" dano de ataque "), ap = text.Contains(" poder de habilidade ");
            r[id] = new TftAugmentInfo(row[2]!.GetValue<string>(), row[3]!.GetValue<string>(), row[4]?.GetValue<string>() is { } img && img.StartsWith(Images) ? img : "", desc,
                Strs(it, "associatedTraits"), champs.Where(c => c.Rx.IsMatch(desc)).Select(c => c.n).ToArray(), items.Where(i => text.Contains(i.Text)).Select(i => i.Key).ToArray(),
                Active().Match(desc) is { Success: true } a ? int.Parse(a.Groups[1].Value) : id.Contains("PrismaticTour") ? 5 : 3,
                AtMost().Match(desc) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 99,
                tags.Contains("Augment.Category.Reroll"), tags.Contains("Augment.Property.GrantsXP"), ad == ap ? "" : ad ? "AD" : "AP");
        }
        return r;
    }

    public static Dictionary<string, TftAugmentPick[]> For(TftDeck d, TftNames n)
    {
        TftChampInfo? Champ(TftUnit u) => n.Champs.GetValueOrDefault(u.Key);
        bool Tank(TftUnit u) => Champ(u)?.Role.Contains("Tank") == true;
        var carry = d.Units.Where(u => u.Items.Length > 0).OrderByDescending(u => u.Core).ToList();
        var need = carry.SelectMany(u => u.Items).SelectMany(i => n.Items.GetValueOrDefault(i)?.From ?? []).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var top = need.OrderByDescending(c => c.Value).Take(3).ToList();
        var dealers = d.Units.Where(u => u.Core && !Tank(u)).Select(u => Champ(u)?.Role ?? "").ToList();
        var damage = Math.Sign(dealers.Count(r => r.StartsWith("AD")) - dealers.Count(r => r.StartsWith("AP"))) switch { 1 => "AD", -1 => "AP", _ => "-" };
        bool reroll = d.Units.Count(u => u.Stars >= 3) >= 3, late = d.Units.Length >= 9;

        (int score, string why) Best(TftAugmentInfo a)
        {
            (int, string) best = (0, "");
            void Add(int s, string w) { if (s > best.Item1) best = (s, w); }
            if (a.Traits.Length > 0)
            {
                foreach (var t in a.Traits)
                    if (d.Traits.GetValueOrDefault(t) is var c && c >= a.Min && c <= a.Max && n.Traits.TryGetValue(t, out var info)) Add(60 + c * 5 + (a.Min > 3 ? 5 : 0), a.Min > 3 ? $"Este time chega a {info.Name} ({c})" : $"Reforça {info.Name} ({c})");
                return best;
            }
            if (a.Champs.Length > 0)
            {
                var us = a.Champs.Select(c => d.Units.FirstOrDefault(u => Champ(u)?.Name == c)).ToList();
                if (us.All(u => u != null) && us.Any(u => u!.Items.Length > 0)) Add(us.Any(u => u!.Core) ? 90 : 55, $"Feito para {string.Join(" e ", a.Champs)}");
                return best;
            }
            foreach (var u in carry)
                foreach (var i in u.Items.Where(a.Items.Contains))
                    Add(Tank(u) ? 32 : u.Core ? 52 : 40, $"{n.Items[i].Name}: item de {Champ(u)?.Name}");
            foreach (var (c, count) in top)
                if (a.Items.Contains(c)) Add(18 + count * 3, $"Dá {n.Items[c].Name} (usa {count})");
            if (reroll && a.Reroll) Add(34, "Ajuda a chegar nas 3 estrelas");
            if (late && a.Xp) Add(30, "Ajuda a chegar no nível alto");
            if (a.Damage == damage) Add(22, damage == "AD" ? "Aumenta o dano físico do time" : "Aumenta o dano mágico do time");
            return best;
        }

        var ranked = n.Augments.Select(a => (a.Key, a.Value, Best: Best(a.Value))).Where(x => x.Best.score > 0)
            .OrderByDescending(x => x.Best.score).ThenBy(x => x.Value.Name, StringComparer.Ordinal).ToList();
        return Tiers.ToDictionary(t => t, t =>
        {
            var seen = new HashSet<string>();
            var reasons = new Dictionary<string, int>();
            // "+" e "++" são o mesmo aprimoramento com prêmio maior: basta um
            return ranked.Where(x => x.Value.Tier == t && seen.Add(x.Value.Name.Replace("+", "")) && (reasons[x.Best.why] = reasons.GetValueOrDefault(x.Best.why) + 1) <= PerReason)
                .Take(PerTier).Select(x => new TftAugmentPick(x.Key, x.Best.why)).ToArray();
        });
    }
}
