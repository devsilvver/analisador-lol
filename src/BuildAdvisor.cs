namespace AnalisadorLoL;

/// <summary>
/// Escolhe runas e itens com duas prioridades (pedido do usuário, 08/12/2026):
/// 1º o confronto direto com o oponente de rota (build do op.gg só das partidas contra ele, com peso 75%);
/// 2º o time inimigo inteiro (dano físico/mágico, cura, tanques, controle), que só desempata opções próximas.
/// A amostra contra um campeão é pequena: cada taxa é suavizada em direção à da build geral, e a popularidade
/// conta um pouco para não escolher uma opção rara que deu sorte.
/// </summary>
public sealed class BuildAdvisor(MetaService meta)
{
    const double VsWeight = 0.75;   // peso do confronto direto (o resto vai para a build geral)
    const int KVs = 250, KGen = 300; // jogos "imaginários" da suavização (contra o oponente / geral)
    const double Pop = 0.05;        // bônus de popularidade (raiz da parcela de escolha)
    const double MinVsShare = 0.04, MinGenShare = 0.03; // opções mais raras que isto ficam no fim (taxa alta por acaso)
    const int MinVsGames = 40;      // menos jogos que isto contra o oponente (em cada lista): usa só a build geral
    const int MinVsOption = 20;     // opção com menos jogos que isto contra o oponente: vale só a taxa geral dela
    // Bônus do time inimigo por necessidade atendida, com teto para nunca passar por cima do confronto de rota
    const double TeamBoots = 0.035, TeamBootsMax = 0.05, TeamCore = 0.012, TeamCoreMax = 0.03, TeamLate = 0.045, TeamLateMax = 0.07;
    const string Global = "global";

    static readonly HashSet<int> AntiHeal = [3165, 3916, 3033, 3123, 6609, 3075, 3076, 3011];
    static readonly HashSet<int> VsTankItems = [3036, 3071, 3153, 3135, 6653, 3302, 6694, 3035, 4010];
    const int Steelcaps = 3047, Mercurys = 3111, Tenacity = 5013;

    /// <summary>Build geral ajustada ao oponente de rota (se a chance de ser ele for de pelo menos 50%) e ao time inimigo.</summary>
    public async Task<ChampionBuild?> GetAsync(int championId, string position, string region, string tier,
        int opponentId, double opponentChance, IReadOnlyList<PlayerView> enemies)
    {
        var general = await meta.GetBuildAsync(championId, position, region, tier);
        if (general == null) return null;
        var useOpp = opponentId > 0 && opponentId != championId && opponentChance >= 0.5;
        // Numa região só, o confronto direto tem poucos jogos: lê também o mundo todo e, em cada lista, fica com a maior amostra
        var world = useOpp ? meta.GetMatchupBuildAsync(championId, position, opponentId, Global, tier) : null;
        var local = useOpp && region != Global ? meta.GetMatchupBuildAsync(championId, position, opponentId, region, tier) : null;
        var vs = Larger(world == null ? null : await world, local == null ? null : await local);
        return Combine(general, vs, useOpp ? opponentId : 0, opponentChance, enemies);
    }

    /// <summary>Junta duas amostras do mesmo confronto: em cada lista, a que tem mais jogos (nunca soma: a mundial já inclui a região).</summary>
    static ChampionBuild? Larger(ChampionBuild? a, ChampionBuild? b)
    {
        if (a == null || b == null) return a ?? b;
        static T[] Pick<T>(T[] x, T[] y, Func<T, int> play) => y.Sum(play) > x.Sum(play) ? y : x;
        return a with
        {
            Runes = Pick(a.Runes, b.Runes, r => r.Play), Starters = Pick(a.Starters, b.Starters, s => s.Play),
            Core = Pick(a.Core, b.Core, s => s.Play), Boots = Pick(a.Boots, b.Boots, s => s.Play), Late = Pick(a.Late, b.Late, s => s.Play),
        };
    }

    /// <summary>Oponente de rota da seleção e a chance de ser ele (1 = certo ou escolhido por você).</summary>
    public static (int Id, double Chance) Opponent(ChampSelectView v) =>
        v.LaneOpponent is not { ChampionId: > 0 } o ? (0, 0) : (o.ChampionId, v.OpponentManual ? 1 : o.PositionConfidence ?? 1);

    public static List<PlayerView> Enemies(IEnumerable<Slot> slots) =>
        slots.Where(x => x.ChampionId > 0).Select(x => new PlayerView { ChampionId = x.ChampionId, Position = x.Position }).ToList();

