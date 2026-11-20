using System.Text.Json;
using AgenteShop9.Catalogos;
using AgenteShop9.Operacoes;

namespace AgenteShop9.Testes;

/// <summary>
/// Candidato v45 da issue #187 (NF-e cancelada): `emissao_nfe_por_chave` e `emissao_origem_efetivada_por_seq`.
/// Nao assina nem publica nada, e o SQL nao roda aqui (so a forma e os parametros).
/// </summary>
public class CatalogoCandidatoNfeCanceladaTestes
{
    private const string NfePorChave = "emissao_nfe_por_chave";
    private const string OrigemPorSeq = "emissao_origem_efetivada_por_seq";

    private static Catalogo Ler(string arquivo) => Catalogo.Analisar(File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "fixtures", arquivo)));

    private static Catalogo V45 => Ler("catalogo.candidato-nfe-cancelada-v45.json");
    private static Catalogo V44 => Ler("catalogo.candidato-cache-validacao-fotos-v44.json");

    [Fact]
    public void Versao_e_45_sobre_o_v44_com_so_as_duas_operacoes_novas()
    {
        Assert.Equal(45, V45.VersaoCatalogo);
        Assert.Equal(V44.Operacoes!.Count + 2, V45.Operacoes!.Count);
        Assert.Equal(new HashSet<string> { NfePorChave, OrigemPorSeq },
            V45.Operacoes.Keys.Except(V44.Operacoes.Keys).ToHashSet());
        foreach (var (nome, op) in V44.Operacoes)
            Assert.Equal(JsonSerializer.Serialize(op), JsonSerializer.Serialize(V45.Operacoes[nome]));
    }

    [Fact]
    public void Nfe_por_chave_devolve_o_cancelamento_e_nao_filtra_efetivacao_nem_status()
    {
        var sql = V45.Operacoes![NfePorChave].Sql;
        Assert.Contains("= '55'", sql);
        Assert.Contains("AS Cancelada", sql);
        Assert.Contains("Documento_Cancelado", sql);
        Assert.Contains("Data_Cancelamento", sql);
        Assert.Contains("Referencia_Interna", sql);
        Assert.DoesNotContain("Efetivado_Estoque", sql);
        Assert.DoesNotContain("Codigo_Status", sql);
        Assert.DoesNotContain("Tipo_Operacao", sql);
        Assert.DoesNotContain("Documento_Cancelado = 0", sql);
        Assert.Equal(31, V45.Operacoes[NfePorChave].PeriodoMaxDias);
    }

    [Fact]
    public void Origem_por_seq_le_a_efetivacao_sem_concatenar_o_seq()
    {
        var op = V45.Operacoes![OrigemPorSeq];
        Assert.Contains("origem.Sequencia = @Seq", op.Sql);
        Assert.Contains("Efetivado_Estoque = 1 AND origem.Desefetivado_Estoque = 0", op.Sql);
        Assert.Contains("AS Origem_Efetivada", op.Sql);
        Assert.Equal(new[] { "OrdemFilialOrigem", "Seq" }, op.Parametros.Select(p => p.Nome).ToArray());
        foreach (var nova in new[] { V45.Operacoes[NfePorChave], op })
            foreach (var proibido in new[] { "INSERT ", "UPDATE ", "DELETE ", "EXEC", "INTO ", "DROP ", "CREATE ", ";" })
                Assert.DoesNotContain(proibido, nova.Sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parametros_validam_e_o_comando_leva_os_valores_como_parametro()
    {
        var nfe = V45.Operacoes![NfePorChave];
        var pedido = new Dictionary<string, JsonElement>
        {
            ["OrdemFilialDestino"] = JsonSerializer.SerializeToElement(2),
            ["inicio"] = JsonSerializer.SerializeToElement("2026-09-22"),
            ["fim"] = JsonSerializer.SerializeToElement("2026-09-24"),
        };
        Assert.Null(ValidadorParametros.Validar(nfe, pedido));
        Assert.NotNull(ValidadorParametros.Validar(nfe, new Dictionary<string, JsonElement>()));

        var origem = V45.Operacoes[OrigemPorSeq];
        var porSeq = new Dictionary<string, JsonElement>
        {
            ["OrdemFilialOrigem"] = JsonSerializer.SerializeToElement(20),
            ["Seq"] = JsonSerializer.SerializeToElement(1234),
        };
        Assert.Null(ValidadorParametros.Validar(origem, porSeq));
        using var comando = MontadorComando.Montar(origem, porSeq);
        Assert.DoesNotContain("1234", comando.CommandText);
        Assert.Equal(1234L, Convert.ToInt64(comando.Parameters["@Seq"].Value));
    }

    [Fact]
    public void Catalogo_vigente_nao_muda_e_nao_tem_as_operacoes_novas()
    {
        var vigente = Ler("catalogo.json");
        Assert.False(vigente.Operacoes!.ContainsKey(NfePorChave));
        Assert.False(vigente.Operacoes.ContainsKey(OrigemPorSeq));
    }
}
