using System.Text.Json.Nodes;

namespace AnalisadorLoL;

/// <summary>Dados fictícios para ver a interface sem estar numa seleção ou partida.</summary>
public static class Demo
{
    /// <summary>Na demonstração da seleção: você está em duo com o Aliado1 (células 0 e 1).</summary>
    public static Dictionary<int, PartyTag> Parties(List<Slot> _) => new() { [0] = new(1, 2, true, 0), [1] = new(1, 2, true, 0) };

    /// <summary>Na demonstração da partida: duo aliado (Vi + Orianna) e trio inimigo provável (Lee Sin, Jinx, Soraka).</summary>
    public static readonly Dictionary<int, PartyTag> GameParties = new()
    {
        [254] = new(1, 2, true, 0), [61] = new(1, 2, true, 0),
        [64] = new(1, 3, false, 7), [222] = new(1, 3, false, 7), [16] = new(1, 3, false, 7),
    };

    public static readonly Dictionary<int, int> Mastery = new() { [86] = 120_000, [122] = 32_000, [54] = 45_000, [516] = 21_000 };

    /// <summary>"aram-selecao" → ARAM, "arena-partida" → Arena, "selecao" → Summoner's Rift.</summary>
    public static string ModeOf(string demo) => demo.StartsWith("aram") ? Mode.Aram : demo.StartsWith("arena") ? Mode.Arena : demo.StartsWith("tft") ? Mode.Tft : Mode.Classic;

    public static JsonNode Session(string mode) => mode switch
    {
        // ARAM: campeão sorteado (Garen) e banco com 4 opções para trocar
        Mode.Aram => JsonNode.Parse("""
        {
          "localPlayerCellId": 0, "benchEnabled": true, "rerollsRemaining": 1,
          "benchChampions": [ { "championId": 157 }, { "championId": 222 }, { "championId": 103 }, { "championId": 54 } ],
          "myTeam": [
            { "cellId": 0, "championId": 86, "gameName": "Você" }, { "cellId": 1, "championId": 254, "gameName": "Aliado1" },
            { "cellId": 2, "championId": 61, "gameName": "Aliado2" }, { "cellId": 3, "championId": 145, "gameName": "Aliado3" },
            { "cellId": 4, "championId": 111, "gameName": "Aliado4" }
          ],
          "theirTeam": [], "actions": [], "bans": { "myTeamBans": [], "theirTeamBans": [] },
          "timer": { "phase": "FINALIZATION", "adjustedTimeLeftInPhase": 42000 }
        }
        """)!,
        // Arena: sua dupla já escolheu Lee Sin; sua vez de escolher
        Mode.Arena => JsonNode.Parse("""
        {
          "localPlayerCellId": 0,
          "myTeam": [ { "cellId": 0, "championId": 0, "gameName": "Você" }, { "cellId": 1, "championId": 64, "gameName": "Dupla" } ],
          "theirTeam": [],
          "actions": [ [ { "actorCellId": 1, "championId": 64, "completed": true, "isInProgress": false, "type": "pick" } ],
                       [ { "actorCellId": 0, "championId": 0, "completed": false, "isInProgress": true, "type": "pick" } ] ],
          "bans": { "myTeamBans": [], "theirTeamBans": [] },
          "timer": { "phase": "BAN_PICK", "adjustedTimeLeftInPhase": 21000 }
        }
        """)!,
        _ => Session(),
    };

    public static JsonNode Session() => JsonNode.Parse("""
    {
      "localPlayerCellId": 0,
      "myTeam": [
        { "cellId": 0, "championId": 0, "championPickIntent": 86, "assignedPosition": "top", "gameName": "Você" },
        { "cellId": 1, "championId": 254, "assignedPosition": "jungle", "gameName": "Aliado1" },
        { "cellId": 2, "championId": 61, "assignedPosition": "middle", "gameName": "Aliado2" },
        { "cellId": 3, "championId": 0, "championPickIntent": 145, "assignedPosition": "bottom", "gameName": "Aliado3" },
        { "cellId": 4, "championId": 0, "assignedPosition": "utility", "gameName": "Aliado4" }
      ],
      "theirTeam": [
        { "cellId": 5, "championId": 122 }, { "cellId": 6, "championId": 64 }, { "cellId": 7, "championId": 103 },
        { "cellId": 8, "championId": 222 }, { "cellId": 9, "championId": 0 }
      ],
      "actions": [
        [ { "actorCellId": 0, "championId": 238, "completed": true, "isInProgress": false, "type": "ban" },
          { "actorCellId": 5, "championId": 157, "completed": true, "isInProgress": false, "type": "ban" } ],
        [ { "actorCellId": 1, "championId": 254, "completed": true, "isInProgress": false, "type": "pick" },
          { "actorCellId": 2, "championId": 61, "completed": true, "isInProgress": false, "type": "pick" },
          { "actorCellId": 5, "championId": 122, "completed": true, "isInProgress": false, "type": "pick" },
          { "actorCellId": 6, "championId": 64, "completed": true, "isInProgress": false, "type": "pick" },
          { "actorCellId": 7, "championId": 103, "completed": true, "isInProgress": false, "type": "pick" },
          { "actorCellId": 8, "championId": 222, "completed": true, "isInProgress": false, "type": "pick" } ],
        [ { "actorCellId": 0, "championId": 86, "completed": false, "isInProgress": true, "type": "pick" } ]
      ],
      "bans": { "myTeamBans": [], "theirTeamBans": [] },
      "timer": { "phase": "BAN_PICK", "adjustedTimeLeftInPhase": 24000 }
    }
    """)!;

