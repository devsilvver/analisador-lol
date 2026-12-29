using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace AnalisadorLoL;

/// <summary>
/// Atualização automática da versão instalada.
/// - Confere a última versão publicada no GitHub do projeto 1 min depois de abrir e a cada 2 h, e quando uma partida acaba (uma consulta pequena,
///   sem nada rodando entre uma e outra).
/// - Só age no app instalado pelo instalador (tem o desinstalador ao lado). A cópia solta (pasta dist, versão pessoal)
///   nunca é trocada.
/// - Nunca baixa nem instala durante fila, seleção de campeões ou partida: espera acabar.
/// - Baixa só do GitHub oficial, por HTTPS, conferindo o tamanho e o SHA-256 que o próprio GitHub publica.
/// - Instala em silêncio (Inno Setup) e o instalador reabre o app na versão nova.
/// </summary>
public sealed class Updater : IDisposable
{
    const string Repo = "devsilvver/analisador-lol";
    const string ApiUrl = "https://api.github.com/repos/" + Repo + "/releases/latest";
    const string DownloadPrefix = "https://github.com/" + Repo + "/releases/download/";
    static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(1), Every = TimeSpan.FromHours(2), WaitSafe = TimeSpan.FromSeconds(30),
        AfterGame = TimeSpan.FromMinutes(30), AskAgain = TimeSpan.FromHours(6);

    // Cópia de testes: endereço da "API" e dos downloads trocáveis por variável (servidor local), nunca no app normal.
    static readonly string Api = Program.Demo && Environment.GetEnvironmentVariable("ANALISADOR_ATUALIZAR_API") is { Length: > 0 } a ? a : ApiUrl;
    static readonly string? DemoPrefix = Program.Demo ? Environment.GetEnvironmentVariable("ANALISADOR_ATUALIZAR_BAIXAR") : null;

    readonly Func<string> phase;
    readonly System.Threading.Timer timer;
    readonly object gate = new();
    int busy;

    /// <summary>Versão nova disponível (null = nenhuma), estado para a tela e se o usuário já pediu para atualizar.</summary>
    public string? Available { get; private set; }
    public string Status { get; private set; } = "";
    public bool Requested { get; private set; }
    /// <summary>Algo mudou (para a tela e a bandeja).</summary>
    public event Action? Changed;
    /// <summary>Versão nova encontrada num momento em que dá para avisar (fora de partida).</summary>
    public event Action<string>? Found;
    /// <summary>Instalador iniciado: o app deve fechar já (o instalador espera ele sair).</summary>
    public event Action? Installing;

    string? assetUrl, assetDigest;
    long assetSize;
    bool recheck;
    DateTime nextAsk = DateTime.MinValue;
    /// <summary>A tela deve perguntar se atualiza agora (fica até você responder; "Depois" volta a perguntar em 6 h ou ao reabrir o app).</summary>
    public bool Ask { get; private set; }
    /// <summary>A janela está na tela? Reabre do mesmo jeito: escondida na bandeja se estava escondida.</summary>
    public Func<bool>? WindowShown { get; set; }
    DateTime lastCheck = DateTime.MinValue;

    public static string Current => Application.ProductVersion.Split('+')[0].Split('-')[0];

