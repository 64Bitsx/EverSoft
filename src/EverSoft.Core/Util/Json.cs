using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EverSoft.Core.Util;

/// <summary>Leitura e gravação de JSON com as mesmas regras do EverSoft.py.</summary>
public static class Json
{
    /// <summary>
    /// Nomes em snake_case ("dados_app_dir") para continuar lendo os config.json/estado.json
    /// que a versão Python já criou. No C# a propriedade se chama DadosAppDir.
    /// </summary>
    public static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // mantém acentos legíveis
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Grava de forma atômica: escreve num temporário e depois troca pelo arquivo final.
    /// O temporário tem nome único, porque vários PCs gravam os mesmos JSONs na pasta da rede
    /// ao mesmo tempo: com um nome fixo, um PC podia publicar o arquivo pela metade do outro.
    /// </summary>
    public static void SalvarAtomico(string caminho, string conteudo)
    {
        string? pasta = Path.GetDirectoryName(caminho);
        if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);
        string tmp = NomeTemporario(caminho);
        ApagarTemporariosAbandonados(caminho);
        try
        {
            File.WriteAllText(tmp, conteudo, new System.Text.UTF8Encoding(false));
            File.Move(tmp, caminho, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch { /* ignora */ }
            throw;
        }
    }

    /// <summary>
    /// Apaga temporários deste arquivo com mais de 10 minutos: sobras de um PC que
    /// desligou ou perdeu a rede no meio de uma gravação.
    /// </summary>
    public static void ApagarTemporariosAbandonados(string caminho)
    {
        try
        {
            string pasta = Path.GetDirectoryName(Path.GetFullPath(caminho))!;
            var limite = DateTime.UtcNow - TimeSpan.FromMinutes(10);
            foreach (var f in Directory.GetFiles(pasta, Path.GetFileName(caminho) + ".*.tmp"))
                try { if (File.GetLastWriteTimeUtc(f) < limite) File.Delete(f); } catch { /* em uso: fica */ }
        }
        catch { /* limpeza é opcional */ }
    }

    /// <summary>Caminho temporário único ao lado de <paramref name="caminho"/> (termina em .tmp).</summary>
    public static string NomeTemporario(string caminho) =>
        $"{caminho}.{Environment.MachineName}-{Guid.NewGuid():N}.tmp";

    public static void Salvar<T>(string caminho, T dados) =>
        SalvarAtomico(caminho, JsonSerializer.Serialize(dados, Opcoes));

    /// <summary>Mistura dois JSON: objetos são combinados chave a chave; o resto é substituído (igual ao _merge do Python).</summary>
    public static JsonNode? Mesclar(JsonNode? baseNode, JsonNode? extra)
    {
        if (baseNode is JsonObject b && extra is JsonObject e)
        {
            var saida = (JsonObject)b.DeepClone();
            foreach (var (k, v) in e)
                saida[k] = saida[k] is JsonObject && v is JsonObject ? Mesclar(saida[k], v) : v?.DeepClone();
            return saida;
        }
        return extra?.DeepClone();
    }
}
