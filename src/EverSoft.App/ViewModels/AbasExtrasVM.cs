using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EverSoft.Core.Automacao;
using EverSoft.Core.Configuracao;
using EverSoft.Core.Dominio;
using EverSoft.Core.Util;

namespace EverSoft.App.ViewModels;

/// <summary>Linha da aba Justifica, com a matrícula buscada pelo nome.</summary>
public class LinhaJustificaVM
{
    public RegistroJustifica Registro { get; }
    public string Matricula { get; }
    public string Data => Texto.ParseData(Registro.Data) is { } d ? d.ToString("dd/MM/yyyy") : "";
    public LinhaJustificaVM(RegistroJustifica r, string matricula) { Registro = r; Matricula = matricula; }
}

/// <summary>Aba Justifica: faltosos do dia e envio da lista ao grupo.</summary>
public partial class JustificaVM : ObservableObject
{
    private readonly MainViewModel _main;
    public ObservableCollection<LinhaJustificaVM> Linhas { get; } = new();
    public ObservableCollection<string> Faixas { get; } = new();
    [ObservableProperty] private LinhaJustificaVM? _selecionada;
    [ObservableProperty] private string? _faixa;
    [ObservableProperty] private string _previa = "";
    [ObservableProperty] private string _resumo = "";

    public JustificaVM(MainViewModel main) => _main = main;

    /// <param name="faixaDoRelogio">true = seleciona a faixa do horário atual do computador
    /// (usado no botão "Preenche justificados").</param>
    public void Recarregar(bool faixaDoRelogio = false)
    {
        var n = _main.Nucleo;
        Linhas.Clear();
        foreach (var r in n.Estado.Justifica) Linhas.Add(new LinhaJustificaVM(r, n.Hub.MatriculaPorNome(r.Nome)));

        // Faixas do dia; começa na faixa atual (ou na última que já passou).
        var agora = n.Agora();
        var lista = Core.Dominio.Faixas.FaixasDoDia(agora);
        string atual = Core.Dominio.Faixas.FaixaHorarioJustifica(agora);
        if (!Faixas.SequenceEqual(lista))
        {
            Faixas.Clear();
            foreach (var f in lista) Faixas.Add(f);
        }
        if (faixaDoRelogio || Faixa is null || !Faixas.Contains(Faixa))
            Faixa = FaixaDoHorario(Faixas, atual, agora.TimeOfDay);
        AtualizarPrevia();
    }

    private static TimeSpan Inicio(string faixa) => TimeSpan.Parse(faixa[..5]);

    /// <summary>A faixa em que o relógio está; fora de faixa, a última que já começou (ou a primeira do dia).</summary>
    public static string? FaixaDoHorario(IList<string> faixas, string atual, TimeSpan hora) =>
        atual != "" && faixas.Contains(atual) ? atual
            : faixas.LastOrDefault(f => Inicio(f) <= hora) ?? faixas.FirstOrDefault();

    partial void OnFaixaChanged(string? value) => AtualizarPrevia();

    private void AtualizarPrevia()
    {
        if (Faixa is null) { Previa = ""; Resumo = ""; return; }
        var m = _main.Nucleo.MensagemFaltosos(faixa: Faixa);
        Previa = m?.Mensagem ?? "";
        Resumo = m is null ? "" : $"{m.Com} com retorno · {m.Sem} sem retorno";
    }

    [RelayCommand] private Task Enviar() => _main.EnviarJustificados(Faixa);
    [RelayCommand] private Task CopiarMensagem() => _main.CopiarTexto(Previa);
    [RelayCommand] private Task Adicionar() => _main.EditarLinhaJustifica(null);
    [RelayCommand] private Task Editar() => Selecionada is null ? Task.CompletedTask : _main.EditarLinhaJustifica(Selecionada.Registro);
    [RelayCommand] private Task Remover() => _main.RemoverLinhasJustifica(Selecionada is null ? Array.Empty<RegistroJustifica>() : new[] { Selecionada.Registro });
}

/// <summary>Aba Agenda: contatos dos lembretes.</summary>
public partial class AgendaVM : ObservableObject
{
    private readonly MainViewModel _main;
    public ObservableCollection<ItemAgenda> Itens { get; } = new();
    [ObservableProperty] private string _resumo = "";
    public AgendaVM(MainViewModel main) => _main = main;

    public void Recarregar()
    {
        Itens.Clear();
        foreach (var i in _main.Nucleo.Estado.Agenda) Itens.Add(i);
        string hora = _main.Nucleo.Estado.HoraLembrete;
        Resumo = $"{Itens.Count} contato(s) · hora dos lembretes: {(hora == "" ? "-" : hora)}";
    }

    [RelayCommand] private Task Reenviar() => _main.ReenviarAgenda();

    [RelayCommand]
    private void Limpar()
    {
        _main.Nucleo.Estado.Agenda.Clear();
        _main.Nucleo.Salvar();
        Recarregar();
    }
}

/// <summary>Linha da aba Boletim.</summary>
public record LinhaBoletim(string Nome, string Numero, string Aproveitamento, string Mensagem);

