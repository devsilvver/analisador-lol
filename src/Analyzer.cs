using System.Globalization;
using System.Text.Json.Nodes;

namespace AnalisadorLoL;

public sealed class ChampSelectInput
{
    public required JsonNode Session { get; init; }
    public string Mode { get; init; } = AnalisadorLoL.Mode.Classic;
    public HashSet<int>? Owned { get; init; }
    public Dictionary<int, int> Mastery { get; init; } = [];
    public string? ManualPosition { get; init; }
    /// <summary>Inimigo que você marcou como oponente de rota (cellId), ou nulo para deduzir.</summary>
    public int? ManualOpponentCell { get; init; }
    /// <summary>Estilo (magia ou dano físico) da página de runas que você escolheu para o campeão, se escolheu.</summary>
    public Func<int, string?>? PickedStyle { get; init; }
    public Dictionary<string, RankInfo> RanksByPuuid { get; init; } = [];
}

public sealed class GameInput
{
    public required JsonNode Data { get; init; }
    public string Mode { get; init; } = AnalisadorLoL.Mode.Classic;
    /// <summary>Arena: jogadores por time (2 na Arena normal, 3 na "Arena 3x6"). 0 = deduzir.</summary>
    public int ArenaTeamSize { get; init; }
    /// <summary>Arena: seu time, guardado na seleção de campeões (a API da partida não informa).</summary>
    public List<ArenaMate> ArenaTeam { get; init; } = [];
    /// <summary>Arena: identificador (puuid) e campeão de cada jogador, na mesma ordem da lista da partida (vem do cliente).</summary>
    public List<(string Puuid, int ChampionId)> ArenaOrder { get; init; } = [];
    /// <summary>Rotas lembradas da seleção de campeões (campeão → rota).</summary>
    public Dictionary<int, string> KnownPositions { get; init; } = [];
    public Dictionary<string, RankInfo> RanksByRiotId { get; init; } = [];
    /// <summary>Build enviada para a loja nesta partida (campeão, rota, região, elo).</summary>
    public (int Champ, string Pos, string Region, string Tier)? ShopBuild { get; init; }
    /// <summary>Oponente marcado por você durante a partida (id do campeão; 0 = deduzir pela rota).</summary>
    public int ManualOpponent { get; init; }
    /// <summary>Itens exatos enviados para a loja (núcleo, botas, finais, situacionais).</summary>
    public ShopItems? ShopItems { get; init; }
}

public sealed class Analyzer(MetaService meta, Func<AppSettings> settings)
{
    readonly BuildAdvisor advisor = new(meta);
    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    static string Pct(double v) => (v * 100).ToString("0.0", Br) + "%";
    static string Num(int v) => v.ToString("N0", Br);

    /// <summary>Taxa de vitória suavizada: amostras pequenas puxam para a média (evita 100% em 3 jogos).</summary>
    static double Smooth(double wr, int play, double prior, int k) => (wr * play + prior * k) / (play + k);

    string Name(int id) => meta.Champions.TryGetValue(id, out var c) ? c.Name : $"#{id}";

    static Dictionary<int, Dictionary<string, double>> RoleRates(IEnumerable<TierEntry> tier)
    {
        var d = new Dictionary<int, Dictionary<string, double>>();
        foreach (var e in tier)
        {
            if (!d.TryGetValue(e.ChampionId, out var m)) d[e.ChampionId] = m = [];
            m[e.Position] = e.RoleRate;
        }
        return d;
    }

    /// <summary>
    /// Distribui campeões nas rotas livres maximizando a chance conjunta (força bruta: no máximo 5! = 120 combinações).
    /// </summary>
    static Dictionary<int, (string pos, double conf)> AssignRoles(IList<int> champs, Dictionary<int, Dictionary<string, double>> rates,
        ICollection<string> taken, Dictionary<int, string>? forced = null)
    {
        var free = Pos.All.Where(p => !taken.Contains(p)).ToList();
        var result = new Dictionary<int, (string, double)>();
        var list = champs.Where(c => c > 0).Distinct().Take(free.Count).ToList();
        if (list.Count == 0) return result;

        double Rate(int champ, string pos)
        {
            if (forced != null && forced.TryGetValue(champ, out var f)) return f == pos ? 1 : 0.0001;
            return rates.TryGetValue(champ, out var m) && m.TryGetValue(pos, out var r) ? r : 0.0005;
        }

        double best = double.NegativeInfinity;
        string[] bestAssign = new string[list.Count], cur = new string[list.Count];
        var used = new bool[free.Count];
        void Search(int i, double score)
        {
            if (i == list.Count) { if (score > best) { best = score; cur.CopyTo(bestAssign, 0); } return; }
            for (int j = 0; j < free.Count; j++)
            {
                if (used[j]) continue;
                used[j] = true; cur[i] = free[j];
                Search(i + 1, score + Math.Log(Rate(list[i], free[j]) + 0.001));
                used[j] = false;
            }
        }
        Search(0, 0);
        for (int i = 0; i < list.Count; i++)
        {
            var rs = Pos.All.Sum(p => Rate(list[i], p));
            result[list[i]] = (bestAssign[i], rs > 0 ? Math.Min(1, Rate(list[i], bestAssign[i]) / rs) : 0);
        }
        return result;
    }

    /// <summary>
    /// Chance de cada campeão estar em cada rota livre, somando todas as distribuições possíveis
    /// (peso = produto das taxas de rota do meta). Usada para o oponente de rota quando o cliente não informa.
    /// </summary>
    static Dictionary<int, Dictionary<string, double>> RoleChances(IList<int> champs, Dictionary<int, Dictionary<string, double>> rates, ICollection<string> taken)
    {
        var free = Pos.All.Where(p => !taken.Contains(p)).ToList();
        var list = champs.Where(c => c > 0).Distinct().Take(free.Count).ToList();
        var acc = list.ToDictionary(c => c, _ => new Dictionary<string, double>());
        if (list.Count == 0) return acc;
        double Rate(int champ, string pos) => (rates.TryGetValue(champ, out var m) && m.TryGetValue(pos, out var r) ? r : 0.0005) + 0.001;
        double total = 0;
        var cur = new string[list.Count];
        var used = new bool[free.Count];
        void Search(int i, double w)
        {
            if (i == list.Count)
            {
                total += w;
                for (int k = 0; k < list.Count; k++) acc[list[k]][cur[k]] = acc[list[k]].GetValueOrDefault(cur[k]) + w;
                return;
            }
            for (int j = 0; j < free.Count; j++)
            {
                if (used[j]) continue;
                used[j] = true; cur[i] = free[j];
                Search(i + 1, w * Rate(list[i], free[j]));
                used[j] = false;
            }
        }
        Search(0, 1);
        if (total > 0) foreach (var d in acc.Values) foreach (var k in d.Keys.ToList()) d[k] /= total;
        return acc;
    }

    static string DamageType(ChampInfo c) => c.Magic > c.Attack ? "AP" : "AD";

    // =================================================================== SELEÇÃO DE CAMPEÕES

