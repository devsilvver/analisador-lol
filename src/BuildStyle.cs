namespace AnalisadorLoL;

/// <summary>
/// Campeão com duas builds (ex.: Shaco de magia ou de letalidade): a página de runas e os itens têm de ser do mesmo estilo.
/// Fora desses campeões nada muda.
/// </summary>
public static class BuildStyle
{
    public const string Ap = "ap", Ad = "ad";
    /// <summary>Fatia mínima dos jogos (nos itens e nas runas) para o segundo estilo contar.</summary>
    const double MinShare = 0.08;

    // Medido no op.gg: runas usadas quase só por campeões de magia ou quase só pelos de dano físico
    static readonly HashSet<int> ApRunes = [8229, 8214, 8992, 8210, 8226, 8237, 8126];
    static readonly HashSet<int> AdRunes = [9923, 8008, 8005, 8021, 8232, 9103, 9104, 8014];
    static readonly HashSet<int> StrongAp = [8210, 8226, 8237];
    const int HasteShard = 5007, AttackSpeedShard = 5005;

    static string? Of(int ap, int ad) => ap > ad ? Ap : ad > ap ? Ad : null;

    public static string? Of(RunePage r)
    {
        var ids = r.Primary.Concat(r.Secondary).ToList();
        var offense = r.Shards.FirstOrDefault();
        // A runa principal e as de feitiçaria pesam mais; um sinal fraco sozinho (ex.: Golpe de Misericórdia na Katarina) não decide
        int Count(HashSet<int> set) => ids.Count(set.Contains) + (set.Contains(ids.FirstOrDefault()) ? 1 : 0);
        var ap = Count(ApRunes) + ids.Count(StrongAp.Contains) + (offense == HasteShard ? 1 : 0);
        var ad = Count(AdRunes) + (offense == AttackSpeedShard ? 1 : 0);
        return Math.Abs(ap - ad) < 2 ? null : Of(ap, ad);
    }

    public static string? Of(IReadOnlyDictionary<int, ItemInfo> items, IEnumerable<int> ids)
    {
        int ap = 0, ad = 0;
        foreach (var id in ids)
        {
            if (!items.TryGetValue(id, out var it)) continue;
            var magic = it.Tags.Contains("SpellDamage") || it.Tags.Contains("MagicPenetration");
            if (magic && it.Tags.Contains("Damage")) continue; // híbrido (ex.: Guinsoo, Terminus) serve aos dois
            if (magic) ap++;
            else if (it.Tags.Contains("Damage") || it.Tags.Contains("CriticalStrike") || it.Tags.Contains("AttackSpeed") || it.Tags.Contains("ArmorPenetration")) ad++;
        }
        return Of(ap, ad);
    }

    static bool Fits(string? a, string? b) => a == null || b == null || a == b;

    /// <summary>O campeão tem mesmo as duas builds (magia e dano físico), nos itens e nas runas.</summary>
    static bool Dual(IReadOnlyDictionary<int, ItemInfo> items, ChampionBuild general)
    {
        static bool Both<T>(IEnumerable<T> list, Func<T, string?> style, Func<T, int> play)
        {
            double total = list.Sum(play);
            return total > 0 && new[] { Ap, Ad }.All(s => list.Where(x => style(x) == s).Sum(play) >= MinShare * total);
        }
        return Both(general.Core, c => Of(items, c.Ids), c => c.Play) && Both(general.Runes, Of, r => r.Play);
    }

    /// <summary>
    /// Marca o estilo das runas e dos itens se o campeão tiver mesmo os dois. <paramref name="general"/>: a build com mais jogos, para medir isso.
    /// </summary>
    public static ChampionBuild Tag(IReadOnlyDictionary<int, ItemInfo> items, ChampionBuild b, ChampionBuild general)
    {
        if (!Dual(items, general)) return b;
        ItemSet[] Mark(ItemSet[] l) => l.Select(x => x with { Style = Of(items, x.Ids) }).ToArray();
        return b with
        {
            Runes = b.Runes.Select(r => r with { Style = Of(r) }).ToArray(),
            Core = Mark(b.Core), Boots = Mark(b.Boots), Late = Mark(b.Late), Starters = Mark(b.Starters),
        };
    }