    /// <summary>"selva-selecao": você na selva contra Lee Sin; "selva-aberta-selecao": o caçador inimigo ainda não escolheu.</summary>
    /// <summary>"selva-confirmada-selecao": Kayn confirmado, oponente só provável.</summary>
    public static JsonNode JungleSession(bool open, bool locked = false)
    {
        var s = Session();
        var team = s["myTeam"]!.AsArray();
        team[0]!["assignedPosition"] = "jungle"; team[0]!["championPickIntent"] = 0;
        team[1]!["assignedPosition"] = "top"; team[1]!["championId"] = 266;
        s["actions"]![1]![0]!["championId"] = 266;
        s["actions"]![2]![0]!["championId"] = 0;
        if (open) { s["theirTeam"]![1]!["championId"] = 0; s["actions"]![1]![3]!["completed"] = false; s["actions"]![1]![3]!["championId"] = 0; }
        if (locked)
        {
            team[0]!["championId"] = 141; team[3]!["championId"] = 50; team[4]!["championId"] = 147;
            s["actions"]![2]![0]!["championId"] = 141; s["actions"]![2]![0]!["completed"] = true; s["actions"]![2]![0]!["isInProgress"] = false;
            int[] foes = [133, 102, 45, 122, 115];
            for (int i = 0; i < 5; i++) s["theirTeam"]![i]!["championId"] = foes[i];
            for (int i = 0; i < 4; i++) s["actions"]![1]![i + 2]!["championId"] = foes[i];
            s["timer"]!["phase"] = "FINALIZATION";
        }
        return s;
    }

    /// <summary>"selva-partida": você é a Vi, começo de jogo, ainda sem itens.</summary>
    public static JsonNode JungleGame()
    {
        var g = Game();
        g["activePlayer"]!["riotId"] = "Aliado1#BR1";
        g["gameData"]!["gameTime"] = 20.0;
        g["events"] = new JsonObject { ["Events"] = new JsonArray() };
        foreach (var p in g["allPlayers"]!.AsArray()) { p!["items"] = new JsonArray(); p["level"] = 1; }
        return g;
    }

    static string Player(string riot, string key, string team, string pos, int lvl, int k, int d, int a, int cs, int[] items, string s1, string s2) => $$"""
      { "riotId": "{{riot}}", "rawChampionName": "game_character_displayname_{{key}}", "championName": "{{key}}", "team": "{{team}}",
        "position": "{{pos}}", "level": {{lvl}}, "isDead": false, "respawnTimer": 0,
        "scores": { "kills": {{k}}, "deaths": {{d}}, "assists": {{a}}, "creepScore": {{cs}} },
        "items": [{{string.Join(",", items.Select(i => $"{{\"itemID\":{i},\"count\":1}}"))}}],
        "summonerSpells": { "summonerSpellOne": { "rawDisplayName": "GeneratedTip_SummonerSpell_{{s1}}_DisplayName" },
                            "summonerSpellTwo": { "rawDisplayName": "GeneratedTip_SummonerSpell_{{s2}}_DisplayName" } } }
    """;

    public static JsonNode Game(string mode)
    {
        if (mode == Mode.Classic) return Game();
        var g = Game();
        g["gameData"]!["gameMode"] = mode == Mode.Arena ? "CHERRY" : "ARAM";
        g["events"] = new JsonObject { ["Events"] = new JsonArray() };
        foreach (var p in g["allPlayers"]!.AsArray()) p!["position"] = "";
        if (mode == Mode.Arena)
        {
            // Arena: 8 jogadores em duplas (subtime 1..4); itens com os IDs próprios da Arena
            var arr = g["allPlayers"]!.AsArray();
            while (arr.Count > 8) arr.RemoveAt(arr.Count - 1);
            for (int i = 0; i < arr.Count; i++)
            {
                arr[i]!["subteamId"] = i / 2 + 1;
                arr[i]!["items"] = new JsonArray(new JsonObject { ["itemID"] = 223031, ["count"] = 1 }, new JsonObject { ["itemID"] = 223006, ["count"] = 1 });
            }
        }
        return g;
    }