    public async Task<ChampSelectView> ChampSelectAsync(ChampSelectInput input)
    {
        var s = settings();
        var session = input.Session;
        var view = new ChampSelectView();
        var me = session["localPlayerCellId"]?.GetValue<long>() ?? -1;

        // Ações (bans e picks) concluídas e em andamento
        var actions = (session["actions"] as JsonArray ?? []).SelectMany(g => g as JsonArray ?? []).Where(a => a != null).ToList();
        var lockedCells = actions.Where(a => a!["type"]?.GetValue<string>() == "pick" && a["completed"]?.GetValue<bool>() == true)
            .Select(a => a!["actorCellId"]!.GetValue<long>()).ToHashSet();
        var bans = actions.Where(a => a!["type"]?.GetValue<string>() == "ban" && a["completed"]?.GetValue<bool>() == true)
            .Select(a => a!["championId"]!.GetValue<int>()).Where(id => id > 0).ToHashSet();
        foreach (var b in (session["bans"]?["myTeamBans"] as JsonArray ?? []).Concat(session["bans"]?["theirTeamBans"] as JsonArray ?? []))
            if (b?.GetValue<int>() is int bid and > 0) bans.Add(bid);
        view.Bans = [.. bans];

        var myAction = actions.FirstOrDefault(a => a!["actorCellId"]?.GetValue<long>() == me && a["isInProgress"]?.GetValue<bool>() == true);
        view.MyTurnToBan = myAction?["type"]?.GetValue<string>() == "ban";
        view.MyTurnToPick = myAction?["type"]?.GetValue<string>() == "pick";
        view.Stage = session["timer"]?["phase"]?.GetValue<string>() switch
        {
            "PLANNING" => "Declaração de intenção",
            "BAN_PICK" => view.MyTurnToBan ? "Sua vez de banir" : view.MyTurnToPick ? "Sua vez de escolher" : "Bans e escolhas",
            "FINALIZATION" => "Finalização",
            var x => x ?? "",
        };
        view.Final = session["timer"]?["phase"]?.GetValue<string>() == "FINALIZATION";
        var cellsWithPick = actions.Where(a => a!["type"]?.GetValue<string>() == "pick").Select(a => a!["actorCellId"]!.GetValue<long>()).ToHashSet();
        view.SecondsLeft = (int)Math.Max(0, (session["timer"]?["adjustedTimeLeftInPhase"]?.GetValue<double>() ?? 0) / 1000);

        foreach (var p in session["myTeam"] as JsonArray ?? [])
        {
            var cell = p!["cellId"]!.GetValue<long>();
            var champ = p["championId"]?.GetValue<int>() ?? 0;
            // Modos sem etapa de escolha (ex.: ARAM): o campeão já vem definido, conta como confirmado.
            var given = champ > 0 && !cellsWithPick.Contains(cell);
            if (champ == 0) champ = p["championPickIntent"]?.GetValue<int>() ?? 0;
            var puuid = p["puuid"]?.GetValue<string>() ?? "";
            var name = p["gameName"]?.GetValue<string>();
            view.Allies.Add(new Slot
            {
                CellId = (int)cell, ChampionId = champ, Locked = lockedCells.Contains(cell) || given, IsMe = cell == me,
                Position = Pos.From(p["assignedPosition"]?.GetValue<string>()),
                Name = string.IsNullOrEmpty(name) ? null : name,
                Puuid = string.IsNullOrEmpty(puuid) ? null : puuid,
                Rank = input.RanksByPuuid.GetValueOrDefault(puuid),
            });
        }
        foreach (var p in session["theirTeam"] as JsonArray ?? [])
        {
            var cell = p!["cellId"]!.GetValue<long>();
            view.Enemies.Add(new Slot
            {
                CellId = (int)cell, ChampionId = p["championId"]?.GetValue<int>() ?? 0, Locked = lockedCells.Contains(cell),
                Position = Pos.From(p["assignedPosition"]?.GetValue<string>()),
            });
        }

        var mySlot = view.Allies.FirstOrDefault(a => a.IsMe);
        view.MyChampionId = mySlot?.ChampionId ?? 0;
        view.MyLocked = mySlot?.Locked ?? false;
        view.Mode = input.Mode;

        if (input.Mode != AnalisadorLoL.Mode.Classic) return await ModeChampSelectAsync(view, input);

        var tier = await meta.GetTierListAsync(s.Region, s.Tier);
        if (tier == null) { view.Notice = "Não foi possível baixar o meta (op.gg). Verifique a internet."; return view; }
        var rates = RoleRates(tier);

        // Rotas sem atribuição (partidas normais às cegas, inimigos ocultos): inferir pelo meta.
        foreach (var team in new[] { view.Allies, view.Enemies })
        {
            var taken = team.Where(x => x.Position != null).Select(x => x.Position!).ToList();
            var guess = AssignRoles(team.Where(x => x.Position == null).Select(x => x.ChampionId).ToList(), rates, taken);
            foreach (var x in team.Where(x => x.Position == null && guess.ContainsKey(x.ChampionId)))
                (x.Position, x.PositionConfidence) = guess[x.ChampionId];
        }

        // Minha rota: manual > atribuída pelo cliente > deduzida pelo campeão
        if (input.ManualPosition != null) { view.MyPosition = input.ManualPosition; view.PositionSource = "manual"; }
        else if (mySlot?.Position != null && mySlot.PositionConfidence == null) { view.MyPosition = mySlot.Position; view.PositionSource = "atribuída"; }
        else if (mySlot?.Position != null) { view.MyPosition = mySlot.Position; view.PositionSource = "deduzida"; }
        var pos = view.MyPosition;

        // Oponente de rota. Rota informada pelo cliente: certeza. Senão, a chance de cada inimigo estar na sua rota
        // (somando todas as distribuições possíveis); você pode marcar o oponente certo com um clique.
        var picked = view.Enemies.Where(e => e.ChampionId > 0).ToList();
        if (pos != null && picked.Count > 0)
        {
            var manual = input.ManualOpponentCell is int mc ? picked.FirstOrDefault(e => e.CellId == mc) : null;
            if (manual != null)
            {
                view.OpponentCandidates = [new OpponentCandidate(manual.CellId, manual.ChampionId, 1)];
                view.OpponentManual = true;
            }
            else if (picked.FirstOrDefault(e => e.Position == pos && e.PositionConfidence == null) is { } told)
                view.OpponentCandidates = [new OpponentCandidate(told.CellId, told.ChampionId, 1)];
            else
            {
                var knownTaken = picked.Where(e => e.PositionConfidence == null && e.Position != null).Select(e => e.Position!).ToList();
                var chances = RoleChances(picked.Where(e => e.PositionConfidence != null || e.Position == null).Select(e => e.ChampionId).ToList(), rates, knownTaken);
                view.OpponentCandidates = picked.Where(e => chances.ContainsKey(e.ChampionId))
                    .Select(e => new OpponentCandidate(e.CellId, e.ChampionId, Math.Round(chances[e.ChampionId].GetValueOrDefault(pos), 3)))
                    .Where(c => c.Chance >= 0.05).OrderByDescending(c => c.Chance).ToList();
            }
            var top = view.OpponentCandidates.FirstOrDefault();
            if (top != null)
            {
                view.LaneOpponent = picked.First(e => e.CellId == top.CellId);
                // O cartão mostra a chance de ele estar na SUA rota
                if (!view.OpponentManual && top.Chance < 1) view.LaneOpponent.PositionConfidence = top.Chance;
                // A lista dos inimigos mostra o oponente na sua rota (e tira dela quem só tinha sido deduzido ali)
                foreach (var e in picked.Where(e => e != view.LaneOpponent && e.Position == pos && e.PositionConfidence != null)) { e.Position = null; e.PositionConfidence = null; }
                view.LaneOpponent.Position = pos;
                if (view.OpponentManual) view.LaneOpponent.PositionConfidence = null;
            }
        }
        var oppId = view.LaneOpponent?.ChampionId ?? 0;

        // Builds (com os confrontos) dos candidatos relevantes a oponente
        var candBuilds = new List<(OpponentCandidate c, ChampionBuild b)>();
        var candTasks = view.OpponentCandidates.Where(c => c.Chance >= 0.15).Take(3)
            .Select(async c => (c, b: await WithCountersAsync(c.ChampionId, pos!, s.Region, s.Tier))).ToList();
        // Sua build: 1º contra o oponente de rota, depois ajustada ao time inimigo (BuildAdvisor)
        var (advOpp, advChance) = BuildAdvisor.Opponent(view);
        view.BuildCtx = BuildAdvisor.Ctx(view);
        var myBuildTask = view.MyChampionId > 0 && pos != null
            ? advisor.GetAsync(view.MyChampionId, pos, s.Region, s.Tier, advOpp, advChance, BuildAdvisor.Enemies(view.Enemies))
            : Task.FromResult<ChampionBuild?>(null);
        foreach (var t in candTasks) { var (c, b) = await t; if (b != null) candBuilds.Add((c, b)); }
        var oppBuild = candBuilds.FirstOrDefault(x => x.c.ChampionId == oppId).b;
        var myBuild = await myBuildTask;
        view.MyBuild = myBuild;

        var unavailable = new HashSet<int>(bans);
        foreach (var x in view.Allies.Where(a => !a.IsMe).Concat(view.Enemies)) if (x.ChampionId > 0) unavailable.Add(x.ChampionId);

        // Sinergia com os aliados já escolhidos (a dupla da rota — atirador + suporte — pesa mais)
        var allySyn = pos != null ? await AllySynergies(pos, view, input) : [];
        if (pos != null && allySyn.Count > 0) FillSynergy(view, pos, tier, allySyn, unavailable, input);

        // Counters do oponente de rota (do ponto de vista de quem o enfrenta)
        if (oppBuild != null)
            view.LaneCounters = oppBuild.Counters.Where(m => m.Play >= 80 && !unavailable.Contains(m.ChampionId))
                .Select(m => new Matchup(m.ChampionId, m.Play, Smooth(1 - m.WinRate, m.Play, 0.5, 100)))
                .OrderByDescending(m => m.WinRate).Take(10).ToList();

        if (oppId > 0 && view.MyChampionId > 0)
        {
            var mm = myBuild?.Counters.FirstOrDefault(m => m.ChampionId == oppId);
            var om = oppBuild?.Counters.FirstOrDefault(m => m.ChampionId == view.MyChampionId);
            // A maior amostra das duas (a mesma que a lista de sugestões usa)
            view.MyMatchup = om != null && om.Play > (mm?.Play ?? 0) ? new Matchup(oppId, om.Play, 1 - om.WinRate) : mm;
        }

        static List<PlayerView> Team(IEnumerable<Slot> slots) =>
            slots.Where(x => x.ChampionId > 0).Select(x => new PlayerView { ChampionId = x.ChampionId, Position = x.Position }).ToList();
        if (view.Allies.Any(a => a.ChampionId > 0)) view.AllyDamage = Situational.Damage(meta, Team(view.Allies));
        if (view.Enemies.Any(e => e.ChampionId > 0)) view.EnemyDamage = Situational.Damage(meta, Team(view.Enemies));

        view.Done = view.MyChampionId > 0 && (view.MyLocked || view.Final);
        if (view.Done)
        {
            // Campeão confirmado: não há mais o que sugerir; mostra o que ajuda na partida
            var style = input.PickedStyle?.Invoke(view.MyChampionId) ?? myBuild?.Runes.FirstOrDefault()?.Style;
            (view.Threats, view.Situational) = Situational.Analyze(meta, new PlayerView { ChampionId = view.MyChampionId, Position = pos },
                Team(view.Enemies), myBuild == null ? null : BuildStyle.For(myBuild, style));
            view.Synergy = [];
            if (pos == null) view.Notice = "Escolha sua rota para ver a build.";
        }
        else if (pos != null)
        {
            // Força geral na mesma amostra dos confrontos (mundo): separa "é forte" de "é bom contra este oponente"
            var world = candBuilds.Count > 0 && s.Region != Global ? await meta.GetTierListAsync(Global, s.Tier) ?? tier : tier;
            view.Suggestions = Suggest(tier, world, pos, view, unavailable, candBuilds, input, allySyn);
            view.BanSuggestions = SuggestBans(tier, pos, view, myBuild, input);
        }
        else view.Notice = "Escolha sua rota para ver as sugestões.";
        return view;
    }