    /// <summary>Itens do estilo pedido na frente (os outros ficam no fim: a tela troca quando você escolhe outra página de runas).</summary>
    public static ChampionBuild Order(ChampionBuild b, string? style)
    {
        if (style == null) return b;
        ItemSet[] By(ItemSet[] l) => l.OrderBy(x => x.Style == style ? 0 : x.Style == null ? 1 : 2).ToArray();
        ItemSet[] Compat(ItemSet[] l) => l.OrderBy(x => Fits(x.Style, style) ? 0 : 1).ToArray();
        return b with { Core = By(b.Core), Boots = Compat(b.Boots), Late = Compat(b.Late), Starters = Compat(b.Starters) };
    }

    /// <summary>A build para uma página de runas: só com itens que combinam com ela (o que vai para a loja e para a tela da partida).</summary>
    public static ChampionBuild For(ChampionBuild b, string? style)
    {
        if (style == null) return b;
        ItemSet[] Only(ItemSet[] l) => l.Where(x => Fits(x.Style, style)).ToArray() is { Length: > 0 } ok ? ok : l;
        b = Order(b, style);
        return b with { Core = Only(b.Core), Boots = Only(b.Boots), Late = Only(b.Late), Starters = Only(b.Starters) };
    }

    /// <summary>
    /// As 3 primeiras páginas são opções de verdade: a melhor e, em seguida, as melhores com outra runa principal; se faltar, com outra
    /// árvore secundária (o op.gg repete quase a mesma página, trocando só uma runa menor). Página rara só entra se faltar
    /// outra, e a que não combina com os itens do campeão (ex.: Cometa no Kog'Maw de ataque) não entra.
    /// </summary>
    public static RunePage[] Options(IReadOnlyDictionary<int, ItemInfo> items, IReadOnlyList<RunePage> runes, ChampionBuild general)
    {
        if (runes.Count == 0) return [];
        var cores = general.Core;
        // Só nesse sentido: runa de ataque com itens de magia é comum (Kayle, Teemo, Katarina)
        var avoid = !Dual(items, general) && cores.Where(c => Of(items, c.Ids) == Ad).Sum(c => c.Play) >= cores.Sum(c => c.Play) * 0.5 ? Ap : null;
        var min = runes.Max(r => r.Play) * 0.04;
        var fits = runes.Where(r => r.Primary.Length > 0 && (r == runes[0] || avoid == null || Of(r) != avoid)).ToList();
        var usable = fits.Where(r => r == runes[0] || r.Play >= min).ToList();
        // A mesma runa principal nos dois estilos (ex.: Colheita no Shaco): vale a versão mais jogada do campeão
        var played = general.Runes.GroupBy(RuneKey.Of).ToDictionary(g => g.Key, g => g.Max(r => r.Play));
        var top = usable.GroupBy(r => r.Primary[0]).Take(3)
            .Select(g => g.First() == runes[0] || !Dual(items, general) ? g.First() : g.MaxBy(r => played.GetValueOrDefault(RuneKey.Of(r)))!).ToList();
        // Faltou opção: outra árvore secundária; depois, página pouco jogada; por fim, variação da mesma página
        foreach (var r in usable.DistinctBy(r => (r.Primary[0], r.SubStyle)).Concat(fits.DistinctBy(r => (r.Primary[0], r.SubStyle))).Concat(fits))
            if (top.Count < 3 && top.All(x => RuneKey.Of(x) != RuneKey.Of(r))) top.Add(r);
        return top.Concat(runes.Where(r => !top.Contains(r))).ToArray();
    }

    /// <summary>Build geral (sem oponente): a página mais usada manda e os itens a acompanham.</summary>
    public static ChampionBuild? General(IReadOnlyDictionary<int, ItemInfo> items, ChampionBuild? b)
    {
        if (b == null || b.Runes.Length == 0) return b;
        b = Tag(items, b, b);
        return Order(b with { Runes = Options(items, b.Runes, b) }, b.Runes[0].Style);
    }
}
