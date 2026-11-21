using System.Text.Json;
using AgenteShop9.Catalogos;
using AgenteShop9.Operacoes;

namespace AgenteShop9.Testes;

/// <summary>
/// Candidato v46 da issue #187 (filtro de cliente, Parte 4): a coluna `cliente` nas tres operacoes de vendas e as
/// operacoes `emissao_clientes_busca` e `emissao_clientes_por_ordem`. Nao assina nem publica nada, e o SQL nao roda
/// aqui (so a forma, os parametros e o comando montado).
/// </summary>
public class CatalogoCandidatoFiltroClienteTestes
{
    private const string Busca = "emissao_clientes_busca";
    private const string PorOrdem = "emissao_clientes_por_ordem";
    private static readonly string[] Vendas =
        { "emissao_vendas_por_forma_pagamento", "emissao_vendas_apos_marca", "emissao_venda_por_seq" };

    private static Catalogo Ler(string arquivo) => Catalogo.Analisar(File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "fixtures", arquivo)));

    private static Catalogo V46 => Ler("catalogo.candidato-filtro-cliente-v46.json");
    private static Catalogo V45 => Ler("catalogo.candidato-nfe-cancelada-v45.json");

    [Fact]
    public void Versao_e_46_sobre_o_v45_so_com_as_tres_vendas_mudadas_e_duas_operacoes_novas()
    {
        Assert.Equal(46, V46.VersaoCatalogo);
        Assert.Equal(V45.Operacoes!.Count + 2, V46.Operacoes!.Count);
        Assert.Equal(new HashSet<string> { Busca, PorOrdem },
            V46.Operacoes.Keys.Except(V45.Operacoes.Keys).ToHashSet());
        var mudadas = V45.Operacoes.Keys
            .Where(n => JsonSerializer.Serialize(V45.Operacoes[n]) != JsonSerializer.Serialize(V46.Operacoes[n]))
            .ToHashSet();
        Assert.Equal(Vendas.ToHashSet(), mudadas);
    }

    private static string SemComentarios(string sql) =>
        System.Text.RegularExpressions.Regex.Replace(sql, @"/\*.*?\*/", "", System.Text.RegularExpressions.RegexOptions.Singleline);

    private static string SemAdicoesDeCliente(string sql)
    {
        var linhas = sql.Split('\n').ToList();
        linhas.RemoveAll(l => l.Contains("NULLIF(M.Ordem_Cli_For, 0)") || l.Contains("AS cliente,"));
        var nota = linhas.FindIndex(l => l.StartsWith("   Cliente (issue #187"));
        if (nota >= 0)
        {
            // A nota ocupa duas linhas e a segunda fecha o comentario; a linha anterior volta a fechar com `*/`.
            linhas.RemoveRange(nota, 2);
            linhas[nota - 1] += " */";
        }
        return string.Join('\n', linhas);
    }

    [Fact]
    public void Vendas_devolvem_so_a_ordem_do_cliente_na_chave_cliente_e_nunca_nome_nem_documento()
    {
        foreach (var nome in Vendas)
        {
            var op = V46.Operacoes![nome];
            foreach (var sql in new[] { SemComentarios(op.Sql), SemComentarios(op.SqlContagem!) })
            {
                Assert.Contains("NULLIF(M.Ordem_Cli_For, 0)", sql);
                Assert.DoesNotContain("Cli_For AS", sql);
                Assert.DoesNotContain("JOIN Cli_For", sql, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("CPF", sql, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("CNPJ", sql, StringComparison.OrdinalIgnoreCase);
            }
            Assert.Contains("B.Ordem_Cliente              AS cliente,", op.Sql);
            // So entraram a coluna na CTE, a coluna no SELECT final e a nota no comentario: o resto e o da v45.
            Assert.Equal(V45.Operacoes![nome].Sql, SemAdicoesDeCliente(op.Sql));
            Assert.Equal(V45.Operacoes[nome].SqlContagem, SemAdicoesDeCliente(op.SqlContagem!));
        }
    }

    [Fact]
    public void Busca_de_clientes_escapa_os_curingas_exige_tres_caracteres_e_nao_traz_documento()
    {
        var op = V46.Operacoes![Busca];
        Assert.Contains("FROM Cli_For", op.Sql);
        Assert.Contains("REPLACE(REPLACE(REPLACE(@Busca, '[', '[[]'), '%', '[%]'), '_', '[_]')", op.Sql);
        Assert.Contains("LEN(LTRIM(RTRIM(@Busca))) >= 3", op.Sql);
        Assert.Contains("LEN(@Busca) <= 60", op.Sql);
        Assert.Contains("SELECT c.Ordem, c.Codigo, c.Nome", op.Sql);
        Assert.DoesNotContain("CNPJ", SemComentarios(op.Sql), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CPF", SemComentarios(op.Sql), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(20, op.TamanhoPaginaPadrao);
        Assert.Equal(20, op.TamanhoPaginaMax);
        Assert.Equal(21, op.MaxLinhas);
        Assert.Equal(new[] { "Busca" }, op.Parametros.Select(p => p.Nome).ToArray());
        Assert.DoesNotContain(op.Parametros, p => p.Nome.Contains("Filial"));
    }

    [Fact]
    public void Leitura_por_ordem_aceita_ate_50_ordens_sem_filial_e_nao_traz_documento()
    {
        var op = V46.Operacoes![PorOrdem];
        Assert.Equal(50, op.Parametros.Count);
        Assert.Equal("Ordem_01", op.Parametros[0].Nome);
        Assert.True(op.Parametros[0].Obrigatorio);
        Assert.All(op.Parametros.Skip(1), p => Assert.False(p.Obrigatorio));
        Assert.DoesNotContain(op.Parametros, p => p.Nome.Contains("Filial"));
        Assert.Contains("c.Ordem IN (@Ordem_01,", op.Sql);
        Assert.Contains("@Ordem_50)", op.Sql);
        Assert.Contains("SELECT c.Ordem, c.Codigo, c.Nome", op.Sql);
        Assert.DoesNotContain("CPF", SemComentarios(op.Sql), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CNPJ", SemComentarios(op.Sql), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(50, op.TamanhoPaginaMax);
    }

    [Fact]
    public void Operacoes_novas_sao_so_leitura()
    {
        foreach (var nome in new[] { Busca, PorOrdem })
            foreach (var proibido in new[] { "INSERT ", "UPDATE ", "DELETE ", "EXEC", "INTO ", "DROP ", "CREATE ", ";" })
                Assert.DoesNotContain(proibido, SemComentarios(V46.Operacoes![nome].Sql), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Termo_vai_como_parametro_nunca_dentro_do_texto_do_sql()
    {
        var op = V46.Operacoes![Busca];
        var termo = "ana%_[x";
        var pedido = new Dictionary<string, JsonElement> { ["Busca"] = JsonSerializer.SerializeToElement(termo) };
        Assert.Null(ValidadorParametros.Validar(op, pedido));
        Assert.NotNull(ValidadorParametros.Validar(op, new Dictionary<string, JsonElement>()));
        using var comando = MontadorComando.Montar(op, pedido);
        Assert.DoesNotContain("ana", comando.CommandText);
        Assert.Equal(termo, comando.Parameters["@Busca"].Value);
    }

    [Fact]
    public void Catalogo_vigente_nao_muda_e_nao_tem_as_operacoes_novas()
    {
        var vigente = Ler("catalogo.json");
        Assert.False(vigente.Operacoes!.ContainsKey(Busca));
        Assert.False(vigente.Operacoes.ContainsKey(PorOrdem));
        foreach (var nome in Vendas.Where(vigente.Operacoes.ContainsKey))
            Assert.DoesNotContain("Ordem_Cli_For", vigente.Operacoes[nome].Sql);
    }
}