    /// <summary>
    /// Seleção nos modos sem rota. ARAM: compara seu campeão com os do banco de trocas.
    /// Arena: força no modo + sinergia com a sua dupla. URF/Nexus Blitz: força no modo + composição.
    /// </summary>
    async Task<ChampSelectView> ModeChampSelectAsync(ChampSelectView view, ChampSelectInput input)
    {
        var s = settings();
        var mode = input.Mode;
        var session = input.Session;
        view.PositionSource = AnalisadorLoL.Mode.Name(mode);
        // Arena 3x6: o cliente manda todos os lugares da seleção, mas só os do seu time vêm preenchidos
        if (mode == AnalisadorLoL.Mode.Arena) view.Allies = view.Allies.Where(a => a.IsMe || a.Puuid != null || a.ChampionId > 0).ToList();
        if (mode == AnalisadorLoL.Mode.Unsupported) { view.Notice = "Este modo não tem estatísticas públicas: o app mostra só os times."; return view; }

        static List<PlayerView> Team(IEnumerable<Slot> slots) =>
            slots.Where(x => x.ChampionId > 0).Select(x => new PlayerView { ChampionId = x.ChampionId, Position = x.Position }).ToList();
        if (view.Allies.Any(a => a.ChampionId > 0)) view.AllyDamage = Situational.Damage(meta, Team(view.Allies));
        if (view.Enemies.Any(e => e.ChampionId > 0)) view.EnemyDamage = Situational.Damage(meta, Team(view.Enemies));

        var list = await meta.GetModeListAsync(mode, s.Region);
        if (list == null) { view.Notice = "Não foi possível baixar as estatísticas do modo (op.gg). Verifique a internet."; return view; }
        var byId = list.GroupBy(e => e.ChampionId).ToDictionary(g => g.Key, g => g.First());

        // Banco do ARAM (o cliente usa um destes dois formatos)
        foreach (var b in session["benchChampions"] as JsonArray ?? [])
            if (b?["championId"]?.GetValue<int>() is int bid and > 0) view.Bench.Add(bid);
        foreach (var b in session["benchChampionIds"] as JsonArray ?? [])
            if (b?.GetValue<int>() is int bid2 and > 0 && !view.Bench.Contains(bid2)) view.Bench.Add(bid2);
        view.RerollsRemaining = session["rerollsRemaining"]?.GetValue<int>() ?? 0;

        var taken = new HashSet<int>(view.Bans);
        foreach (var x in view.Allies.Where(a => !a.IsMe).Concat(view.Enemies)) if (x.ChampionId > 0) taken.Add(x.ChampionId);

        IEnumerable<(int id, string? source)> candidates = AnalisadorLoL.Mode.IsRandom(mode)
            ? new[] { (view.MyChampionId, (string?)"seu") }.Where(c => c.Item1 > 0).Concat(view.Bench.Select(b => (b, (string?)"banco")))
            : byId.Keys.Where(id => !taken.Contains(id) && (!s.OwnedOnly || input.Owned == null || input.Owned.Contains(id))).Select(id => (id, (string?)null));

        // Arena: sinergia com a dupla já escolhida
        var partners = mode == AnalisadorLoL.Mode.Arena ? view.Allies.Where(a => !a.IsMe && a.ChampionId > 0).ToList() : [];
        var partnerSyn = new List<(Slot who, Dictionary<int, Synergy> syn)>();
        foreach (var pa in partners)
            if (await meta.GetModeBuildAsync(pa.ChampionId, mode, s.Region) is { } pb)
                partnerSyn.Add((pa, pb.Synergies.GroupBy(x => x.ChampionId).ToDictionary(g => g.Key, g => g.First())));

        var allyChamps = view.Allies.Where(a => !a.IsMe && a.ChampionId > 0 && meta.Champions.ContainsKey(a.ChampionId)).Select(a => meta.Champions[a.ChampionId]).ToList();
        int ad = allyChamps.Count(c => DamageType(c) == "AD" && c.Tags[0] != "Tank");
        int ap = allyChamps.Count(c => DamageType(c) == "AP" && c.Tags[0] != "Tank");
        bool hasFront = allyChamps.Any(c => c.Tags[0] == "Tank" || (c.Tags.Contains("Tank") && c.Defense >= 6));
        var modeName = AnalisadorLoL.Mode.Name(mode);

        var sugs = new List<Suggestion>();
        foreach (var (id, source) in candidates.DistinctBy(c => c.id))
        {
            if (!meta.Champions.TryGetValue(id, out var champ)) continue;
            byId.TryGetValue(id, out var e);
            var sug = new Suggestion
            {
                ChampionId = id, WinRate = e?.WinRate ?? 0, PickRate = e?.PickRate ?? 0, Tier = e?.Tier ?? 0, Source = source, AvgPlace = e?.AvgPlace,
                Owned = input.Owned == null || input.Owned.Contains(id),
            };
            double score = -5;
            if (e != null)
            {
                var wr = Smooth(e.WinRate, e.Play, 0.5, 1000);
                score = (wr - 0.5) * 100 + 0.5 * e.Tier switch { 1 => 1.5, 2 => 1, 3 => 0, 4 => -0.5, 5 => -1, _ => 0 };
                if (mode == AnalisadorLoL.Mode.Arena && e.AvgPlace is double ap0)
                    sug.Reasons.Add($"Posição média {ap0.ToString("0.0", Br)} · 1º lugar {Pct(e.FirstRate ?? 0)}");
                else if (wr >= 0.512) sug.Reasons.Add($"Forte no {modeName}: {Pct(e.WinRate)} de vitórias");
                else if (wr <= 0.485) sug.Reasons.Add($"Fraco no {modeName}: {Pct(e.WinRate)}");
            }
            else sug.Reasons.Add("Sem estatísticas neste modo");

            foreach (var (who, synMap) in partnerSyn)
            {
                if (!synMap.TryGetValue(id, out var syn) || syn.Play == 0) continue;
                var sw = Smooth(syn.WinRate, syn.Play, e?.WinRate ?? 0.5, 200);
                score += (sw - (e?.WinRate ?? 0.5)) * 150 / partnerSyn.Count;
                sug.MatchupWinRate = syn.WinRate;
                sug.MatchupGames = syn.Play;
                if (sw >= (e?.WinRate ?? 0.5) + 0.01) sug.Reasons.Add($"Combina com {Name(who.ChampionId)}: {Pct(syn.WinRate)} em {Num(syn.Play)} jogos");
            }

            if (mode != AnalisadorLoL.Mode.Arena && allyChamps.Count >= 2)
            {
                var type = DamageType(champ);
                if (type == "AP" && ad - ap >= 2) { score += 2; sug.Reasons.Add("Seu time precisa de dano mágico"); }
                else if (type == "AD" && ap - ad >= 2) { score += 2; sug.Reasons.Add("Seu time precisa de dano físico"); }
                if (!hasFront && allyChamps.Count >= 3 && champ.Tags[0] == "Tank") { score += 1.5; sug.Reasons.Add("Time sem linha de frente"); }
            }
            if (input.Mastery.TryGetValue(id, out var pts) && pts > 0)
            {
                sug.Mastery = pts;
                score += s.MasteryWeight * Math.Min(4, 1.6 * Math.Log10(pts / 1000.0 + 1));
                if (pts >= 20000) sug.Reasons.Add($"Você domina: {Num(pts)} pts de maestria");
            }
            sug.Score = Math.Round(score, 1);
            sugs.Add(sug);
        }
        view.Suggestions = sugs.OrderByDescending(x => x.Score).Take(AnalisadorLoL.Mode.IsRandom(mode) ? 20 : 12).ToList();

        if (AnalisadorLoL.Mode.IsRandom(mode))
        {
            var mine = view.Suggestions.FirstOrDefault(x => x.Source == "seu");
            var best = view.Suggestions.FirstOrDefault(x => x.Source == "banco");
            if (mine != null && best != null && best.Score - mine.Score >= 1.5)
                view.Notice = $"Vale trocar: {Name(best.ChampionId)} está no banco ({Pct(best.WinRate)} de vitórias no {modeName}, contra {Pct(mine.WinRate)} do seu {Name(mine.ChampionId)}).";
        }

        if (view.MyChampionId > 0) view.MyBuild = await meta.GetModeBuildAsync(view.MyChampionId, mode, s.Region);
        return view;
    }