    /// <summary>Chave do que muda a build ajustada na seleção (oponente usado + campeões inimigos).</summary>
    public static string Ctx(ChampSelectView v)
    {
        var (id, chance) = Opponent(v);
        return $"{(chance >= 0.5 ? id : 0)}|{string.Join(",", v.Enemies.Where(e => e.ChampionId > 0).Select(e => e.ChampionId).Order())}";
    }

    sealed record Need(bool Phys, bool Magic, bool Heal, bool Tanks, bool Cc, ThreatInfo T, int Known);

    ChampionBuild Combine(ChampionBuild general, ChampionBuild? vs, int oppId, double chance, IReadOnlyList<PlayerView> enemies)
    {
        var known = enemies.Where(e => e.ChampionId > 0).ToList();
        var (t, _) = Situational.Analyze(meta, new PlayerView { ChampionId = general.ChampionId, Position = general.Position }, known, null);
        // Porcentagem de dano só vale com boa parte do time conhecida; cura/tanques/controle contam por campeão
        var need = new Need(known.Count >= 3 && t.PhysicalPct >= 65, known.Count >= 3 && t.MagicPct >= 60,
            t.Healers.Count >= 2, t.Tanks.Count >= 2, t.HardCc.Count >= 3, t, known.Count);

        var notes = new List<string>();

        var rated = new Dictionary<object, (double score, bool vs, double rate)>(ReferenceEqualityComparer.Instance);
        // Runas: confronto + geral; contra muito controle, fragmento de tenacidade no lugar do de vida
        var runes = Rank(general.Runes, vs?.Runes, r => $"{r.PrimaryStyle}:{string.Join(",", r.Primary)}|{r.SubStyle}:{string.Join(",", r.Secondary)}|{string.Join(",", r.Shards)}",
            r => (r.Play, r.WinRate), _ => 0, out _, out var runesVs, rated);
        var core = Rank(general.Core, vs?.Core, s => string.Join(",", s.Ids), s => (s.Play, s.WinRate),
            s => Math.Min(TeamCoreMax, TeamCore * s.Ids.Sum(id => ItemPoints(id, need))), out var coreWhy, out var coreVs, rated);
        // Campeão com duas builds (magia e dano físico): escolhe o estilo pela melhor dupla runas + itens, nunca uma metade de cada
        string? style = null;
        var both = BuildStyle.Tag(meta.Items, general with { Runes = runes.ToArray(), Core = core.ToArray() }, general);
        if (both.Runes.Any(r => r.Style != null))
        {
            double Best<T>(IReadOnlyList<T> raw, IReadOnlyList<string?> styles, string want) =>
                raw.Where((_, i) => styles[i] == want).Select(x => rated[x!].score).DefaultIfEmpty(-9).Max();
            var rs = both.Runes.Select(r => r.Style).ToList();
            var cs = both.Core.Select(c => c.Style).ToList();
            style = new[] { BuildStyle.Ap, BuildStyle.Ad }.MaxBy(w => Best(runes, rs, w) + Best(core, cs, w))!;
            List<T> First<T>(List<T> l, List<string?> st) => l.Select((x, i) => (x, i)).OrderBy(x => st[x.i] == style ? 0 : 1).Select(x => x.x).ToList();
            var (r0, c0Old) = (runes[0], core[0]);
            // As demais páginas seguem na ordem delas: a outra opção de estilo continua disponível
            var lead = First(runes, rs)[0];
            runes = runes.OrderBy(r => ReferenceEquals(r, lead) ? 0 : 1).ToList();
            core = First(core, cs);
            if (!ReferenceEquals(runes[0], r0)) runesVs = rated[runes[0]].vs;
            if (!ReferenceEquals(core[0], c0Old)) { coreVs = rated[core[0]].vs; coreWhy = false; }
        }
        runes = runes.Select(r => rated[r] is { vs: true } x ? r with { VsRate = x.rate } : r).ToList();
        if (need.Cc)
        {
            var changed = false;
            runes = runes.Select(r =>
            {
                if (r.Shards.Length < 3 || r.Shards[2] is not (5011 or 5001)) return r;
                changed = true;
                var sh = r.Shards.ToArray(); sh[2] = Tenacity;
                return r with { Shards = sh };
            }).ToList();
            if (changed) notes.Add($"tenacidade contra {Names(need.T.HardCc)}");
        }

        var boots = Rank(general.Boots, vs?.Boots, s => s.Ids.FirstOrDefault().ToString(), s => (s.Play, s.WinRate),
            s => Math.Min(TeamBootsMax, TeamBoots * ItemPoints(s.Ids.FirstOrDefault(), need, boots: true)), out var bootsWhy, out _);
        var late = Rank(general.Late, vs?.Late, s => s.Ids.FirstOrDefault().ToString(), s => (s.Play, s.WinRate),
            s => Math.Min(TeamLateMax, TeamLate * ItemPoints(s.Ids.FirstOrDefault(), need)), out var lateWhy, out _);
        var starters = Rank(general.Starters, vs?.Starters, s => string.Join(",", s.Ids), s => (s.Play, s.WinRate), _ => 0, out _, out _);

        // Só conta como ajuste ao time quando o bônus do time mudou a 1ª opção
        if (bootsWhy && boots.FirstOrDefault()?.Ids.FirstOrDefault() is int bootId && bootId > 0)
            notes.Insert(0, $"{ItemName(bootId)}: {NeedText(bootId, need, boots: true)}");
        if (coreWhy && core.FirstOrDefault() is { } c0 && c0.Ids.Select(id => (id, p: ItemPoints(id, need))).Where(x => x.p > 0).Select(x => x.id).FirstOrDefault() is int coreId && coreId > 0)
            notes.Add($"{ItemName(coreId)}: {NeedText(coreId, need)}");
        // Itens finais: o 1º que atende ao time (fora do núcleo) e que subiu por causa dele
        var coreSet = core.FirstOrDefault()?.Ids ?? [];
        if (lateWhy && notes.Count == 0 && late.Select(s => s.Ids.FirstOrDefault()).FirstOrDefault(id => !coreSet.Contains(id) && ItemPoints(id, need) > 0) is int lateId && lateId > 0)
            notes.Add($"{ItemName(lateId)}: {NeedText(lateId, need)}");

        var parts = new List<string>();
        var opp = $"ontra {ChampName(oppId)}{(chance < 0.95 ? " (provável)" : "")} {PosText(general.Position)}";
        if (oppId > 0 && runesVs && coreVs) parts.Add("C" + opp);
        else if (oppId > 0 && runesVs) parts.Add($"Runas c{opp}, itens da build geral");
        else if (oppId > 0 && coreVs) parts.Add($"Itens c{opp}, runas da build geral");
        else if (oppId > 0) parts.Add($"Poucos jogos contra {ChampName(oppId)}: build geral");
        if (notes.Count > 0) parts.Add(parts.Count == 0 ? "Ajustada ao time: " + string.Join(", ", notes.Take(2)) : string.Join(", ", notes.Take(2)));

        var result = general with
        {
            Runes = BuildStyle.Options(meta.Items, runes, general), Boots = boots.ToArray(), Core = core.ToArray(), Late = late.ToArray(), Starters = starters.ToArray(),
            Reason = parts.Count > 0 ? string.Join(" · ", parts) : null,
            VsChampionId = runesVs ? oppId : 0, CoreVsChampionId = coreVs ? oppId : 0,
        };
        return BuildStyle.Order(BuildStyle.Tag(meta.Items, result, general), style);
    }