    /// <summary>
    /// Só o app instalado se atualiza: precisa do desinstalador do Inno Setup na mesma pasta e não pode ser a versão pessoal.
    /// </summary>
    public static bool Enabled
    {
        get
        {
            if (Application.ProductVersion.Contains("pessoal", StringComparison.OrdinalIgnoreCase)) return false;
            try { return File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe")); } catch { return false; }
        }
    }

    public Updater(Func<string> phase)
    {
        this.phase = phase;
        timer = new System.Threading.Timer(_ => _ = TickAsync(), null, Timeout.Infinite, Timeout.Infinite);
        if (Enabled) { Log.Write($"Atualização automática ligada (versão {Current})."); Arm(Program.Demo && Api != ApiUrl ? TimeSpan.FromSeconds(3) : FirstCheck); }
    }

    void Arm(TimeSpan due) { try { timer.Change(due, Timeout.InfiniteTimeSpan); } catch (ObjectDisposedException) { } }

    /// <summary>Fila, seleção e partida (ou o jogo aberto) não são hora de atualizar.</summary>
    public bool SafeNow()
    {
        var ph = phase();
        if (ph is "Matchmaking" or "ReadyCheck" or "ChampSelect" or "GameStart" or "InProgress" or "Reconnect") return false;
        if (Program.Demo) return true; // a cópia de testes não olha o jogo aberto no PC
        try
        {
            var game = Process.GetProcessesByName("League of Legends");
            foreach (var p in game) p.Dispose();
            if (game.Length > 0) return false;
        }
        catch { }
        return true;
    }

    /// <summary>A fase do cliente mudou: se havia algo esperando, vê se já pode.</summary>
    public void OnPhase()
    {
        if (!Enabled) return;
        if (phase() == "EndOfGame" && !Requested && DateTime.UtcNow - lastCheck >= AfterGame) recheck = true;
        if (Requested || recheck || (Available != null && DateTime.UtcNow >= nextAsk)) Arm(TimeSpan.FromSeconds(2));
    }

    /// <summary>"Depois": some com a pergunta por enquanto (o botão da barra lateral continua).</summary>
    public void Later() { Ask = false; nextAsk = DateTime.UtcNow + AskAgain; Changed?.Invoke(); }

    async Task TickAsync()
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        var next = Every;
        try
        {
            if (lastCheck == DateTime.MinValue) CleanDownloads();
            // Consulta o GitHub no máximo a cada 2 h (ou no fim de uma partida); esperando a partida acabar, só olha a fase (sem rede).
            if (recheck || (!Requested && DateTime.UtcNow - lastCheck >= Every - TimeSpan.FromMinutes(1))) { recheck = false; lastCheck = DateTime.UtcNow; await CheckAsync(); }
            if (Available != null)
            {
                if (!SafeNow()) next = WaitSafe; // espera a partida/fila acabar sem gastar nada além de olhar a fase
                else if (Requested) { await InstallAsync(); next = Every; }
                else if (DateTime.UtcNow >= nextAsk) { nextAsk = DateTime.UtcNow + AskAgain; Ask = true; Changed?.Invoke(); Found?.Invoke(Available); }
            }
        }
        catch (Exception ex)
        {
            Log.Write("Atualização: " + ex.Message);
            // Falha no download/conferência: não tenta de novo sozinho (o usuário clica de novo); falha na consulta: tenta em 1 h.
            if (Requested) { Requested = false; SetStatus("Falhou"); next = Every; }
            else next = TimeSpan.FromHours(1);
        }
        finally { Volatile.Write(ref busy, 0); }
        Arm(next);
    }

