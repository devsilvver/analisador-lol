using System.Diagnostics;

namespace AnalisadorLoL;

static class Program
{
    /// <summary>Cópia de testes (variável ANALISADOR_DEMO): roda ao lado do app normal, sem disputar a instância única.</summary>
    public static readonly bool Demo = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANALISADOR_DEMO"));
    static readonly string Suffix = Demo ? "_demo" : "";
    public static readonly string ShowEventName = "AnalisadorLoL_mostrar" + Suffix;
    /// <summary>Iniciado pelo Windows ou reiniciado sozinho: começa escondido na bandeja.</summary>
    public static bool StartHidden { get; private set; }
    /// <summary>Reaberto pelo instalador depois de uma atualização automática.</summary>
    public static bool JustUpdated { get; private set; }
    static readonly DateTime Started = DateTime.Now;
    static int relaunching;

    [STAThread]
    static void Main(string[] args)
    {
        StartHidden = args.Contains("--bandeja");
        var restarted = args.Contains("--reiniciado");
        JustUpdated = args.Contains("--atualizado");

        var mutex = instanceLock = new Mutex(false, "AnalisadorLoL_instancia_unica" + Suffix);
        bool owned;
        // Reinício automático: espera a cópia antiga terminar de fechar.
        try { owned = mutex.WaitOne(restarted || JustUpdated ? 15000 : 0); }
        catch (AbandonedMutexException) { owned = true; }
        if (!owned)
        {
            // Já está aberto (talvez escondido na bandeja): só pede para a cópia aberta aparecer.
            try { using var ev = EventWaitHandle.OpenExisting(ShowEventName); ev.Set(); } catch { }
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("Erro na tela (o app continua): " + e.Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("Erro em tarefa: " + e.Exception.GetBaseException().Message); e.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Write("Erro fatal: " + e.ExceptionObject);
            Relaunch("erro fatal");
        };

        if (restarted) Log.Write("App reaberto sozinho na bandeja.");
        if (JustUpdated) Log.Write("App reaberto pelo instalador depois da atualização automática.");
        Life.Start(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        Life.End("fechado normalmente");
        GC.KeepAlive(mutex);
    }

    static Mutex? instanceLock;

    /// <summary>Solta a trava de instância única antes de fechar para atualizar (o instalador confere essa trava).</summary>
    public static void ReleaseInstanceLock()
    {
        var m = Interlocked.Exchange(ref instanceLock, null);
        if (m == null) return;
        try { m.ReleaseMutex(); } catch { }
        m.Dispose();
    }

    /// <summary>Abre uma cópia nova escondida na bandeja (a atual está para fechar).</summary>
    public static void Relaunch(string reason)
    {
        if (Demo || Interlocked.Exchange(ref relaunching, 1) == 1) return;
        // Evita ciclo de reinícios: se caiu logo depois de abrir, não insiste.
        if (DateTime.Now - Started < TimeSpan.FromMinutes(1)) { Log.Write($"Não reaberto ({reason}): caiu menos de 1 minuto após abrir."); return; }
        try
        {
            Log.Write($"Reabrindo sozinho: {reason}.");
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--bandeja --reiniciado") { UseShellExecute = false });
        }
        catch (Exception ex) { Log.Write("Falha ao reabrir: " + ex.Message); }
    }
}

/// <summary>
/// Registra abertura e fechamento do app. Se a execução anterior sumiu sem fechar (morta por outro programa,
/// queda de energia...), o registro diz quando foi o último sinal de vida. Custa uma gravação minúscula por minuto.
/// </summary>
static class Life
{
    static readonly string File_ = Path.Combine(Paths.Local, Program.Demo ? "em-execucao-demo.txt" : "em-execucao.txt");
    static string opened = "";

    public static void Start(string[] args)
    {
        try
        {
            if (File.Exists(File_))
            {
                var old = File.ReadAllText(File_).Split('|');
                if (old.Length >= 3)
                    Log.Write($"A execução anterior (pid {old[0]}, aberta {old[1]}) terminou sem fechar normalmente; último sinal de vida {old[2]}. " +
                              "Costuma ser outro programa encerrando o app (ex.: um processo pai que fechou).");
            }
            string parent = "?";
            try { parent = ParentName(); } catch { }
            var ver = typeof(Life).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "?";
            Log.Write($"{(Program.Demo ? "Cópia de demonstração aberta" : "App aberto")}: versão {ver}, pid {Environment.ProcessId}, aberto por {parent}{(args.Length > 0 ? ", " + string.Join(" ", args) : "")}.");
            opened = DateTime.Now.ToString("dd/MM HH:mm:ss");
            Beat();
        }
        catch { }
    }

    /// <summary>Atualiza o "último sinal de vida" (chamado pelo vigia da tela, a cada minuto).</summary>
    public static void Beat()
    {
        try { File.WriteAllText(File_, $"{Environment.ProcessId}|{opened}|{DateTime.Now:dd/MM HH:mm:ss}"); } catch { }
    }

    static int ended;
    public static void End(string reason)
    {
        if (Interlocked.Exchange(ref ended, 1) == 1) return; // só o primeiro motivo vale
        try { File.Delete(File_); } catch { }
        Log.Write($"App fechado: {reason}.");
    }

    static string ParentName()
    {
        using var me = System.Diagnostics.Process.GetCurrentProcess();
        var pbi = new PBI();
        if (NtQueryInformationProcess(me.Handle, 0, ref pbi, System.Runtime.InteropServices.Marshal.SizeOf(pbi), out _) != 0) return "?";
        try { using var p = System.Diagnostics.Process.GetProcessById((int)pbi.Parent); return p.ProcessName; }
        catch { return "processo já fechado"; }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct PBI { public IntPtr R1, Peb, R2a, R2b, UniqueId, Parent; }
    [System.Runtime.InteropServices.DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(IntPtr h, int cls, ref PBI info, int len, out int ret);
}