    static double Smooth(double wr, int play, double prior, int k) => (wr * play + prior * k) / (play + k);

    /// <summary>
    /// Ordena as opções: vantagem suavizada no confronto (75%) + na build geral (25%), mais popularidade e o bônus do time.
    /// Opção com poucos jogos contra o oponente (MinVsOption) entra só com a taxa geral dela.
    /// <paramref name="usedVs"/>: a 1ª opção foi escolhida com jogos suficientes contra o oponente.
    /// <paramref name="teamChanged"/>: o bônus do time trocou a 1ª opção. A opção devolvida traz os números do confronto quando houver.
    /// </summary>
    static List<T> Rank<T>(IReadOnlyList<T> gen, IReadOnlyList<T>? vs, Func<T, string> key, Func<T, (int play, double wr)> st,
        Func<T, double> team, out bool teamChanged, out bool usedVs,
        Dictionary<object, (double score, bool vs, double rate)>? rated = null) where T : class
    {
        // Amostra pequena contra o oponente (na lista toda ou em todas as opções): só a build geral
        if (vs != null && (vs.Sum(x => st(x).play) < MinVsGames || !vs.Any(x => st(x).play >= MinVsOption))) vs = null;
        static (double avg, long total) Base(IReadOnlyList<T>? l, Func<T, (int play, double wr)> st)
        {
            long p = 0; double w = 0;
            foreach (var x in l ?? []) { var (pl, wr) = st(x); p += pl; w += wr * pl; }
            return (p > 0 ? w / p : 0.5, p);
        }
        var (gBase, gTot) = Base(gen, st);
        var (vBase, vTot) = Base(vs, st);
        var gMap = new Dictionary<string, T>();
        foreach (var x in gen) gMap.TryAdd(key(x), x);
        var vMap = new Dictionary<string, T>();
        foreach (var x in vs ?? []) vMap.TryAdd(key(x), x);
        var keys = vMap.Keys.Concat(gMap.Keys).Distinct().ToList();

        var scored = keys.Select(k =>
        {
            gMap.TryGetValue(k, out var g);
            vMap.TryGetValue(k, out var v);
            if (v != null && st(v).play < MinVsOption) v = null;
            if (g == null && v == null) return (item: (T?)null, score: 0.0, bonus: 0.0, common: false, vs: false, rate: 0.0);
            double gAdv = 0, gShare = 0, vShare = 0;
            if (g != null) { var (pl, wr) = st(g); gAdv = Smooth(wr, pl, gBase, KGen) - gBase; gShare = gTot > 0 ? (double)pl / gTot : 0; }
            double score, rate = 0;
            if (vs is { Count: > 0 })
            {
                // A taxa da opção contra o oponente parte da taxa geral dela, deslocada pela dificuldade do confronto
                var prior = gBase + gAdv + (vBase - gBase);
                double vAdv = prior - vBase;
                if (v != null) { var (pl, wr) = st(v); vAdv = Smooth(wr, pl, prior, KVs) - vBase; vShare = vTot > 0 ? (double)pl / vTot : 0; }
                rate = vBase + vAdv;
                score = VsWeight * (vAdv + Pop * Math.Sqrt(vShare)) + (1 - VsWeight) * (gAdv + Pop * Math.Sqrt(gShare));
            }
            else score = gAdv + Pop * Math.Sqrt(gShare);
            var item = v ?? g!;
            return (item: (T?)item, score, bonus: team(item), common: vShare >= MinVsShare || gShare >= MinGenShare, vs: v != null, rate);
        }).Where(x => x.item != null).ToList();
        // Nenhuma opção comum (lista curta demais): todas concorrem
        if (!scored.Any(x => x.common)) scored = scored.Select(x => x with { common = true }).ToList();

        var withTeam = scored.OrderByDescending(x => x.common).ThenByDescending(x => x.score + x.bonus).ToList();
        var noTeam = scored.OrderByDescending(x => x.common).ThenByDescending(x => x.score).FirstOrDefault().item;
        // Opção rara não puxa a escolha do estilo
        if (rated != null) foreach (var x in withTeam) rated[x.item!] = (x.score + x.bonus - (x.common ? 0 : 1), x.vs, x.rate);
        teamChanged = withTeam.Count > 0 && !ReferenceEquals(withTeam[0].item, noTeam);
        usedVs = withTeam.Count > 0 && withTeam[0].vs;
        return withTeam.Select(x => x.item!).ToList();
    }