    /// <summary>Atirador e suporte dividem a rota: a sinergia entre eles pesa muito mais.</summary>
    static bool LanePartners(string a, string b) => (a == Pos.Adc && b == Pos.Support) || (a == Pos.Support && b == Pos.Adc);
    static string PosName(string? p) => p switch { Pos.Top => "topo", Pos.Jungle => "selva", Pos.Mid => "meio", Pos.Adc => "atirador", Pos.Support => "suporte", _ => "" };
    static double TierWr(List<TierEntry> tier, int id, string? pos) =>
        tier.FirstOrDefault(t => t.ChampionId == id && t.Position == pos)?.WinRate ?? tier.Where(t => t.ChampionId == id).OrderByDescending(t => t.Play).FirstOrDefault()?.WinRate ?? 0.5;

    /// <summary>
    /// Para cada aliado já escolhido (ou mostrando o campeão) com rota conhecida: os melhores parceiros dele na SUA rota.
    /// Inclui também, se você já escolheu, os parceiros do seu campeão (para mostrar como você combina com cada aliado).
    /// </summary>
    async Task<List<(Slot ally, bool lane, Dictionary<int, DuoSynergy> map)>> AllySynergies(string pos, ChampSelectView view, ChampSelectInput input)
    {
        var s = settings();
        var allies = view.Allies.Where(a => !a.IsMe && a.ChampionId > 0 && a.Position != null && a.Position != pos).ToList();
        var tasks = allies.Select(async a => (a, list: await meta.GetSynergiesAsync(a.ChampionId, a.Position!, s.Region, s.Tier))).ToList();
        var result = new List<(Slot, bool, Dictionary<int, DuoSynergy>)>();
        foreach (var t in tasks)
        {
            var (a, list) = await t;
            if (list == null) continue;
            result.Add((a, LanePartners(pos, a.Position!), list.Where(x => x.Position == pos).GroupBy(x => x.ChampionId).ToDictionary(g => g.Key, g => g.First())));
        }
        // Seu campeão: os parceiros dele (o aliado pode estar na lista dele mesmo sem você estar na do aliado)
        if (view.MyChampionId > 0 && await meta.GetSynergiesAsync(view.MyChampionId, pos, s.Region, s.Tier) is { } mine)
            foreach (var a in allies)
                if (mine.FirstOrDefault(x => x.ChampionId == a.ChampionId && x.Position == a.Position) is { } d)
                {
                    var i = result.FindIndex(r => r.Item1 == a);
                    if (i >= 0 && !result[i].Item3.ContainsKey(view.MyChampionId)) result[i].Item3[view.MyChampionId] = d with { ChampionId = view.MyChampionId, Position = pos };
                }
        return result;
    }

    SynergyPick Pick(List<TierEntry> tier, string pos, int champ, Slot ally, bool lane, DuoSynergy d, ChampSelectInput input, HashSet<int> unavailable)
    {
        // Esperado pelos dois separados: a taxa do candidato mais o quanto o aliado ganha acima de 50%
        var baseWr = TierWr(tier, champ, pos) + (TierWr(tier, ally.ChampionId, ally.Position) - 0.5);
        return new SynergyPick
        {
            ChampionId = champ, WithChampionId = ally.ChampionId, WithPosition = ally.Position, LanePartner = lane,
            WinRate = d.WinRate, Play = d.Play, Lift = Smooth(d.WinRate, d.Play, baseWr, 300) - baseWr,
            Owned = input.Owned == null || input.Owned.Contains(champ), Available = !unavailable.Contains(champ),
        };
    }