    public static JsonNode Game()
    {
        var players = new[]
        {
            Player("Você#BR1", "Garen", "ORDER", "TOP", 11, 4, 2, 3, 142, [6631, 3006, 1037, 2055], "SummonerFlash", "SummonerTeleport"),
            Player("Aliado1#BR1", "Vi", "ORDER", "JUNGLE", 10, 3, 3, 6, 98, [6692, 3047, 1036], "SummonerFlash", "SummonerSmite"),
            Player("Aliado2#BR1", "Orianna", "ORDER", "MIDDLE", 11, 2, 1, 5, 160, [6653, 3020, 1052], "SummonerFlash", "SummonerTeleport"),
            Player("Aliado3#BR1", "Kaisa", "ORDER", "BOTTOM", 10, 5, 2, 2, 151, [3124, 3006, 1043], "SummonerFlash", "SummonerHeal"),
            Player("Aliado4#BR1", "Nautilus", "ORDER", "UTILITY", 8, 0, 3, 9, 22, [3190, 3047], "SummonerFlash", "SummonerDot"),
            Player("Inimigo1#BR1", "Aatrox", "CHAOS", "TOP", 11, 3, 3, 2, 150, [6692, 3047, 1028], "SummonerFlash", "S12_SummonerTeleportUpgrade"),
            Player("Inimigo2#BR1", "LeeSin", "CHAOS", "JUNGLE", 10, 4, 4, 3, 102, [6692, 3111], "SummonerFlash", "S5_SummonerSmitePlayerGanker"),
            Player("Inimigo3#BR1", "Ahri", "CHAOS", "MIDDLE", 12, 5, 2, 4, 171, [4645, 3020, 1058], "SummonerFlash", "SummonerDot"),
            Player("Inimigo4#BR1", "Jinx", "CHAOS", "BOTTOM", 10, 2, 4, 3, 140, [3031, 3006], "SummonerFlash", "SummonerHeal"),
            Player("Inimigo5#BR1", "Soraka", "CHAOS", "UTILITY", 8, 0, 2, 10, 18, [3107, 3158], "SummonerFlash", "SummonerExhaust"),
        };
        return JsonNode.Parse($$"""
        {
          "activePlayer": { "riotId": "Você#BR1", "level": 11, "currentGold": 1320,
            "abilities": { "Q": { "abilityLevel": 3 }, "W": { "abilityLevel": 1 }, "E": { "abilityLevel": 5 }, "R": { "abilityLevel": 1 } } },
          "allPlayers": [{{string.Join(",", players)}}],
          "gameData": { "gameMode": "CLASSIC", "gameTime": 1104.5 },
          "events": { "Events": [
            { "EventName": "HordeKill", "KillerName": "Aliado1#BR1" }, { "EventName": "HordeKill", "KillerName": "Aliado1#BR1" },
            { "EventName": "HordeKill", "KillerName": "Inimigo2#BR1" },
            { "EventName": "DragonKill", "DragonType": "Fire", "KillerName": "Aliado1#BR1" },
            { "EventName": "DragonKill", "DragonType": "Water", "KillerName": "Inimigo2#BR1" },
            { "EventName": "DragonKill", "DragonType": "Hextech", "KillerName": "Aliado1#BR1" },
            { "EventName": "HeraldKill", "KillerName": "Inimigo2#BR1" },
            { "EventName": "TurretKilled", "TurretKilled": "Turret_T2_R_03_A", "KillerName": "Aliado3#BR1" },
            { "EventName": "TurretKilled", "TurretKilled": "Turret_T2_C_05_A", "KillerName": "Aliado2#BR1" },
            { "EventName": "TurretKilled", "TurretKilled": "Turret_T1_L_03_A", "KillerName": "Inimigo1#BR1" }
          ] }
        }
        """)!;
    }
    /// <summary>
    /// Detalhe fictício de uma partida do histórico (perfil). "demo" traz a partida como está na lista (campeão, vitória,
    /// abates, itens...) para o jogador em destaque bater com a linha clicada; o resto é sorteado pelo gameId (sempre igual).
    /// </summary>
    public static MatchDetail MatchDetail(long gameId, JsonNode? demo)
    {
        int D(string k) => demo?[k] is JsonValue v && v.TryGetValue<int>(out var x) ? x : 0;
        int[] Arr(string k) => (demo?[k] as JsonArray)?.Select(n => n?.GetValue<int>() ?? 0).ToArray() ?? [];
        var rnd = new Random((int)(gameId % int.MaxValue));
        var myChamp = D("championId") is > 0 and var mc ? mc : 86;
        var arena = demo?["gameMode"]?.GetValue<string>() == "CHERRY";
        int[] pool = [86, 254, 61, 145, 111, 266, 64, 103, 222, 16, 157, 54, 122, 516, 35, 8, 245, 875, 11, 59];
        var others = pool.Where(c => c != myChamp).OrderBy(_ => rnd.Next()).ToList();
        int[] items = [6699, 6698, 3111, 6333, 3067, 3124, 3006, 3153, 6672, 6676, 3302, 3041, 3089, 4646, 3175, 4633, 4645, 6655, 3020, 3031, 3036, 3046, 3072, 3157, 3065, 3075, 3068, 3190, 3107, 3047];
        int[] keys = [8005, 8010, 8112, 8214, 8229, 8437, 8021, 8128, 8351];
        int[] subs = [8000, 8100, 8200, 8300, 8400];
        string[] tiers = ["IRON", "BRONZE", "SILVER", "GOLD", "PLATINUM", "EMERALD", "DIAMOND", "SEM ELO"];
        string[] divs = ["I", "II", "III", "IV"];
        var dur = D("duration") is > 0 and var dd ? dd : 1800;
        MatchPlayer Make(int i, int champ, bool me)
        {
            var k = rnd.Next(0, 14); var d = rnd.Next(1, 11); var a = rnd.Next(0, 18);
            var it = Enumerable.Range(0, 6).Select(_ => rnd.Next(10) < 8 ? items[rnd.Next(items.Length)] : 0).Append(rnd.Next(3) switch { 0 => 3340, 1 => 3364, _ => 3363 }).ToArray();
            var tier = tiers[rnd.Next(tiers.Length)];
            var rank = new RankInfo(tier, tier == "SEM ELO" ? "" : divs[rnd.Next(4)], rnd.Next(100), 0, 0);
            var p = new MatchPlayer(me ? "Você" : $"Jogador{i + 1}", "BR1", champ, rnd.Next(11, 19), 4, i % 5 == 1 ? 11 : rnd.Next(2) == 0 ? 14 : 12,
                arena ? 0 : keys[rnd.Next(keys.Length)], arena ? 0 : subs[rnd.Next(subs.Length)], k, d, a,
                rnd.Next(6000, 42000), rnd.Next(7000, 17000), i % 5 == 4 ? rnd.Next(15, 60) : rnd.Next(120, 300), arena ? 0 : rnd.Next(8, 70),
                arena ? 0 : rnd.Next(0, 6), it, [], me, rank);
            if (me && demo != null)
                p = p with { Kills = D("kills"), Deaths = D("deaths"), Assists = D("assists"), Cs = D("cs"), Gold = D("gold"), Items = Arr("items"), Augments = Arr("augments") };
            return p;
        }
        var teams = new List<MatchTeam>();
        if (arena)
        {
            var myPlace = Math.Clamp(D("placement") is > 0 and var pl ? pl : 3, 1, 6);
            for (int t = 0; t < 6; t++)
            {
                var place = t + 1;
                var ps = Enumerable.Range(0, 3).Select(j => Make(t * 3 + j, place == myPlace && j == 0 ? myChamp : others[(t * 3 + j) % others.Count], place == myPlace && j == 0)).ToList();
                teams.Add(new MatchTeam(t + 1, place == 1, place, 0, 0, 0, ps));
            }
        }
        else
        {
            var win = demo?["win"]?.GetValue<bool>() ?? true;
            var blue = Enumerable.Range(0, 5).Select(j => Make(j, j == 0 ? myChamp : others[j], j == 0)).ToList();
            var red = Enumerable.Range(5, 5).Select(j => Make(j, others[j], false)).ToList();
            teams.Add(new MatchTeam(100, win, 0, win ? 9 : 3, win ? 3 : 1, win ? 1 : 0, blue));
            teams.Add(new MatchTeam(200, !win, 0, win ? 3 : 9, win ? 1 : 3, win ? 0 : 1, red));
        }
        return new MatchDetail(gameId, D("queueId"), demo?["gameMode"]?.GetValue<string>() ?? "CLASSIC", dur, teams);
    }
}
