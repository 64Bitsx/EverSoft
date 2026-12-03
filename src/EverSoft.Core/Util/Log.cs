namespace EverSoft.Core.Util;

/// <summary>Registro de erros em dados_app/erros.log. Nunca lança exceção.</summary>
public static class Log
{
    /// <summary>Pasta onde o erros.log é gravado. O AppConfig define ao carregar.</summary>
    public static string? Pasta { get; set; }

    /// <summary>Tamanho a partir do qual o erros.log é arquivado (1 MB).</summary>
    public const long TamanhoMaximo = 1024 * 1024;

    public static void Erro(string mensagem) => Gravar(Pasta, mensagem);

    /// <summary>Acrescenta a mensagem ao erros.log de <paramref name="pasta"/>.</summary>
    public static void Gravar(string? pasta, string mensagem)
    {
        try
        {
            if (string.IsNullOrEmpty(pasta)) return;
            Directory.CreateDirectory(pasta);
            string arq = Path.Combine(pasta, "erros.log");
            // Mantém o log pequeno: passou do limite, vira erros.old.log (o anterior é descartado).
            try
            {
                if (File.Exists(arq) && new FileInfo(arq).Length > TamanhoMaximo)
                    File.Move(arq, Path.Combine(pasta, "erros.old.log"), overwrite: true);
            }
            catch { /* outro PC arquivou primeiro ou está com o log aberto: grava assim mesmo */ }
            File.AppendAllText(arq,
                $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {mensagem}{Environment.NewLine}");
        }
        catch
        {
            // O log nunca pode derrubar o app.
        }
    }
}