    static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 }) { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AnalisadorLoL", Current));
        return http;
    }

    async Task CheckAsync()
    {
        using var http = NewClient(TimeSpan.FromSeconds(20));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        var json = JsonNode.Parse(await http.GetStringAsync(Api))!;
        var tag = json["tag_name"]?.GetValue<string>() ?? "";
        if (json["draft"]?.GetValue<bool>() == true || json["prerelease"]?.GetValue<bool>() == true) return;
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest) || !Version.TryParse(Current, out var mine) || latest <= mine)
        {
            if (Available != null) { Available = null; Ask = false; Status = ""; Changed?.Invoke(); }
            return;
        }
        var ver = tag.TrimStart('v', 'V');
        var name = $"AnalisadorLoL-Instalador-{ver}.exe";
        var asset = (json["assets"] as JsonArray ?? []).FirstOrDefault(x => x?["name"]?.GetValue<string>() == name);
        var url = asset?["browser_download_url"]?.GetValue<string>() ?? "";
        var size = asset?["size"]?.GetValue<long>() ?? 0;
        var digest = asset?["digest"]?.GetValue<string>() ?? "";
        // Só o instalador publicado no repositório oficial, com tamanho razoável e SHA-256 informado pelo GitHub.
        if (!(url.StartsWith(DownloadPrefix + tag + "/") || (DemoPrefix is { Length: > 0 } && url.StartsWith(DemoPrefix)))
            || size < 1_000_000 || size > 300_000_000 || !digest.StartsWith("sha256:") || digest.Length != 71)
        {
            Log.Write($"Atualização {ver} ignorada: instalador ausente ou sem conferência ({name}).");
            return;
        }
        lock (gate) { assetUrl = url; assetSize = size; assetDigest = digest[7..].ToLowerInvariant(); }
        if (Available != ver) { Log.Write($"Versão nova disponível: {ver} (instalada: {Current})."); nextAsk = DateTime.MinValue; }
        Available = ver;
        Status = Requested ? Status : "";
        Changed?.Invoke();
    }

    /// <summary>Botão "Atualizar" da tela: procura na hora (sem esperar a próxima consulta) e, se houver versão nova, já atualiza.</summary>
    public async Task<string> CheckNowAsync()
    {
        if (!Enabled) return "Esta cópia não se atualiza sozinha.";
        if (Requested) return $"A atualização para a versão {Available} já está em andamento.";
        if (Interlocked.Exchange(ref busy, 1) == 1) return "Já estou procurando, tente de novo em instantes.";
        var failed = false; var limited = false;
        try { recheck = false; lastCheck = DateTime.UtcNow; await CheckAsync(); }
        catch (Exception ex) { failed = true; limited = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests }; Log.Write("Procurar atualização: " + ex.Message); }
        finally { Volatile.Write(ref busy, 0); }
        Arm(failed ? TimeSpan.FromHours(1) : Every); // o relógio pode ter tocado durante a consulta
        if (Available != null) return Request();
        if (limited) return "O GitHub limitou as consultas desta internet por enquanto. Tente de novo daqui a até 1 hora.";
        return failed ? "Não deu para procurar atualização agora. Confira a internet e tente de novo." : $"Você já está na versão mais nova ({Current}).";
    }

    /// <summary>O usuário clicou em atualizar (no aviso ou no menu da bandeja).</summary>
    public string Request()
    {
        if (!Enabled || Available == null) return "Nenhuma atualização disponível.";
        if (Status == "Falhou") recheck = true; // tentar de novo: confere de novo o que está publicado
        Requested = true;
        Ask = false;
        if (!SafeNow())
        {
            Status = "Depois da partida";
            Log.Write($"Atualização para {Available} pedida durante fila/seleção/partida: fica para depois.");
            Changed?.Invoke();
            Arm(WaitSafe);
            return $"A versão {Available} será instalada quando a partida acabar.";
        }
        Arm(TimeSpan.Zero);
        return $"Baixando a versão {Available}…";
    }

    async Task InstallAsync()
    {
        string url, digest; long size;
        lock (gate) { url = assetUrl!; digest = assetDigest!; size = assetSize; }
        var ver = Available!;
        var dir = DownloadDir;
        Directory.CreateDirectory(dir);
        CleanDownloads();
        var file = Path.Combine(dir, $"AnalisadorLoL-Instalador-{ver}.exe");

        SetStatus("Baixando 0%");
        Log.Write($"Baixando a atualização {ver} ({size / 1048576.0:0.0} MB).");
        try { await DownloadAsync(url, file, size, digest); }
        catch { CleanDownloads(); throw; } // arquivo incompleto ou recusado não fica no disco

        // Pode ter começado uma fila/partida durante o download: espera de novo.
        if (!SafeNow()) { SetStatus("Depois da partida"); Arm(WaitSafe); return; }

        SetStatus("Instalando");
        Log.Write($"Atualização {ver} baixada e conferida (SHA-256 ok). Instalando em silêncio e fechando o app.");
        // O instalador espera este processo fechar (/ESPERAR) e reabre o app (/ABRIR) já na versão nova.
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            WorkingDirectory = dir,
            Arguments = $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /ESPERAR={Environment.ProcessId} /ABRIR={(WindowShown?.Invoke() == false ? "bandeja" : "janela")}",
        };
        Program.ReleaseInstanceLock(); // o instalador confere se o app está aberto pela trava de instância única
        Process.Start(psi)?.Dispose();
        Installing?.Invoke();
    }

    /// <summary>Baixa conferindo HTTPS, tamanho e SHA-256 enquanto grava.</summary>
    async Task DownloadAsync(string url, string file, long size, string digest)
    {
        using var http = NewClient(TimeSpan.FromMinutes(10));
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        var final = resp.RequestMessage?.RequestUri;
        if (final == null || (final.Scheme != "https" && DemoPrefix is not { Length: > 0 })) throw new InvalidOperationException("download fora de HTTPS");
        await using var src = await resp.Content.ReadAsStreamAsync();
        await using var dst = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 81920);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buf = new byte[81920];
        long got = 0; int read, lastPct = 0;
        while ((read = await src.ReadAsync(buf)) > 0)
        {
            got += read;
            if (got > size) throw new InvalidOperationException("download maior que o esperado");
            sha.AppendData(buf, 0, read);
            await dst.WriteAsync(buf.AsMemory(0, read));
            var pct = (int)(got * 100 / size);
            if (pct >= lastPct + 10) { lastPct = pct - pct % 10; SetStatus($"Baixando {lastPct}%"); }
        }
        if (got != size) throw new InvalidOperationException($"tamanho errado ({got} de {size} bytes)");
        var hash = Convert.ToHexStringLower(sha.GetHashAndReset());
        if (hash != digest) throw new InvalidOperationException("SHA-256 não confere com o publicado no GitHub");
    }

    static string DownloadDir => Path.Combine(Paths.Local, Program.Demo ? "atualizacao-demo" : "atualizacao");

    /// <summary>Apaga instaladores baixados antes (o da última atualização já foi usado).</summary>
    static void CleanDownloads()
    {
        try { if (Directory.Exists(DownloadDir)) foreach (var f in Directory.GetFiles(DownloadDir)) try { File.Delete(f); } catch { } }
        catch { }
    }

    void SetStatus(string s) { Status = s; Changed?.Invoke(); }

    /// <summary>Dados para a tela (botão na barra lateral).</summary>
    public object? ToDto() => Enabled ? new { version = Available, status = Status, requested = Requested, ask = Ask, current = Current } : null;

    public void Dispose() => timer.Dispose();
}
