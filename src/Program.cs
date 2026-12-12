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
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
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