    void FillSynergy(ChampSelectView view, string pos, List<TierEntry> tier, List<(Slot ally, bool lane, Dictionary<int, DuoSynergy> map)> allySyn,
        HashSet<int> unavailable, ChampSelectInput input)
    {
        var s = settings();
        foreach (var (ally, lane, map) in allySyn.OrderByDescending(x => x.lane))
        {
            var picks = map.Values.Where(d => d.Play >= 50 && d.ChampionId != view.MyChampionId)
                .Select(d => Pick(tier, pos, d.ChampionId, ally, lane, d, input, unavailable))
                .Where(p => p.Available && (!s.OwnedOnly || p.Owned))
                .OrderByDescending(p => p.Lift).Take(lane ? 6 : 3);
            view.Synergy.AddRange(picks);
            if (view.MyChampionId > 0 && map.TryGetValue(view.MyChampionId, out var mine))
                view.MySynergy.Add(Pick(tier, pos, view.MyChampionId, ally, lane, mine, input, unavailable));
        }
    }

    const string Global = "global";

    /// <summary>
    /// Build do campeão com os confrontos da maior amostra: a região sozinha tem poucas centenas de jogos por confronto,
    /// o mundo tem milhares (nunca soma: a mundial já inclui a região).
    /// </summary>
    async Task<ChampionBuild?> WithCountersAsync(int championId, string pos, string region, string tier)
    {
        var worldTask = region != Global ? meta.GetBuildAsync(championId, pos, Global, tier) : null;
        var local = await meta.GetBuildAsync(championId, pos, region, tier);
        var world = worldTask == null ? null : await worldTask;
        if (local == null || world == null) return local ?? world;
        return local with { Counters = local.Counters.Concat(world.Counters).GroupBy(m => m.ChampionId).Select(g => g.MaxBy(m => m.Play)!).ToArray() };
    }

    /// <summary>
    /// Notas da lista. Oponente conhecido: manda a vantagem no confronto (quanto o campeão ganha dele além do que a força
    /// geral dos dois explica); força geral e maestria só completam. Oponente ainda oculto: mandam os seus campeões.
    /// </summary>
    List<Suggestion> Suggest(List<TierEntry> tier, List<TierEntry> world, string pos, ChampSelectView view, HashSet<int> unavailable,
        List<(OpponentCandidate c, ChampionBuild b)> candBuilds, ChampSelectInput input,
        List<(Slot ally, bool lane, Dictionary<int, DuoSynergy> map)> allySyn)
    {
        var s = settings();
        var oppId = view.LaneOpponent?.ChampionId ?? 0;
        var oppName = oppId > 0 ? Name(oppId) : "";
        // Confrontos de cada candidato a oponente (campeão → resultado do ponto de vista do oponente)
        var cands = candBuilds.Select(x => (x.c, map: x.b.Counters.GroupBy(m => m.ChampionId).ToDictionary(g => g.Key, g => g.First()))).ToList();
        var sure = view.OpponentManual || view.OpponentCandidates.FirstOrDefault()?.Chance >= 0.95; // acima de 95%: trata como certo

        // Composição aliada (sem contar comigo)
        var allyChamps = view.Allies.Where(a => !a.IsMe && a.ChampionId > 0 && meta.Champions.ContainsKey(a.ChampionId))
            .Select(a => meta.Champions[a.ChampionId]).ToList();
        int ad = allyChamps.Count(c => DamageType(c) == "AD" && c.Tags[0] != "Tank");
        int ap = allyChamps.Count(c => DamageType(c) == "AP" && c.Tags[0] != "Tank");
        bool hasFront = allyChamps.Any(c => c.Tags[0] == "Tank" || (c.Tags.Contains("Tank") && c.Defense >= 6));

        var list = new List<Suggestion>();
        foreach (var e in tier.Where(e => e.Position == pos && e.PickRate >= 0.003 && e.RoleRate >= 0.05))
        {
            if (unavailable.Contains(e.ChampionId) || !meta.Champions.TryGetValue(e.ChampionId, out var champ)) continue;
            var owned = input.Owned == null || input.Owned.Contains(e.ChampionId);
            if (s.OwnedOnly && !owned) continue;

            var sug = new Suggestion { ChampionId = e.ChampionId, WinRate = e.WinRate, PickRate = e.PickRate, Tier = e.Tier, Owned = owned };
            var wr = Smooth(e.WinRate, e.Play, 0.5, 2000);
            double edge = 0, known = 0;
            if (wr >= 0.515) sug.Reasons.Add($"Forte no meta: {Pct(e.WinRate)} de vitórias");

            // Oponente incerto: cada confronto vale a chance de ele estar na sua rota.
            if (cands.Count > 0)
            {
                var gen = WorldWr(e.ChampionId, wr);
                foreach (var (c, map) in cands)
                {
                    known += c.Chance;
                    // Esperado só pela força geral dos dois; o que passar disso é vantagem de confronto (poucos jogos pesam pouco)
                    var even = 0.5 + (gen - 0.5) - (WorldWr(c.ChampionId, 0.5) - 0.5);
                    var vs = map.TryGetValue(e.ChampionId, out var mc) && mc.Play > 0 ? Smooth(1 - mc.WinRate, mc.Play, even, 400) : even;
                    edge += c.Chance * (vs - even);
                    if (c.ChampionId != oppId || mc == null || mc.Play == 0 || (c.Chance < 0.5 && !view.OpponentManual)) continue;
                    sug.MatchupWinRate = 1 - mc.WinRate;
                    sug.MatchupGames = mc.Play;
                    var doubt = sure ? "" : $" · provável ({c.Chance * 100:0}%)";
                    sug.Counter = vs >= 0.515 && vs - even >= 0.01 && mc.Play >= 200;
                    if (vs >= 0.512) sug.Reasons.Insert(0, sug.Counter ? $"+{((vs - even) * 100).ToString("0.0", Br)} que o normal · {Num(mc.Play)} jogos{doubt}" : $"Vence {oppName} · {Num(mc.Play)} jogos{doubt}");
                    else if (vs <= 0.488) sug.Reasons.Insert(0, $"Desvantagem contra {oppName} · {Num(mc.Play)} jogos{doubt}");
                }
                // Contra os outros candidatos: avisa quando o campeão sofre contra algum deles
                foreach (var (c, map) in cands.Where(x => x.c.ChampionId != oppId && x.c.Chance >= 0.2))
                    if (map.TryGetValue(e.ChampionId, out var mc2) && mc2.Play >= 100 && 1 - mc2.WinRate <= 0.47)
                        sug.Reasons.Add($"Se o oponente for {Name(c.ChampionId)}: só {Pct(1 - mc2.WinRate)}");
            }
            known = Math.Min(1, known);
            double score = edge * 150 + (wr - 0.5) * 50 + 0.25 * e.Tier switch { 1 => 1.5, 2 => 1, 3 => 0, 4 => -0.5, 5 => -1, _ => 0 };

            // Sem oponente para justificar, campeão fraco no momento não sobe só pela maestria
            if (wr < 0.49) score -= (0.49 - wr) * 200 * (1 - known);

            // Sinergia com os aliados escolhidos: a dupla da rota (atirador + suporte) pesa ~3x mais que os outros
            foreach (var (ally, lane, map) in allySyn)
            {
                if (!map.TryGetValue(e.ChampionId, out var d) || d.Play < 50) continue;
                var pk = Pick(tier, pos, e.ChampionId, ally, lane, d, input, unavailable);
                score += pk.Lift * 100 * (lane ? 1.0 : 1.5 - 0.9 * known);
                if (sug.Synergy == null || (pk.LanePartner && !sug.Synergy.LanePartner) || (pk.LanePartner == sug.Synergy.LanePartner && pk.Lift > sug.Synergy.Lift))
                    sug.Synergy = pk;
                if (lane && pk.Lift >= 0.005) sug.Reasons.Add($"Dupla forte com {Name(ally.ChampionId)}: {Pct(d.WinRate)} juntos em {Num(d.Play)} jogos");
                else if (lane && pk.Lift <= -0.015) sug.Reasons.Add($"Dupla fraca com {Name(ally.ChampionId)}: {Pct(d.WinRate)} juntos");
                else if (!lane && pk.Lift >= 0.01) sug.Reasons.Add($"Combina com {Name(ally.ChampionId)} ({PosName(ally.Position)}): {Pct(d.WinRate)} juntos");
            }

            // Equilíbrio de dano e linha de frente
            if (allyChamps.Count >= 2)
            {
                var type = DamageType(champ);
                if (type == "AP" && ad - ap >= 2) { score += 2; sug.Reasons.Add("Seu time precisa de dano mágico"); }
                else if (type == "AD" && ap - ad >= 2) { score += 2; sug.Reasons.Add("Seu time precisa de dano físico"); }
                if (!hasFront && allyChamps.Count >= 3 && champ.Tags[0] == "Tank") { score += 1.5; sug.Reasons.Add("Time sem linha de frente"); }
            }

            // Conforto: maestria do jogador
            if (input.Mastery.TryGetValue(e.ChampionId, out var pts) && pts > 0)
            {
                sug.Mastery = pts;
                // Sem oponente, a maestria não tem teto: é o que separa o campeão que você joga do que só está forte no meta
                var k = Math.Log10(pts / 1000.0 + 1);
                score += s.MasteryWeight * (0.5 * known * Math.Min(4, 1.6 * k) + 2.4 * (1 - known) * k);
                if (pts >= 20000) sug.Reasons.Add($"Você domina: {Num(pts)} pts de maestria");
            }
            sug.Score = Math.Round(score, 1);
            list.Add(sug);
        }
        // Counters do oponente primeiro (só quando ele é quase certo)
        return list.OrderByDescending(x => sure && x.Counter).ThenByDescending(x => x.Score).Take(12).ToList();

        double WorldWr(int id, double none) => world.FirstOrDefault(t => t.ChampionId == id && t.Position == pos) is { } w ? Smooth(w.WinRate, w.Play, 0.5, 2000) : none;
    }

