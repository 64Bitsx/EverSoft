using System.Text.Json;
using EverSoft.Core.Dominio;
using EverSoft.Core.Util;

namespace EverSoft.Core.Configuracao;

/// <summary>
/// O que o app guarda entre uma abertura e outra (estado.json): abas de horário,
/// lista da Justifica, Agenda, Disparo... Mesmo formato do EverSoft.py.
/// </summary>
public class Estado
{
    public List<Slot> Slots { get; set; } = new();
    public List<RegistroJustifica> Justifica { get; set; } = new();
    public List<ItemAgenda> Agenda { get; set; } = new();
    public List<ItemDisparo> Disparo { get; set; } = new();
    public string HoraLembrete { get; set; } = "";
    public string AbaAtiva { get; set; } = "";

    private readonly object _trava = new();
    private string _caminho = "";

    public static Estado Carregar(string caminho)
    {
        Estado e = new();
        try
        {
            if (File.Exists(caminho))
                e = JsonSerializer.Deserialize<Estado>(LerComTentativas(caminho), Json.Opcoes) ?? new Estado();
        }
        catch (JsonException ex)
        {
            // Guarda o arquivo estragado antes que a próxima gravação o substitua por um estado vazio:
            // assim as abas e a Justifica ainda podem ser recuperadas à mão.
            string copia = $"{caminho}.corrompido-{DateTime.Now:yyyyMMdd_HHmmss}";
            try { File.Copy(caminho, copia, overwrite: true); } catch { copia = "(não foi possível copiar)"; }
            Log.Erro($"estado.json inválido: {ex.Message}. Cópia guardada em {copia}");
            e = new Estado();
        }
        e._caminho = caminho;
        foreach (var s in e.Slots) s.Normalizar();
        return e;
    }

    /// <summary>
    /// Lê o arquivo tentando algumas vezes: um erro de leitura passageiro (rede, antivírus)
    /// não pode ser tratado como arquivo estragado, senão o estado bom seria substituído por um vazio.
    /// </summary>
    private static string LerComTentativas(string caminho)
    {
        for (int tentativa = 1; ; tentativa++)
        {
            try { return File.ReadAllText(caminho); }
            catch (IOException) when (tentativa < 5) { Thread.Sleep(200); }
        }
    }

    public void Salvar()
    {
        lock (_trava)
        {
            // A tela e as tarefas em segundo plano mexem nas listas; se uma delas mudar no meio
            // da serialização, o .NET lança InvalidOperationException ou ArgumentOutOfRangeException.
            // O arquivo só é escrito depois de serializar, então basta tentar de novo.
            string conteudo;
            for (int tentativa = 1; ; tentativa++)
            {
                try { conteudo = JsonSerializer.Serialize(this, Json.Opcoes); break; }
                catch (Exception e) when (e is InvalidOperationException or ArgumentOutOfRangeException && tentativa < 10)
                {
                    Thread.Sleep(20);
                }
            }
            Json.SalvarAtomico(_caminho, conteudo);
        }
    }
}

/// <summary>Uma linha da aba Justifica.</summary>
public class RegistroJustifica
{
    public string Nome { get; set; } = "";
    public string Justificativa { get; set; } = "";
    public string Data { get; set; } = "";
    public string Horario { get; set; } = "";
    public string Frequencia { get; set; } = "";
}

/// <summary>Uma linha da aba Agenda (lembretes).</summary>
public class ItemAgenda
{
    public string Nome { get; set; } = "";
    public string Numero { get; set; } = "";
    public string Mensagem { get; set; } = "";
    public string Apostila { get; set; } = "";
    public string Aula { get; set; } = "";
    public string Novatos { get; set; } = "";
}

/// <summary>Uma linha da aba Disparo (boletins).</summary>
public class ItemDisparo
{
    public string Nome { get; set; } = "";
    public string Numero { get; set; } = "";
}