/// <summary>Aba Boletim: aproveitamento do mês e mensagens.</summary>
public partial class BoletimVM : ObservableObject
{
    private readonly MainViewModel _main;
    public ObservableCollection<LinhaBoletim> Itens { get; } = new();
    [ObservableProperty] private string _mesAtual = "";
    [ObservableProperty] private string _proximoMes = "";
    [ObservableProperty] private string _resumo = "";
    public BoletimVM(MainViewModel main) => _main = main;

    /// <param name="faixaDoRelogio">true = seleciona a faixa do horário atual do computador
    /// (usado no botão "Preenche justificados").</param>
    public void Recarregar(bool faixaDoRelogio = false)
    {
        var n = _main.Nucleo;
        var b = n.Cfg.Boletim;
        MesAtual = b.MesAtual;
        ProximoMes = b.ProximoMes;
        Itens.Clear();
        var cache = new Dictionary<string, double?>();
        foreach (var d in n.Estado.Disparo)
        {
            string k = Texto.Norm(d.Nome);
            if (!cache.TryGetValue(k, out var frac)) cache[k] = frac = n.Hub.Aproveitamento(d.Nome);
            if (frac is null) continue;   // nunca mostra linha sem nota
            string msg = Mensagens.MensagemBoletim(d.Nome, b.MesAtual, b.ProximoMes, frac.Value).Replace("\n", " ↵ ");
            Itens.Add(new LinhaBoletim(d.Nome, d.Numero, Mensagens.PctTexto(frac.Value) + "%", msg));
        }
        Resumo = $"{Itens.Count} contato(s) com aproveitamento";
    }

    [RelayCommand]
    private void Aplicar()
    {
        _main.Nucleo.Cfg.Boletim.MesAtual = MesAtual.Trim();
        _main.Nucleo.Cfg.Boletim.ProximoMes = ProximoMes.Trim();
        _main.Nucleo.Cfg.Salvar();
        Recarregar();
    }

    [RelayCommand] private Task PuxarBoletins() => _main.PuxarBoletins();
}

/// <summary>Aba MSG: aviso para disparo em massa.</summary>
public partial class MsgVM : ObservableObject
{
    private readonly MainViewModel _main;
    [ObservableProperty] private string _b1 = "";
    [ObservableProperty] private string _b2 = "";
    [ObservableProperty] private string _b3 = "";
    [ObservableProperty] private string _imagem = "";
    public MsgVM(MainViewModel main) => _main = main;

    public void Recarregar()
    {
        var m = _main.Nucleo.Cfg.Msg;
        (B1, B2, B3, Imagem) = (m.B1, m.B2, m.B3, m.Imagem);
    }

    [RelayCommand]
    private void Salvar()
    {
        var m = _main.Nucleo.Cfg.Msg;
        (m.B1, m.B2, m.B3, m.Imagem) = (B1.Trim(), B2.Trim(), B3.Trim(), Imagem.Trim());
        _main.Nucleo.Cfg.Salvar();
        _main.Status("Mensagens salvas.");
    }
}

/// <summary>Aba Disparos: texto livre + imagem e/ou áudio para todos os alunos de todas as abas.</summary>
public partial class DisparosVM : ObservableObject
{
    private readonly MainViewModel _main;
    [ObservableProperty] private string _texto = "";
    [ObservableProperty] private bool _usarImagem;
    [ObservableProperty] private string _imagem = "";
    [ObservableProperty] private bool _usarAudio;
    [ObservableProperty] private string _audio = "";
    [ObservableProperty] private string _resumo = "";
    public DisparosVM(MainViewModel main) => _main = main;

    public void Recarregar()
    {
        var d = _main.Nucleo.Cfg.Disparos;
        (Texto, UsarImagem, Imagem, UsarAudio, Audio) = (d.Texto, d.UsarImagem, d.Imagem, d.UsarAudio, d.Audio);
        AtualizarResumo();
    }

    public void AtualizarResumo()
    {
        int n;
        try { n = _main.Nucleo.ColetarDisparos().Count; } catch { n = 0; }
        Resumo = $"{n} contato(s) em todas as abas de horário (presencial e EAD)";
    }

    /// <summary>Guarda o texto e as escolhas no config.json (o texto vai exatamente como foi escrito).</summary>
    public void Guardar()
    {
        var d = _main.Nucleo.Cfg.Disparos;
        (d.Texto, d.UsarImagem, d.Imagem, d.UsarAudio, d.Audio) = (Texto, UsarImagem, Imagem.Trim(), UsarAudio, Audio.Trim());
        try { _main.Nucleo.Cfg.Salvar(); } catch (Exception e) { EverSoft.Core.Util.Log.Erro("Disparos: " + e.Message); }
    }

    [RelayCommand]
    private async Task EscolherImagem()
    {
        var c = await _main.Janelas.EscolherArquivo("Escolha a imagem", "Imagens", EnvioDisparos.ExtensoesImagem);
        if (c is null) return;
        Imagem = c; UsarImagem = true; Guardar();
    }

    [RelayCommand]
    private async Task EscolherAudio()
    {
        var c = await _main.Janelas.EscolherArquivo("Escolha o áudio", "Áudios", EnvioDisparos.ExtensoesAudio);
        if (c is null) return;
        Audio = c; UsarAudio = true; Guardar();
    }

    [RelayCommand] private void Salvar() { Guardar(); _main.Status("Disparo salvo."); }

    [RelayCommand] private Task Disparar() => _main.Disparar(this);
}