    /// <summary>Quantas necessidades do time inimigo o item atende (armadura, resistência mágica, anticura, contra tanques, tenacidade).</summary>
    int ItemPoints(int id, Need n, bool boots = false)
    {
        if (!meta.Items.TryGetValue(id, out var it)) return 0;
        int p = 0;
        if (n.Phys && (it.Tags.Contains("Armor") || (boots && id == Steelcaps))) p++;
        if (n.Magic && it.Tags.Contains("SpellBlock")) p++;
        if (n.Cc && (it.Tags.Contains("Tenacity") || (boots && id == Mercurys))) p++;
        if (!boots && n.Heal && AntiHeal.Contains(id)) p++;
        if (!boots && n.Tanks && (VsTankItems.Contains(id) || it.Tags.Contains("ArmorPenetration") || it.Tags.Contains("MagicPenetration"))) p++;
        return p;
    }

    string NeedText(int id, Need n, bool boots = false)
    {
        meta.Items.TryGetValue(id, out var it);
        bool Has(string tag) => it?.Tags.Contains(tag) == true;
        if (n.Phys && (Has("Armor") || (boots && id == Steelcaps))) return $"{n.T.PhysicalPct}% de dano físico";
        if (n.Cc && (Has("Tenacity") || (boots && id == Mercurys))) return "muito controle";
        if (n.Magic && Has("SpellBlock")) return $"{n.T.MagicPct}% de dano mágico";
        if (n.Heal && AntiHeal.Contains(id)) return $"cura de {Names(n.T.Healers)}";
        if (n.Tanks) return $"tanques ({Names(n.T.Tanks)})";
        return "time inimigo";
    }

    string ChampName(int id) => meta.Champions.TryGetValue(id, out var c) ? c.Name : "?";
    string ItemName(int id) => meta.Items.TryGetValue(id, out var it) ? it.Name : id.ToString();
    string Names(IEnumerable<int> ids) => string.Join(", ", ids.Take(2).Select(ChampName));

    static string PosText(string pos) => pos switch
    {
        Pos.Top => "no topo", Pos.Jungle => "na selva", Pos.Mid => "no meio", Pos.Adc => "no bot", Pos.Support => "no suporte", _ => "",
    };
}
