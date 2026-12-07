using EverSoft.Core.Configuracao;

namespace EverSoft.Core.Automacao;

/// <summary>
/// Envio da aba Disparos: para cada contato abre a conversa, manda a imagem (se marcada),
/// depois o áudio (se marcado) e por fim o texto, exatamente como foi escrito
/// (quebras de linha, espaços e emojis vão junto, porque o texto é colado pela área de transferência).
/// </summary>
public static class EnvioDisparos
{
    public static readonly string[] ExtensoesImagem = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" };
    public static readonly string[] ExtensoesAudio = { ".ogg", ".opus", ".mp3", ".m4a", ".wav", ".aac" };

    /// <summary>Confere o que vai ser enviado. Devolve a mensagem de erro, ou null se está tudo certo.</summary>
    public static string? Validar(string? texto, string? imagem, string? audio)
    {
        if (imagem is not null && !File.Exists(imagem)) return "A imagem escolhida não foi encontrada:\n" + imagem;
        if (audio is not null && !File.Exists(audio)) return "O áudio escolhido não foi encontrado:\n" + audio;
        if (string.IsNullOrWhiteSpace(texto) && imagem is null && audio is null)
            return "Escreva o texto ou marque uma imagem/áudio para disparar.";
        return null;
    }

    public static async Task<ResultadoEnvio> EnviarAsync(
        IWhatsApp wa, IReadOnlyList<ItemDisparo> contatos, string? texto, string? imagem, string? audio, WhatsAppConfig cfg,
        Action<string> log, Action<int, int>? progresso = null, CancellationToken ct = default)
    {
        var erro = Validar(texto, imagem, audio);
        if (erro is not null) throw new InvalidOperationException(erro);
        bool temTexto = !string.IsNullOrWhiteSpace(texto);
        var itens = contatos.Where(c => !string.IsNullOrWhiteSpace(c.Numero)).ToList();
        var falhas = new List<string>();
        int enviados = 0;
        await wa.AbrirAsync(log, ct);
        try
        {
            for (int i = 0; i < itens.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var c = itens[i];
                progresso?.Invoke(i + 1, itens.Count);
                log($"[{i + 1}/{itens.Count}] {c.Nome} ({c.Numero})");
                try
                {
                    if (!await wa.AbrirConversaAsync(c.Numero, ct))
                    {
                        falhas.Add($"{c.Nome} ({c.Numero}): número sem WhatsApp");
                        log("  número sem WhatsApp, pulando.");
                        continue;
                    }
                    if (imagem is not null) await wa.EnviarArquivoAsync(imagem, ct);
                    if (audio is not null) await wa.EnviarArquivoAsync(audio, ct);
                    if (temTexto) await wa.EnviarTextoAsync(texto!, ct);
                    enviados++;
                    await Task.Delay(TimeSpan.FromSeconds(cfg.EsperaEntreAlunos), ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (JanelaPerdidaException e)
                {
                    falhas.Add($"Envio parado em {c.Nome}: {e.Message}");
                    log("  ERRO: " + e.Message);
                    return new(enviados, itens.Count, falhas, true);
                }
                catch (Exception e)
                {
                    falhas.Add($"{c.Nome} ({c.Numero}): {e.Message}");
                    log("  ERRO: " + e.Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            log("Envio interrompido.");
            return new(enviados, itens.Count, falhas, true);
        }
        return new(enviados, itens.Count, falhas, false);
    }
}