    List<Suggestion> SuggestBans(List<TierEntry> tier, string pos, ChampSelectView view, ChampionBuild? myBuild, ChampSelectInput input)
    {
        var taken = new HashSet<int>(view.Bans);
        foreach (var x in view.Allies.Concat(view.Enemies)) if (x.ChampionId > 0) taken.Add(x.ChampionId);
        var myName = view.MyChampionId > 0 ? Name(view.MyChampionId) : "";
        var threats = myBuild?.Counters.Where(m => m.Play >= 100).ToDictionary(m => m.ChampionId) ?? [];

        var list = new List<Suggestion>();
        foreach (var e in tier.Where(e => e.Position == pos && e.PickRate >= 0.005))
        {
            if (taken.Contains(e.ChampionId) || !meta.Champions.ContainsKey(e.ChampionId)) continue;
            var sug = new Suggestion { ChampionId = e.ChampionId, WinRate = e.WinRate, PickRate = e.PickRate, Tier = e.Tier };
            var wr = Smooth(e.WinRate, e.Play, 0.5, 2000);
            double score = (wr - 0.5) * 100 + e.BanRate * 15 + e.PickRate * 20;
            if (wr >= 0.512) sug.Reasons.Add($"Forte no meta: {Pct(e.WinRate)}");
            if (e.BanRate >= 0.15) sug.Reasons.Add($"Muito banido: {Pct(e.BanRate)}");
            if (threats.TryGetValue(e.ChampionId, out var t) && t.WinRate < 0.48)
            {
                score += (0.5 - Smooth(t.WinRate, t.Play, 0.5, 150)) * 150;
                sug.MatchupWinRate = t.WinRate;
                sug.Reasons.Add($"Counter do seu {myName} (você ganha {Pct(t.WinRate)})");
            }
            sug.Score = Math.Round(score, 1);
            list.Add(sug);
        }
        return list.OrderByDescending(x => x.Score).Take(6).ToList();
    }

    // =================================================================== PARTIDA EM ANDAMENTO

    static bool arenaFieldsLogged;
    string lastMeId = ""; // você, da última leitura que informou (para não trocar os times se uma leitura vier sem isso)

