using EverSoft.Core.Configuracao;
using EverSoft.Core.Util;

namespace EverSoft.Tests;

/// <summary>Gravações seguras: arquivos da rede compartilhados, estado.json estragado e log.</summary>
public sealed class RobustezTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "eversoft-robustez-" + Guid.NewGuid().ToString("N")[..8]);

    public RobustezTests() => Directory.CreateDirectory(_pasta);
    public void Dispose() { try { Directory.Delete(_pasta, true); } catch { } }

    [Fact]
    public void SalvarAtomico_usa_temporario_unico_e_nao_deixa_sobras()
    {
        string arq = Path.Combine(_pasta, "dados.json");
        Assert.NotEqual(Json.NomeTemporario(arq), Json.NomeTemporario(arq));

        // Vários "PCs" gravando o mesmo JSON ao mesmo tempo: o arquivo final é sempre um conteúdo inteiro.
        var conteudos = Enumerable.Range(0, 8).Select(i => new string((char)('a' + i), 200_000)).ToArray();
        Parallel.ForEach(conteudos, c =>
        {
            for (int k = 0; k < 5; k++)
                try { Json.SalvarAtomico(arq, c); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* troca concorrente no Windows: aceitável */ }
        });
        Assert.Contains(File.ReadAllText(arq), conteudos);
        Assert.Empty(Directory.GetFiles(_pasta, "*.tmp"));
    }

    [Fact]
    public void SalvarAtomico_apaga_temporarios_abandonados_antigos()
    {
        string arq = Path.Combine(_pasta, "dados.json");
        string velho = arq + ".PC1-abc.tmp", novo = arq + ".PC2-def.tmp";
        File.WriteAllText(velho, "x");
        File.SetLastWriteTimeUtc(velho, DateTime.UtcNow.AddHours(-1));
        File.WriteAllText(novo, "y");
        Json.SalvarAtomico(arq, "{}");
        Assert.False(File.Exists(velho));
        Assert.True(File.Exists(novo));   // pode ser a gravação de outro PC em andamento
    }

    [Fact]
    public void Estado_corrompido_e_guardado_antes_de_ser_substituido()
    {
        string arq = Path.Combine(_pasta, "estado.json");
        File.WriteAllText(arq, "{ \"slots\": [ isto não é json");
        var e = Estado.Carregar(arq);
        Assert.Empty(e.Slots);
        e.Salvar();

        var copia = Assert.Single(Directory.GetFiles(_pasta, "estado.json.corrompido-*"));
        Assert.Contains("isto não é json", File.ReadAllText(copia));
    }

    [Fact]
    public void Estado_salva_enquanto_outra_tarefa_mexe_nas_listas()
    {
        var e = Estado.Carregar(Path.Combine(_pasta, "estado.json"));
        using var fim = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var mexendo = Task.Run(() =>
        {
            while (!fim.IsCancellationRequested)
            {
                e.Justifica.Add(new RegistroJustifica { Nome = "Ana" });
                if (e.Justifica.Count > 50) e.Justifica.Clear();
                Thread.Sleep(1);
            }
        });
        while (!fim.IsCancellationRequested) e.Salvar();
        mexendo.Wait();
    }

    [Fact]
    public void Log_arquiva_quando_passa_do_limite()
    {
        string arq = Path.Combine(_pasta, "erros.log");
        File.WriteAllText(arq, new string('x', (int)Log.TamanhoMaximo + 1));
        Log.Gravar(_pasta, "novo erro");
        Assert.True(File.Exists(Path.Combine(_pasta, "erros.old.log")));
        Assert.Contains("novo erro", File.ReadAllText(arq));
        Assert.True(new FileInfo(arq).Length < 200);
    }
}