    int ChampionFromLive(JsonNode p)
    {
        var raw = p["rawChampionName"]?.GetValue<string>() ?? "";
        var i = raw.IndexOf("displayname_", StringComparison.OrdinalIgnoreCase);
        if (i >= 0 && meta.ChampionByKey.TryGetValue(raw[(i + 12)..], out var id)) return id;
        var name = p["championName"]?.GetValue<string>() ?? "";
        return meta.Champions.Values.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || c.Key.Equals(name, StringComparison.OrdinalIgnoreCase))?.Id ?? 0;
    }

    int SpellFromLive(JsonNode? sp)
    {
        // "GeneratedTip_SummonerSpell_SummonerFlash_DisplayName". Feitiços melhorados na partida vêm com outro nome:
        // Golpear depois do item da selva ("S5_SummonerSmitePlayerGanker", "...SmiteAvatar...") e o Teleporte com
        // 10 min ("S12_SummonerTeleportUpgrade"). Sem isso o feitiço sumia (Teleporte e Golpear invisíveis no painel).
        var raw = sp?["rawDisplayName"]?.GetValue<string>() ?? "";
        const string pre = "GeneratedTip_SummonerSpell_", suf = "_DisplayName";
        var key = raw.StartsWith(pre) ? raw[pre.Length..] : raw;
        if (key.EndsWith(suf)) key = key[..^suf.Length];
        if (meta.SpellByKey.TryGetValue(key, out var id)) return id;
        var bare = System.Text.RegularExpressions.Regex.Replace(key, @"^S\d+_", "");
        if (meta.SpellByKey.TryGetValue(bare, out id)) return id;
        // Variante: o nome começa com o do feitiço base (o mais longo que servir)
        var best = meta.SpellByKey.Keys.Where(k => bare.StartsWith(k, StringComparison.OrdinalIgnoreCase)).OrderByDescending(k => k.Length).FirstOrDefault();
        if (best != null) return meta.SpellByKey[best];
        if (raw != "" && unknownSpells.Add(raw)) Log.Write("Feitiço da partida não reconhecido: " + raw);
        return 0;
    }
    static readonly HashSet<string> unknownSpells = [];

    public async Task<GameView> GameAsync(GameInput input)
    {
        var s = settings();
        var d = input.Data;
        var view = new GameView
        {
            GameTime = d["gameData"]?["gameTime"]?.GetValue<double>() ?? 0,
            GameMode = d["gameData"]?["gameMode"]?.GetValue<string>() ?? "",
        };
        var active = d["activePlayer"];
        var myId = active?["riotId"]?.GetValue<string>() ?? active?["summonerName"]?.GetValue<string>() ?? "";

        var players = new List<PlayerView>();
        foreach (var p in d["allPlayers"] as JsonArray ?? [])
        {
            if (p == null) continue;
            var riotId = p["riotId"]?.GetValue<string>() ?? p["summonerName"]?.GetValue<string>() ?? "";
            var items = (p["items"] as JsonArray ?? []).Select(i => i!["itemID"]!.GetValue<int>()).ToArray();
            var sc = p["scores"];
            var pv = new PlayerView
            {
                RiotId = riotId, ChampionId = ChampionFromLive(p), Team = p["team"]?.GetValue<string>() ?? "",
                Position = Pos.From(p["position"]?.GetValue<string>()), Level = p["level"]?.GetValue<int>() ?? 1,
                Kills = sc?["kills"]?.GetValue<int>() ?? 0, Deaths = sc?["deaths"]?.GetValue<int>() ?? 0,
                Assists = sc?["assists"]?.GetValue<int>() ?? 0, Cs = sc?["creepScore"]?.GetValue<int>() ?? 0,
                Items = items, IsDead = p["isDead"]?.GetValue<bool>() ?? false, Respawn = p["respawnTimer"]?.GetValue<double>() ?? 0,
                Spells = [SpellFromLive(p["summonerSpells"]?["summonerSpellOne"]), SpellFromLive(p["summonerSpells"]?["summonerSpellTwo"])],
                IsMe = riotId == myId, Rank = input.RanksByRiotId.GetValueOrDefault(riotId),
            };
            pv.ItemGold = (p["items"] as JsonArray ?? []).Sum(i => meta.Items.TryGetValue(i!["itemID"]!.GetValue<int>(), out var it)
                ? it.Gold * Math.Max(1, i["count"]?.GetValue<int>() ?? 1) : 0);
            pv.Index = players.Count;
            players.Add(pv);
        }
        var meP = players.FirstOrDefault(p => p.IsMe);
        if (meP != null) lastMeId = meP.RiotId;
        else
        {
            // Leitura sem "quem é você": usa o da leitura anterior; sem isso, chuta o primeiro e avisa que é chute
            meP = lastMeId != "" ? players.FirstOrDefault(p => p.RiotId == lastMeId) : null;
            if (meP == null) { meP = players.FirstOrDefault(); view.MeGuessed = true; }
        }
        if (meP == null) return view;
        meP.IsMe = true;
        view.Me = meP;
        view.Mode = input.Mode;
        var mode = input.Mode;
        if (mode == AnalisadorLoL.Mode.Arena)
        {
            // Arena: a API da partida não diz o time de ninguém (todos vêm como ORDER) e a ordem da lista não é por time.
            // O time vem da seleção de campeões: reconhece pelo nome; com nome oculto, pelo campeão (se só houver um).
            var champCount = players.GroupBy(p => p.ChampionId).ToDictionary(g => g.Key, g => g.Count());
            // Caminho exato: a lista do cliente vem na mesma ordem da partida (confere campeão a campeão antes de usar)
            var teamPuuids = input.ArenaTeam.Select(m => m.Puuid).ToHashSet();
            var aligned = input.ArenaOrder.Count == players.Count && players.Select((p, i) => p.ChampionId == input.ArenaOrder[i].ChampionId).All(x => x);
            bool IsMate(PlayerView p) => aligned ? teamPuuids.Contains(input.ArenaOrder[players.IndexOf(p)].Puuid) : input.ArenaTeam.Any(m =>
                (!string.IsNullOrEmpty(m.Name) && p.RiotId.Split('#')[0].Equals(m.Name, StringComparison.OrdinalIgnoreCase))
                || (m.ChampionId == p.ChampionId && champCount.GetValueOrDefault(p.ChampionId) == 1));
            view.Allies = players.Where(p => p.IsMe || (input.ArenaTeam.Count > 0 && IsMate(p))).ToList();
            // Time guardado de outra partida não conta: só vale se encontrou alguém
            view.ArenaTeamKnown = view.Allies.Count > 1;
            view.ArenaTeamSize = input.ArenaTeamSize > 0 ? input.ArenaTeamSize : players.Count is 18 or 12 or 9 ? 3 : 2;
            foreach (var p in view.Allies) p.Subteam = 1;
            if (!arenaFieldsLogged) { arenaFieldsLogged = true; Log.Write($"Arena: {players.Count} jogadores; seu time reconhecido: {string.Join(", ", view.Allies.Select(p => Name(p.ChampionId)))}."); }
            view.Enemies = players.Where(p => !view.Allies.Contains(p)).ToList();
        }
        else
        {
            view.Allies = players.Where(p => p.Team == meP.Team).ToList();
            view.Enemies = players.Where(p => p.Team != meP.Team).ToList();
        }

        // Rotas ausentes (modos sem rota definida): memória da seleção ou dedução pelo meta
        var tier = AnalisadorLoL.Mode.HasLanes(mode) ? await meta.GetTierListAsync(s.Region, s.Tier) : null;
        var rates = tier != null ? RoleRates(tier) : [];
        foreach (var team in AnalisadorLoL.Mode.HasLanes(mode) ? new[] { view.Allies, view.Enemies } : [])
        {
            foreach (var p in team.Where(p => p.Position == null))
                if (input.KnownPositions.TryGetValue(p.ChampionId, out var kp) && team.All(o => o.Position != kp)) p.Position = kp;
            var missing = team.Where(p => p.Position == null).ToList();
            if (missing.Count == 0) continue;
            var forced = missing.Where(p => p.Spells.Contains(11)).ToDictionary(p => p.ChampionId, _ => Pos.Jungle); // Golpear = selva
            var guess = AssignRoles(missing.Select(p => p.ChampionId).ToList(), rates, team.Where(p => p.Position != null).Select(p => p.Position!).ToList(), forced);
            foreach (var p in missing) if (guess.TryGetValue(p.ChampionId, out var g)) p.Position = g.pos;
        }
        view.MyPosition = meP.Position;
        view.LaneOpponent = view.Enemies.FirstOrDefault(e => e.Position != null && e.Position == meP.Position);
        // Trocado por você na partida (marcar o próprio oponente deduzido volta ao normal)
        if (AnalisadorLoL.Mode.HasLanes(mode) && input.ManualOpponent > 0 && input.ManualOpponent != view.LaneOpponent?.ChampionId
            && view.Enemies.FirstOrDefault(e => e.ChampionId == input.ManualOpponent) is { } chosen)
        {
            view.LaneOpponent = chosen;
            view.OpponentManual = true;
        }
        (view.AllyObjectives, view.EnemyObjectives) = Objectives(d, meP.Team, players);
        if (mode == AnalisadorLoL.Mode.Arena)
        {
            // Na Arena todos vêm no mesmo "time" da API: abates contados pelo seu time de verdade
            view.AllyObjectives.Kills = view.Allies.Sum(p => p.Kills);
            view.EnemyObjectives.Kills = view.Enemies.Sum(p => p.Kills);
        }
        view.AllyGold = view.Allies.Sum(p => p.ItemGold);
        view.EnemyGold = view.Enemies.Sum(p => p.ItemGold);

        if (!AnalisadorLoL.Mode.HasLanes(mode) && meP.ChampionId > 0)
        {
            // Modos sem rota: build do próprio modo (a "rota" guardada é o nome do modo)
            var key = mode.ToUpperInvariant();
            var shop = input.ShopBuild is { } sb0 && sb0.Champ == meP.ChampionId && sb0.Pos == key ? sb0 : ((int, string, string, string)?)null;
            view.BuildRegion = shop is { } y ? y.Item3 : s.Region;
            view.BuildTier = "";
            view.SameAsShop = shop != null;
            var build = mode == AnalisadorLoL.Mode.Unsupported ? null : await meta.GetModeBuildAsync(meP.ChampionId, mode, view.BuildRegion);
            view.Build = build;
            if (build != null) FillBuildPath(view, build, meP, active, shop != null ? input.ShopItems : null);
        }
        else if (meP.Position != null && meP.ChampionId > 0)
        {
            // Mostra a mesma build que foi para a loja do jogo (o jogo só lê a loja ao carregar a partida).
            var shop = input.ShopBuild is { } sb && sb.Champ == meP.ChampionId && sb.Pos == meP.Position ? sb : ((int, string, string, string)?)null;
            (view.BuildRegion, view.BuildTier) = shop is { } x ? (x.Item3, x.Item4) : (s.Region, s.Tier);
            // Oponente trocado na partida: a build passa a ser contra ele (a loja continua com a antiga, o jogo não relê)
            if (view.OpponentManual) shop = null;
            view.SameAsShop = shop != null;
            // Contra o oponente de rota e o time inimigo (com os itens que eles já compraram)
            var build = await advisor.GetAsync(meP.ChampionId, meP.Position, view.BuildRegion, view.BuildTier,
                view.LaneOpponent?.ChampionId ?? 0, 1, view.Enemies);
            // Mesmo estilo (magia ou dano físico) dos itens que foram para a loja, inclusive se você trocar o rival
            if (build != null && build.Runes.FirstOrDefault()?.Style is { } auto)
                build = BuildStyle.For(build, (input.ShopBuild?.Champ == meP.ChampionId && input.ShopItems is { Core.Length: > 0 } sent ? BuildStyle.Of(meta.Items, sent.Core) : null) ?? auto);
            // Com a build na loja, o motivo mostrado é o da build enviada (o jogo só lê a loja ao carregar)
            if (build != null && shop != null) build = build with { Reason = input.ShopItems?.Reason };
            view.Build = build;
            if (build != null) FillBuildPath(view, build, meP, active, shop != null ? input.ShopItems : null);
            if (build != null && view.LaneOpponent != null)
                view.MyMatchup = (await WithCountersAsync(meP.ChampionId, meP.Position, view.BuildRegion, view.BuildTier))?.Counters.FirstOrDefault(m => m.ChampionId == view.LaneOpponent.ChampionId);
        }

        var (threats, situational) = Situational.Analyze(meta, meP, view.Enemies, view.Build, mode);
        view.Threats = threats;
        view.Situational = situational;
        if (view.SameAsShop && input.ShopItems is { } si)
        {
            var inShop = si.Core.Concat(si.Boots).Concat(si.Late).Concat(si.Situational).ToHashSet();
            foreach (var x in situational) x.InShop = inShop.Contains(x.ItemId);
        }
        view.AllyDamage = Situational.Damage(meta, view.Allies);
        return view;
    }

    /// <summary>
    /// Torres, inibidores, dragões, barão, arauto e larvas por time, a partir dos eventos da API da partida.
    /// Torres e inibidores dizem o lado no nome (T1 = azul/ORDER, T2 = vermelho/CHAOS); monstros pelo jogador que abateu.
    /// </summary>
    static (TeamObjectives ally, TeamObjectives enemy) Objectives(JsonNode d, string myTeam, List<PlayerView> players)
    {
        var ally = new TeamObjectives { Kills = players.Where(p => p.Team == myTeam).Sum(p => p.Kills) };
        var enemy = new TeamObjectives { Kills = players.Where(p => p.Team != myTeam).Sum(p => p.Kills) };
        var teamByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in d["allPlayers"] as JsonArray ?? [])
        {
            var team = p?["team"]?.GetValue<string>() ?? "";
            foreach (var k in new[] { "riotId", "riotIdGameName", "summonerName" })
                if (p?[k]?.GetValue<string>() is { Length: > 0 } n) teamByName[n] = team;
        }
        TeamObjectives? For(string? team) => team == null ? null : team == myTeam ? ally : enemy;
        TeamObjectives? ByKiller(JsonNode ev) => For(ev["KillerName"]?.GetValue<string>() is { } k && teamByName.TryGetValue(k, out var t) ? t : null);
        // Estrutura destruída do lado T1 (ORDER) conta ponto para CHAOS, e vice-versa
        TeamObjectives? ByStructure(string? name) => name == null ? null
            : name.Contains("_T1_") || name.Contains("_T1") && name.StartsWith("Barracks") ? For("CHAOS")
            : name.Contains("_T2_") || name.Contains("_T2") && name.StartsWith("Barracks") ? For("ORDER") : null;

        foreach (var ev in d["events"]?["Events"] as JsonArray ?? [])
        {
            if (ev == null) continue;
            switch (ev["EventName"]?.GetValue<string>())
            {
                case "TurretKilled": if (ByStructure(ev["TurretKilled"]?.GetValue<string>()) is { } t1) t1.Towers++; break;
                case "InhibKilled": if (ByStructure(ev["InhibKilled"]?.GetValue<string>()) is { } t2) t2.Inhibitors++; break;
                case "DragonKill": if (ByKiller(ev) is { } t3) t3.Dragons.Add(ev["DragonType"]?.GetValue<string>() ?? "?"); break;
                case "BaronKill": if (ByKiller(ev) is { } t4) t4.Barons++; break;
                case "HeraldKill": if (ByKiller(ev) is { } t5) t5.Heralds++; break;
                case "HordeKill": if (ByKiller(ev) is { } t6) t6.Grubs++; break;
            }
        }
        return (ally, enemy);
    }

    /// <summary>Companheiros da selva: Garrabrasa, Andabrisas e Esmagamusgo (cada um com dois IDs na loja).</summary>
    static readonly HashSet<int> JunglePets = [1101, 1102, 1103, 1105, 1106, 1107];

    void FillBuildPath(GameView view, ChampionBuild build, PlayerView me, JsonNode? active, ShopItems? shop)
    {
        var owned = me.Items.ToHashSet();
        string Status(int id)
        {
            if (owned.Contains(id)) return "comprado";
            if (meta.Items.TryGetValue(id, out var it) && it.From.Any(owned.Contains)) return "em-progresso";
            return "falta";
        }
        bool Exists(int id) => meta.Items.ContainsKey(id);
        bool IsBoots(int id) => meta.Items.TryGetValue(id, out var it) && it.Tags.Contains("Boots") && it.Gold > 300;
        BuildStep Step(int id) => new() { ItemId = id, Status = Status(id) };

        // Com a build na loja: mostra exatamente os mesmos itens do conjunto "AL" (núcleo, botas e finais na mesma ordem).
        var coreIds = shop is { Core.Length: > 0 } ? shop.Core.Where(Exists).ToList() : build.Core.FirstOrDefault()?.Ids.Where(Exists).ToList() ?? [];
        view.CorePath = coreIds.Select(Step).ToList();

        var ownedBoots = me.Items.FirstOrDefault(IsBoots);
        var bootList = shop is { Boots.Length: > 0 } ? shop.Boots : build.Boots.Select(b => b.Ids.FirstOrDefault()).ToArray();
        var bootId = ownedBoots > 0 ? ownedBoots : bootList.FirstOrDefault(Exists);
        if (bootId > 0) view.Boots = Step(bootId);

        view.LateOptions = (shop is { Late.Length: > 0 } ? shop.Late.Where(Exists)
                : build.Late.Select(l => l.Ids.FirstOrDefault()).Where(id => Exists(id) && meta.Items[id].Into.Length == 0 && !coreIds.Contains(id) && !IsBoots(id)).Take(8))
            .Distinct().Select(Step).ToList();

        view.NextItem = view.CorePath.FirstOrDefault(x => x.Status != "comprado")?.ItemId
                        ?? (view.Boots is { Status: not "comprado" } ? (int?)view.Boots.ItemId : null)
                        ?? view.LateOptions.FirstOrDefault(x => x.Status != "comprado")?.ItemId;

        // Selva: o companheiro é a primeira compra. Ele some da mochila quando cresce, por isso só é cobrado no começo.
        if (me.Position == Pos.Jungle && build.Mode == AnalisadorLoL.Mode.Classic)
        {
            var mine = me.Items.FirstOrDefault(JunglePets.Contains);
            var set = shop?.Starters.Any(JunglePets.Contains) == true ? shop.Starters
                : build.Starters.Select(x => x.Ids).FirstOrDefault(ids => ids.Any(JunglePets.Contains)) ?? [];
            var pet = mine > 0 ? mine : set.FirstOrDefault(JunglePets.Contains);
            if (pet > 0 && Exists(pet) && (mine > 0 || view.GameTime < 240))
            {
                view.JungleItem = Step(pet);
                if (mine == 0)
                {
                    view.JungleExtra = set.Where(id => id != pet && Exists(id)).Distinct().ToList();
                    view.NextItem = pet;
                }
            }
        }

        // Próxima habilidade: pontos já gastos (soma dos níveis de Q/W/E/R) indicam a posição na ordem
        var order = build.Skills.FirstOrDefault()?.Order;
        var ab = active?["abilities"];
        if (order != null && ab != null)
        {
            int spent = new[] { "Q", "W", "E", "R" }.Sum(k => ab[k]?["abilityLevel"]?.GetValue<int>() ?? 0);
            if (spent < order.Length) { view.NextSkill = order[spent]; view.NextSkillIndex = spent; }
        }
    }
}
